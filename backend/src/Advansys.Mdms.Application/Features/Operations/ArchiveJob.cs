using System.Globalization;
using System.Security.Cryptography;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Domain.Time;

namespace Advansys.Mdms.Application.Features.Operations;

/// <summary>Settings of one archive run.</summary>
/// <param name="Directory">Directory that receives the archive files.</param>
/// <param name="AllowDrop">Whether VERIFIED archives may be dropped. False by default: destructive retention stays disabled.</param>
/// <param name="StartedBy">Identity recorded on archive rows.</param>
public sealed record ArchiveOptions(string Directory, bool AllowDrop, string StartedBy);

/// <summary>Outcome of one archive run.</summary>
public sealed record ArchiveRunResult(int Archived, int Failed, int Dropped, int DropSkipped, bool Skipped)
{
    /// <summary>Number of archive records written or changed.</summary>
    public int Changed => this.Archived + this.Failed + this.Dropped + this.DropSkipped;
}

/// <summary>
/// Archive-before-drop for partitioned tables (Q-05: retention periods are undecided and every policy is disabled by default).
/// Does nothing while no retention policy is enabled. For an enabled policy with keep_days, exports each partition whose
/// whole range is older than the retention window to a JSON-lines file, records RUNNING, WRITTEN after the file is written,
/// VERIFIED only after the file has been read back with the same SHA-256 and row count, and FAILED on any error.
/// A partition is dropped only when <see cref="ArchiveOptions.AllowDrop"/> is true, its archive row is VERIFIED, the
/// archive file still matches its checksum and the partition still holds the archived number of rows; the database
/// function additionally refuses any drop without a VERIFIED archive. A failed archive never leads to deletion.
/// </summary>
public sealed class ArchiveJob(IPartitionArchiveStore store, ISettings settings, TimeProvider clock)
{
    /// <summary>Note stored on a VERIFIED archive when the provider cannot drop partitions.</summary>
    public const string DropNotSupportedNote = "Archived and verified; dropping partitions is not supported on this database provider, so the data was left in place.";

    private static readonly TimeSpan FailureRetryDelay = TimeSpan.FromHours(1);

