extern alias worker;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Operations;
using Advansys.Mdms.Infrastructure.Data;
using Microsoft.Extensions.Logging.Abstractions;
using worker::Advansys.Mdms.Worker;

namespace Advansys.Mdms.Integration.Tests;

/// <summary>Archive / retention job and the endpoints added for frontend parity.</summary>
[Collection(MdmsGroup.Name)]
public sealed class ArchiveAndParityTests(MdmsFixture f)
{
    private const string Table = "mdm.interface_message";
    private static readonly DateOnly OldMonth = new(2020, 1, 1);
    private const string OldPartition = "interface_message_p202001";
    private static readonly DateOnly OtherExpiredDay = new(2026, 4, 24);
    private const string OtherExpiredPartition = "interface_message_p202604";

    /// <summary>Reported as a skip (not a silent pass) so the SQL Server job shows exactly which tests did not run.</summary>
    private const string SqlServerSkipReason = "PostgreSQL-specific archive scenario: it calls mdm.ensure_partitions and the guarded drop function. On SQL Server the archive job archives and verifies but does not drop (PartitionDropResult.NotSupported).";

    private static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        var text = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {r.RequestMessage?.RequestUri}: {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    private static ArchiveJob Job(SqlDb db) => new(new PartitionArchiveStore(), new DbSettings(db, TimeProvider.System), TimeProvider.System);

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "mdms-archive-" + Guid.NewGuid().ToString("N"));