    /// <summary>Runs one archive pass.</summary>
    public async Task<ArchiveRunResult> RunAsync(DbSession session, ArchiveOptions options, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(options);
        var policies = await session.QueryAsync<PolicyRow>(
            "SELECT table_name, keep_days, partition_grain FROM mdm.retention_policy WHERE is_enabled = @enabled AND keep_days IS NOT NULL AND partition_grain <> 'NONE' ORDER BY table_name",
            new { enabled = true }, ct).ConfigureAwait(false);
        if (policies.Count == 0)
        {
            return new ArchiveRunResult(0, 0, 0, 0, true);
        }

        if (!await store.TryLockAsync(session, ct).ConfigureAwait(false))
        {
            return new ArchiveRunResult(0, 0, 0, 0, true);
        }

        try
        {
            var cal = LocalCalendar.ForId(await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, ct).ConfigureAwait(false));
            var now = clock.GetUtcNow().UtcDateTime;
            var today = cal.LocalDateOf(now);
            int archived = 0, failed = 0, dropped = 0, dropSkipped = 0;
            foreach (var policy in policies)
            {
                var cutoff = today.AddDays(-policy.KeepDays!.Value);
                var partitions = await store.ListPartitionsAsync(session, policy.TableName, ct).ConfigureAwait(false);
                foreach (var p in partitions.Where(p => p.RangeTo <= cutoff).OrderBy(p => p.RangeFrom))
                {
                    ct.ThrowIfCancellationRequested();
                    var history = await session.QueryAsync<ArchiveRow>(
                        "SELECT id, status, archive_uri, row_count, checksum_sha256, error_text, finished_at_utc, started_at_utc FROM mdm.partition_archive WHERE table_name = @t AND partition_name = @p ORDER BY id DESC",
                        new { t = p.TableName, p = p.PartitionName }, ct).ConfigureAwait(false);
                    var verified = history.FirstOrDefault(h => h.Status is "VERIFIED");
                    if (verified is null)
                    {
                        var latest = history.Count > 0 ? history[0] : null;
                        if (latest is { Status: "FAILED", FinishedAtUtc: { } finished } && now - finished < FailureRetryDelay)
                        {
                            continue;
                        }

                        if (latest is { Status: "RUNNING" or "WRITTEN" } && now - latest.StartedAtUtc < FailureRetryDelay)
                        {
                            continue;
                        }

                        foreach (var stale in history.Where(h => h.Status is "RUNNING" or "WRITTEN"))
                        {
                            await session.ExecuteAsync(
                                "UPDATE mdm.partition_archive SET status = 'FAILED', error_text = @e, finished_at_utc = @now WHERE id = @id AND status IN ('RUNNING', 'WRITTEN')",
                                new { e = "Archive did not finish (interrupted); it was not verified and nothing was deleted.", now, id = stale.Id }, ct).ConfigureAwait(false);
                        }

                        var (ok, id) = await this.ArchiveAsync(session, p, options, ct).ConfigureAwait(false);
                        if (!ok)
                        {
                            failed++;
                            continue;
                        }

                        archived++;
                        verified = await session.QuerySingleOrDefaultAsync<ArchiveRow>(
                            "SELECT id, status, archive_uri, row_count, checksum_sha256, error_text, finished_at_utc, started_at_utc FROM mdm.partition_archive WHERE id = @id",
                            new { id }, ct).ConfigureAwait(false);
                    }

                    if (verified is null || verified.Status != "VERIFIED")
                    {
                        continue;
                    }

                    if (!options.AllowDrop)
                    {
                        continue;
                    }

                    var outcome = await this.DropAsync(session, p, verified, ct).ConfigureAwait(false);
                    if (outcome == 1)
                    {
                        dropped++;
                    }
                    else if (outcome == 2)
                    {
                        dropSkipped++;
                    }
                }
            }

            return new ArchiveRunResult(archived, failed, dropped, dropSkipped, false);
        }
        finally
        {
            await store.UnlockAsync(session, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private async Task<(bool Ok, long Id)> ArchiveAsync(DbSession session, PartitionInfo p, ArchiveOptions options, CancellationToken ct)
    {
        var started = clock.GetUtcNow().UtcDateTime;
        var id = await session.InsertReturningIdAsync(
            "INSERT INTO mdm.partition_archive (table_name, partition_name, range_from, range_to, status, started_at_utc, started_by) VALUES (@t, @p, @f, @to, 'RUNNING', @now, @by)",
            "id",
            new { t = p.TableName, p = p.PartitionName, f = p.RangeFrom, to = p.RangeTo, now = started, by = options.StartedBy },
            ct).ConfigureAwait(false);
        string? tempPath = null;
        try
        {
            var dir = Path.GetFullPath(options.Directory);
            if (File.Exists(dir))
            {
                throw new IOException($"Archive directory '{dir}' is a file.");
            }

            Directory.CreateDirectory(dir);
            var fileName = string.Create(CultureInfo.InvariantCulture, $"{p.TableName.Replace('.', '_')}_{p.PartitionName}_{id}.jsonl");
            var finalPath = Path.Combine(dir, fileName);
            tempPath = finalPath + ".tmp";

            long rows;
            string checksum;
            await session.BeginAsync(System.Data.IsolationLevel.RepeatableRead, ct).ConfigureAwait(false);
            try
            {
                await using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    rows = await store.WriteRowsAsync(session, p, output, ct).ConfigureAwait(false);
                    await output.FlushAsync(ct).ConfigureAwait(false);
                }

                var expected = await store.CountRowsAsync(session, p, ct).ConfigureAwait(false);
                if (expected != rows)
                {
                    throw new InvalidDataException($"Exported {rows} rows but the partition holds {expected}.");
                }

                await session.CommitAsync(ct).ConfigureAwait(false);
            }
            catch
            {
                await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                throw;
            }

            File.Move(tempPath, finalPath, overwrite: true);
            tempPath = null;
            checksum = await HashFileAsync(finalPath, ct).ConfigureAwait(false);
            var uri = new Uri(finalPath).AbsoluteUri;
            if (uri.Length > 500)
            {
                uri = finalPath.Length > 500 ? finalPath[^500..] : finalPath;
            }

            await session.ExecuteAsync(
                "UPDATE mdm.partition_archive SET status = 'WRITTEN', archive_uri = @uri, row_count = @rows, checksum_sha256 = @sum WHERE id = @id AND status = 'RUNNING'",
                new { uri, rows, sum = checksum, id }, ct).ConfigureAwait(false);

            // Verification reads the stored file back from disk.
            var readBack = await HashFileAsync(finalPath, ct).ConfigureAwait(false);
            var readRows = await CountLinesAsync(finalPath, ct).ConfigureAwait(false);
            if (!string.Equals(readBack, checksum, StringComparison.Ordinal) || readRows != rows)
            {
                throw new InvalidDataException($"Archive verification failed: checksum {readBack} / {readRows} rows read back, expected {checksum} / {rows} rows.");
            }

            await session.ExecuteAsync(
                "UPDATE mdm.partition_archive SET status = 'VERIFIED', finished_at_utc = @now, error_text = NULL WHERE id = @id AND status = 'WRITTEN'",
                new { now = clock.GetUtcNow().UtcDateTime, id }, ct).ConfigureAwait(false);
            return (true, id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (tempPath is not null && File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (IOException)
                {
                    // the failed row below records the problem
                }
            }

            var message = ex.GetType().Name + ": " + ex.Message;
            await session.ExecuteAsync(
                "UPDATE mdm.partition_archive SET status = 'FAILED', error_text = @e, finished_at_utc = @now WHERE id = @id AND status IN ('RUNNING', 'WRITTEN')",
                new { e = message.Length > 1000 ? message[..1000] : message, now = clock.GetUtcNow().UtcDateTime, id }, ct).ConfigureAwait(false);
            return (false, id);
        }
    }

    /// <returns>1 dropped, 2 drop skipped and recorded, 0 refused.</returns>
    private async Task<int> DropAsync(DbSession session, PartitionInfo p, ArchiveRow verified, CancellationToken ct)
    {
        // Re-read the status so a row changed since selection can never be dropped.
        var status = await session.ScalarAsync<string>("SELECT status FROM mdm.partition_archive WHERE id = @id", new { id = verified.Id }, ct).ConfigureAwait(false);
        if (status != "VERIFIED")
        {
            return 0;
        }

        var path = LocalPath(verified.ArchiveUri);
        if (path is null || !File.Exists(path))
        {
            return await NoteChangedAsync(session, verified, "Drop refused: the verified archive file is missing; the data was left in place.", ct).ConfigureAwait(false);
        }

        var hash = await HashFileAsync(path, ct).ConfigureAwait(false);
        if (!string.Equals(hash, verified.ChecksumSha256, StringComparison.Ordinal) || await CountLinesAsync(path, ct).ConfigureAwait(false) != verified.RowCount)
        {
            return await NoteChangedAsync(session, verified, "Drop refused: the archive file no longer matches its recorded checksum and row count; the data was left in place.", ct).ConfigureAwait(false);
        }

        var current = await store.CountRowsAsync(session, p, ct).ConfigureAwait(false);
        if (current != verified.RowCount)
        {
            return await NoteChangedAsync(session, verified, $"Drop refused: the partition now holds {current} rows but {verified.RowCount} were archived; the data was left in place.", ct).ConfigureAwait(false);
        }

        try
        {
            var result = await store.DropArchivedAsync(session, p.TableName, p.PartitionName, ct).ConfigureAwait(false);
            if (result == PartitionDropResult.NotSupported)
            {
                return await NoteChangedAsync(session, verified, DropNotSupportedNote, ct).ConfigureAwait(false);
            }

            return 1;
        }
        catch (System.Data.Common.DbException ex)
        {
            var message = "Drop refused by the database: " + ex.Message;
            return await NoteChangedAsync(session, verified, message.Length > 1000 ? message[..1000] : message, ct).ConfigureAwait(false);
        }
    }

    private static async Task<int> NoteChangedAsync(DbSession session, ArchiveRow row, string note, CancellationToken ct)
    {
        if (string.Equals(row.ErrorText, note, StringComparison.Ordinal))
        {
            return 0;
        }

        await NoteAsync(session, row.Id, note, ct).ConfigureAwait(false);
        return 2;
    }

    private static Task<int> NoteAsync(DbSession session, long id, string note, CancellationToken ct)
        => session.ExecuteAsync("UPDATE mdm.partition_archive SET error_text = @e WHERE id = @id AND status = 'VERIFIED'", new { e = note, id }, ct);

    private static string? LocalPath(string? uri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return null;
        }

        return Uri.TryCreate(uri, UriKind.Absolute, out var u) && u.IsFile ? u.LocalPath : uri;
    }

    /// <summary>SHA-256 of a file as lower-case hex.</summary>
    public static async Task<string> HashFileAsync(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
    }

    private static async Task<long> CountLinesAsync(string path, CancellationToken ct)
    {
        long n = 0;
        using var reader = new StreamReader(path);
        while (await reader.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
        {
            if (line.Length > 0)
            {
                n++;
            }
        }

        return n;
    }

    private sealed record PolicyRow(string TableName, int? KeepDays, string PartitionGrain);

    private sealed record ArchiveRow(long Id, string Status, string? ArchiveUri, long? RowCount, string? ChecksumSha256, string? ErrorText, DateTime? FinishedAtUtc, DateTime StartedAtUtc);
}