    private async Task PrepareOldPartitionAsync()
    {
        await using var setup = await MdmsFixture.Open(f.SetupConnection);
        await setup.ScalarAsync<int>("SELECT mdm.ensure_partitions(@f, @t)", new { f = OldMonth, t = OldMonth.AddDays(1) });
        await using var s = await MdmsFixture.Open(f.AppConnection);
        await s.ExecuteAsync("UPDATE mdm.retention_policy SET is_enabled = @f, keep_days = NULL", new { f = false });
        await setup.ExecuteAsync("DELETE FROM mdm.partition_archive WHERE table_name = @t AND partition_name = @p", new { t = Table, p = OldPartition });
        if (await PartitionExistsAsync(s) && await s.ScalarAsync<long>($"SELECT COUNT(*) FROM {Table} WHERE created_at_utc >= @f AND created_at_utc < @t", new { f = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), t = new DateTime(2020, 2, 1, 0, 0, 0, DateTimeKind.Utc) }) == 0)
        {
            for (var i = 1; i <= 3; i++)
            {
                await s.ExecuteAsync(
                    "INSERT INTO mdm.interface_message (interface_code, message_ref, direction, outcome, created_at_utc) VALUES ('IF-03', @r, 'I', 'ACCEPTED', @t)",
                    new { r = "ARCH-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), t = new DateTime(2020, 1, 10 + i, 12, 0, 0, DateTimeKind.Utc) });
            }
        }
    }

    private static async Task<bool> PartitionExistsAsync(DbSession s)
        => await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.v_partition WHERE schema_name = 'mdm' AND partition_name = @p", new { p = OldPartition }) == 1;

    private static async Task EnablePolicyAsync(DbSession s)
        => await s.ExecuteAsync("UPDATE mdm.retention_policy SET is_enabled = @t, keep_days = 30 WHERE table_name = @n", new { t = true, n = Table });

    private static async Task DisablePoliciesAsync(DbSession s)
        => await s.ExecuteAsync("UPDATE mdm.retention_policy SET is_enabled = @f, keep_days = NULL", new { f = false });

    private static Task<IReadOnlyList<ArchiveState>> ArchivesAsync(DbSession s)
        => s.QueryAsync<ArchiveState>(
            "SELECT id, status, archive_uri, row_count, checksum_sha256, error_text FROM mdm.partition_archive WHERE table_name = @t AND partition_name = @p ORDER BY id",
            new { t = Table, p = OldPartition });

    [Fact]
    public async Task Archive_disabled_policies_archive_nothing_and_drop_nothing()
    {
        Assert.SkipWhen(MdmsFixture.IsSqlServer, SqlServerSkipReason);

        await this.PrepareOldPartitionAsync();
        var dir = TempDir();
        var db = new SqlDb(MdmsFixture.Module(), f.AppConnection);
        var loop = new ArchiveLoop(db, new WorkerOptions { WorkerId = "it-archive", ArchiveDirectory = dir, ArchiveAllowDrop = true, ArchiveIntervalSeconds = 5 }, Job(db), TimeProvider.System, NullLogger<ArchiveLoop>.Instance);
        await using var s = await MdmsFixture.Open(f.AppConnection);
        var before = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.partition_archive");
        var partitionsBefore = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.v_partition");

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        Assert.Equal(0, await loop.DrainOnceAsync(cts.Token));

        Assert.Equal(before, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.partition_archive"));
        Assert.Equal(partitionsBefore, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.v_partition"));
        Assert.True(await PartitionExistsAsync(s));
        Assert.False(Directory.Exists(dir) && Directory.EnumerateFiles(dir).Any());
        Assert.Equal(0, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.retention_policy WHERE is_enabled = @t", new { t = true }));
    }

    [Fact]
    public async Task Archive_success_records_verified_with_matching_checksum_and_drop_waits_for_allow_drop()
    {
        Assert.SkipWhen(MdmsFixture.IsSqlServer, SqlServerSkipReason);

        await this.PrepareOldPartitionAsync();

        // Regression (CI run 50783714010): whether another expired partition existed depended on test order. The
        // daylight-saving scenario creates April 2026 partitions, and xUnit orders tests by a hash, so the drop count
        // was 1 on one machine and 2 on another. Create that partition here so every run exercises the same case.
        await using (var setup0 = await MdmsFixture.Open(f.SetupConnection))
        {
            await setup0.ScalarAsync<int>("SELECT mdm.ensure_partitions(@f, @t)", new { f = OtherExpiredDay, t = OtherExpiredDay.AddDays(1) });
        }

        var dir = TempDir();
        var db = new SqlDb(MdmsFixture.Module(), f.AppConnection);
        await using var s = await MdmsFixture.Open(f.AppConnection);
        try
        {
            await EnablePolicyAsync(s);
            var result = await Job(db).RunAsync(s, new ArchiveOptions(dir, false, "it-archive"), CancellationToken.None);
            Assert.True(result.Archived >= 1);
            Assert.Equal(0, result.Dropped);

            var row = Assert.Single(await ArchivesAsync(s));
            Assert.Equal("VERIFIED", row.Status);
            Assert.Equal(3, row.RowCount);
            var path = new Uri(row.ArchiveUri!).LocalPath;
            Assert.True(File.Exists(path));
            var fileHash = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(path)));
            Assert.Equal(fileHash, row.ChecksumSha256);
            var lines = (await File.ReadAllLinesAsync(path)).Where(l => l.Length > 0).ToList();
            Assert.Equal(3, lines.Count);
            Assert.All(lines, l => Assert.Contains("ARCH-", l, StringComparison.Ordinal));

            // AllowDrop is false: the verified partition stays in place.
            Assert.True(await PartitionExistsAsync(s));
            Assert.Equal(3, await s.ScalarAsync<long>($"SELECT COUNT(*) FROM mdm.interface_message WHERE created_at_utc >= '2020-01-01' AND created_at_utc < '2020-02-01'"));
            var again = await Job(db).RunAsync(s, new ArchiveOptions(dir, false, "it-archive"), CancellationToken.None);
            Assert.Equal(0, again.Archived);
            Assert.Equal(0, again.Dropped);
            Assert.Single(await ArchivesAsync(s));
            Assert.True(await PartitionExistsAsync(s));

            // AllowDrop is true and the archive is VERIFIED: the guarded function drops it and marks it DROPPED.
            // The April 2026 partition created above is also older than the retention window, so it is archived and
            // dropped in the same run: at least two drops, whatever other tests ran before.
            var drop = await Job(db).RunAsync(s, new ArchiveOptions(dir, true, "it-archive"), CancellationToken.None);
            Assert.True(drop.Dropped >= 2, $"Expected the partition under test and the April 2026 partition to be dropped, dropped {drop.Dropped}, skipped {drop.DropSkipped}.");
            Assert.False(await PartitionExistsAsync(s));
            Assert.Equal(0, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.v_partition WHERE schema_name = 'mdm' AND partition_name = @p", new { p = OtherExpiredPartition }));
            Assert.Equal("DROPPED", Assert.Single(await ArchivesAsync(s)).Status);
            Assert.True(File.Exists(path));
        }
        finally
        {
            await DisablePoliciesAsync(s);
            await using var setup = await MdmsFixture.Open(f.SetupConnection);
            await setup.ScalarAsync<int>("SELECT mdm.ensure_partitions(@f, @t)", new { f = OldMonth, t = OldMonth.AddDays(1) });
            await setup.ScalarAsync<int>("SELECT mdm.ensure_partitions(@f, @t)", new { f = OtherExpiredDay, t = OtherExpiredDay.AddDays(1) });
        }
    }

    [Fact]
    public async Task Failed_archive_records_failed_and_deletes_nothing_and_drop_is_refused_when_not_verified()
    {
        Assert.SkipWhen(MdmsFixture.IsSqlServer, SqlServerSkipReason);

        await this.PrepareOldPartitionAsync();
        var blocker = Path.Combine(Path.GetTempPath(), "mdms-archive-file-" + Guid.NewGuid().ToString("N"));
        await File.WriteAllTextAsync(blocker, "not a directory");
        var db = new SqlDb(MdmsFixture.Module(), f.AppConnection);
        await using var s = await MdmsFixture.Open(f.AppConnection);
        try
        {
            await EnablePolicyAsync(s);
            var result = await Job(db).RunAsync(s, new ArchiveOptions(blocker, true, "it-archive"), CancellationToken.None);
            Assert.True(result.Failed >= 1);
            Assert.Equal(0, result.Dropped);
            Assert.Equal(0, result.Archived);

            var row = Assert.Single(await ArchivesAsync(s));
            Assert.Equal("FAILED", row.Status);
            Assert.False(string.IsNullOrEmpty(row.ErrorText));
            Assert.True(await PartitionExistsAsync(s));
            Assert.Equal(3, await s.ScalarAsync<long>($"SELECT COUNT(*) FROM mdm.interface_message WHERE created_at_utc >= '2020-01-01' AND created_at_utc < '2020-02-01'"));

            // The database function refuses to drop a partition whose only archive is FAILED.
            var ex = await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() =>
                s.ExecuteAsync("SELECT mdm.drop_archived_partition(@p_table, @p_partition)", new { p_table = Table, p_partition = OldPartition }));
            Assert.Contains("refusing to drop", ex.Message, StringComparison.Ordinal);
            Assert.True(await PartitionExistsAsync(s));
            Assert.Equal(3, await s.ScalarAsync<long>($"SELECT COUNT(*) FROM mdm.interface_message WHERE created_at_utc >= '2020-01-01' AND created_at_utc < '2020-02-01'"));

            // A second run with dropping allowed still deletes nothing while the archive has failed.
            var retry = await Job(db).RunAsync(s, new ArchiveOptions(blocker, true, "it-archive"), CancellationToken.None);
            Assert.Equal(0, retry.Dropped);
            Assert.True(await PartitionExistsAsync(s));
            Assert.DoesNotContain(await ArchivesAsync(s), a => a.Status is "VERIFIED" or "DROPPED");
        }
        finally
        {
            await DisablePoliciesAsync(s);
            File.Delete(blocker);
        }
    }

    [Fact]
    public async Task Commissioning_feed_creates_meters_in_stock_and_records_duplicates_and_rejections()
    {
        var now = DateTime.UtcNow;
        await using (var hes = await MdmsFixture.Open(f.HesConnection))
        {
            await hes.ExecuteAsync(
                "INSERT INTO hes.commissioning (meter_no, serial_no, service_type, device_config_code, manufacturer, model, firmware, commissioned_at_utc, corr_id) VALUES " +
                "('EM790001', 'SN-EM790001', 'E', 'ELEC-1P', 'Acme', 'M1', '1.0', @t, 'corr-comm-e'), " +
                "('WM790002', 'SN-WM790002', 'W', 'WATER', 'Acme', 'W1', '1.0', @t, 'corr-comm-w'), " +
                "('EM790001', 'SN-EM790001', 'E', 'ELEC-1P', 'Acme', 'M1', '1.0', @t, 'corr-comm-dup'), " +
                "('EM790003', 'SN-EM790003', 'E', 'NO-SUCH-CONFIG', 'Acme', 'M1', '1.0', @t, 'corr-comm-bad')",
                new { t = now });
        }

        await f.RunWorkerAsync(1);

        await using var s = await MdmsFixture.Open(f.AppConnection);
        var statuses = await s.QueryAsync<CommissionStatus>(
            "SELECT meter_no, status, error_text FROM hes.commissioning WHERE corr_id IN ('corr-comm-e', 'corr-comm-w', 'corr-comm-dup', 'corr-comm-bad') ORDER BY id");
        Assert.Equal(["PROCESSED", "PROCESSED", "DUPLICATE", "REJECTED"], statuses.Select(x => x.Status));
        Assert.Contains("NO-SUCH-CONFIG", statuses[3].ErrorText, StringComparison.Ordinal);

        foreach (var (meter, service) in new[] { ("EM790001", "E"), ("WM790002", "W") })
        {
            var device = await s.QuerySingleOrDefaultAsync<CommissionedDevice>(
                "SELECT id, service_type, status, source FROM mdm.device WHERE meter_no = @m", new { m = meter });
            Assert.NotNull(device);
            Assert.Equal(service, device.ServiceType);
            Assert.Equal("IN_STOCK", device.Status);
            Assert.Equal("HES", device.Source);
            Assert.True(await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.measuring_component WHERE device_id = @id", new { id = device.Id }) > 0);
        }

        Assert.Equal(1, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.device WHERE meter_no = 'EM790001'"));
        Assert.Equal(0, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.device WHERE meter_no = 'EM790003'"));
        Assert.Equal(2, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.interface_message WHERE message_ref IN ('EM790001', 'WM790002') AND outcome = 'ACCEPTED'"));

        var adm = await f.ClientAsync("adm");
        var listed = await Json(await adm.GetAsync("/api/v1/devices?q=em790001"));
        Assert.Contains(listed.GetProperty("items").EnumerateArray(), d => d.GetProperty("meterNo").GetString() == "EM790001" && d.GetProperty("status").GetString() == "IN_STOCK");
    }

    [Fact]
    public async Task Parity_reports_audit_export_payload_and_bulk_actions()
    {
        var adm = await f.ClientAsync("adm");
        await f.ProvisionMeterAsync(await f.ClientAsync("ops1"), "EM-INV-001");
        var inventory = await Json(await adm.GetAsync("/api/v1/reports/meter-inventory"));
        Assert.True(inventory.GetArrayLength() > 0);
        var first = inventory[0];
        foreach (var prop in new[] { "serviceType", "configuration", "manufacturer", "model", "total", "active", "inStock", "removed", "faulty", "retired" })
        {
            Assert.True(first.TryGetProperty(prop, out _), prop);
        }

        var activity = await Json(await adm.GetAsync("/api/v1/reports/interface-activity?from=2026-01-01&to=2026-12-31"));
        Assert.Equal(5, activity.GetArrayLength());
        Assert.Equal("IF-01", activity[0].GetProperty("interfaceCode").GetString());
        Assert.True(activity[0].TryGetProperty("messages", out _));
        await Json(await adm.GetAsync("/api/v1/reports/estimated-edited?from=2026-11-01&to=2026-12-31"));
        Assert.Equal(HttpStatusCode.BadRequest, (await adm.GetAsync("/api/v1/reports/interface-activity?from=2026-12-31&to=2026-01-01")).StatusCode);

        foreach (var url in new[] { "/api/v1/reports/meter-inventory?format=csv", "/api/v1/reports/interface-activity?from=2026-01-01&to=2026-12-31&format=csv", "/api/v1/reports/estimated-edited?from=2026-11-01&to=2026-12-31&format=csv" })
        {
            var csv = await adm.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
            Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
            var bytes = await csv.Content.ReadAsByteArrayAsync();
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        }

        // Usage data of its own: three complete days, calculated without auto-queue so the transaction stays CALCULATED.
        var opsMeter = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(opsMeter, "EM-PAY-001");
        for (var d = 8; d <= 10; d++)
        {
            var (iv, reg) = f.ElecDay(new DateOnly(2026, 12, d), 24 * (d - 8));
            await f.LandAsync("EM-PAY-001", new DateOnly(2026, 12, d), iv, reg);
        }

        await f.RunWorkerAsync();
        var bil = await f.ClientAsync("bil");
        await Json(await bil.PostAsJsonAsync("/api/v1/usage/requests", new { spNo = "SP-EM-PAY-001", periodStart = "2026-12-08", periodEnd = "2026-12-10", autoQueue = false }));
        await f.RunWorkerAsync(1);

        var aud = await f.ClientAsync("aud");
        var export = await aud.GetAsync("/api/v1/admin/audit/export?action=USAGE_REQUESTED&username=bil");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        var exportBytes = await export.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, exportBytes[..3]);
        var text = Encoding.UTF8.GetString(exportBytes);
        Assert.StartsWith("\uFEFFId,OccurredAtUtc,Username", text, StringComparison.Ordinal);
        var dataLines = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
        Assert.NotEmpty(dataLines);
        Assert.All(dataLines, l => Assert.Contains("USAGE_REQUESTED", l, StringComparison.Ordinal));
        var ops = await f.ClientAsync("ops1");
        Assert.Equal(HttpStatusCode.Forbidden, (await ops.GetAsync("/api/v1/admin/audit/export")).StatusCode);

        var usage = await Json(await bil.GetAsync("/api/v1/usage?spNo=SP-EM-PAY-001&status=CALCULATED"));
        var txn = Assert.Single(usage.GetProperty("items").EnumerateArray());
        var txnId = txn.GetProperty("id").GetInt64();
        var rebuilt = await Json(await bil.GetAsync($"/api/v1/usage/{txnId}/payload"));
        Assert.False(rebuilt.GetProperty("stored").GetBoolean());
        Assert.Equal(txn.GetProperty("txnNo").GetString(), rebuilt.GetProperty("payload").GetProperty("txnNo").GetString());
        Assert.Equal(txn.GetProperty("idempotencyKey").GetString(), rebuilt.GetProperty("payload").GetProperty("idempotencyKey").GetString());
        Assert.Contains("Q-06", rebuilt.GetProperty("payload").GetProperty("contract").GetString(), StringComparison.Ordinal);
        Assert.Contains(rebuilt.GetProperty("payload").GetProperty("determinants").EnumerateArray(), d => d.GetProperty("code").GetString() == "TOTAL_KWH" && d.GetProperty("quantity").GetDecimal() == 72m);

        Assert.Equal(HttpStatusCode.NotFound, (await bil.GetAsync("/api/v1/usage/999999999/payload")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ops.GetAsync($"/api/v1/usage/{txnId}/payload")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await ops.PostAsync("/api/v1/usage/queue-all", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ops.PostAsync("/api/v1/outbox/retry-all", null)).StatusCode);
        var queued = await Json(await bil.PostAsync("/api/v1/usage/queue-all", null));
        foreach (var prop in new[] { "candidates", "queued", "blocked", "skipped", "queuedIds", "blockedItems" })
        {
            Assert.True(queued.TryGetProperty(prop, out _), prop);
        }

        Assert.Contains(queued.GetProperty("queuedIds").EnumerateArray(), id => id.GetInt64() == txnId);
        var stored = await Json(await bil.GetAsync($"/api/v1/usage/{txnId}/payload"));
        Assert.True(stored.GetProperty("stored").GetBoolean());
        await using (var s = await MdmsFixture.Open(f.AppConnection))
        {
            var outboxPayload = await s.ScalarAsync<string>("SELECT payload FROM mdm.billing_outbox WHERE usage_txn_id = @id", new { id = txnId });
            Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(outboxPayload!).RootElement, stored.GetProperty("payload")));
            Assert.Equal(1, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.billing_outbox WHERE usage_txn_id = @id", new { id = txnId }));
        }

        // The rebuilt payload equals the payload the worker stored when queueing.
        Assert.True(JsonElement.DeepEquals(rebuilt.GetProperty("payload"), stored.GetProperty("payload")));

        // A second bulk call does not queue the same transaction again.
        var second = await Json(await bil.PostAsync("/api/v1/usage/queue-all", null));
        Assert.DoesNotContain(second.GetProperty("queuedIds").EnumerateArray(), id => id.GetInt64() == txnId);

        // Deliver it, then a changed recalculation of the same period is a new CALCULATED version whose delivery is blocked.
        await f.RunWorkerAsync(1);
        Assert.Equal("DELIVERED", (await Json(await bil.GetAsync($"/api/v1/usage/{txnId}"))).GetProperty("txn").GetProperty("status").GetString());
        var (corr, corrReg) = f.ElecDay(new DateOnly(2026, 12, 9), 24, _ => 0.3m);
        await f.LandAsync("EM-PAY-001", new DateOnly(2026, 12, 9), corr, corrReg);
        await f.RunWorkerAsync();
        await Json(await bil.PostAsJsonAsync("/api/v1/usage/requests", new { spNo = "SP-EM-PAY-001", periodStart = "2026-12-08", periodEnd = "2026-12-10", autoQueue = false }));
        await f.RunWorkerAsync(1);
        var v2 = (await Json(await bil.GetAsync("/api/v1/usage?spNo=SP-EM-PAY-001&status=CALCULATED"))).GetProperty("items").EnumerateArray().Single().GetProperty("id").GetInt64();
        var bulkBlocked = await Json(await bil.PostAsync("/api/v1/usage/queue-all", null));
        Assert.Contains(bulkBlocked.GetProperty("blockedItems").EnumerateArray(), b => b.GetProperty("id").GetInt64() == v2 && b.GetProperty("deliveredAs").GetString() == txn.GetProperty("txnNo").GetString());
        Assert.Equal("CALCULATED", (await Json(await bil.GetAsync($"/api/v1/usage/{v2}"))).GetProperty("txn").GetProperty("status").GetString());
        await using (var s = await MdmsFixture.Open(f.AppConnection))
        {
            Assert.Equal(0, await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.billing_outbox WHERE usage_txn_id = @id", new { id = v2 }));

            // Retry all: a DEAD delivery goes back to PENDING with the same idempotency key.
            await s.ExecuteAsync("UPDATE mdm.billing_outbox SET status = 'DEAD', last_error = 'test' WHERE usage_txn_id = @id", new { id = txnId });
            var outboxId = await s.ScalarAsync<long>("SELECT id FROM mdm.billing_outbox WHERE usage_txn_id = @id", new { id = txnId });
            var retried = await Json(await bil.PostAsync("/api/v1/outbox/retry-all", null));
            Assert.Contains(retried.GetProperty("retriedIds").EnumerateArray(), id => id.GetInt64() == outboxId);
            Assert.Equal("PENDING", await s.ScalarAsync<string>("SELECT status FROM mdm.billing_outbox WHERE id = @id", new { id = outboxId }));
            Assert.Equal(txn.GetProperty("idempotencyKey").GetString(), await s.ScalarAsync<string>("SELECT idempotency_key FROM mdm.billing_outbox WHERE id = @id", new { id = outboxId }));
            var none = await Json(await bil.PostAsync("/api/v1/outbox/retry-all", null));
            Assert.Equal(0, none.GetProperty("retried").GetInt32());
        }
    }

    private sealed record ArchiveState(long Id, string Status, string? ArchiveUri, long? RowCount, string? ChecksumSha256, string? ErrorText);

    private sealed record CommissionStatus(string MeterNo, string Status, string? ErrorText);

    private sealed record CommissionedDevice(long Id, string ServiceType, string Status, string Source);
}
