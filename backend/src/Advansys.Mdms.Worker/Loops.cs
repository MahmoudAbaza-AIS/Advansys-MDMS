using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Ingestion;
using Advansys.Mdms.Application.Features.Usage;
using Advansys.Mdms.Domain.Time;

namespace Advansys.Mdms.Worker;

/// <summary>Worker settings (section <c>Mdms:Worker</c>).</summary>
public sealed class WorkerOptions
{
    /// <summary>Gets or sets the worker instance id (defaults to machine-process).</summary>
    public string? WorkerId { get; set; }

    /// <summary>Gets or sets the idle poll interval in milliseconds.</summary>
    public int PollMilliseconds { get; set; } = 2000;

    /// <summary>Gets or sets how many parallel ingestion loops run in this process.</summary>
    public int IngestionLoops { get; set; } = 2;

    /// <summary>Gets or sets the billing endpoint base URL (mock billing in test; contract Q-06).</summary>
    public string? BillingBaseUrl { get; set; }

    /// <summary>Gets or sets the optional API key sent to billing as X-Api-Key. Secret.</summary>
    public string? BillingApiKey { get; set; }

    /// <summary>Gets or sets the billing request timeout in seconds.</summary>
    public int BillingTimeoutSeconds { get; set; } = 15;

    /// <summary>Gets or sets the days before and after today for which partitions are kept ready.</summary>
    public int PartitionDaysBehind { get; set; } = 40;

    /// <summary>Gets or sets the days ahead for which partitions are created.</summary>
    public int PartitionDaysAhead { get; set; } = 14;

    /// <summary>Gets or sets which loops run (comma list; empty = all): ingestion, events, commissioning, commands, usage, billing, housekeeping, archive.</summary>
    public string? Loops { get; set; }

    /// <summary>Gets or sets the directory that receives partition archive files. Defaults to <c>archive</c> under the application directory.</summary>
    public string? ArchiveDirectory { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a partition with a VERIFIED archive may be dropped.
    /// False by default: destructive retention stays disabled until an operator enables it explicitly.
    /// </summary>
    public bool ArchiveAllowDrop { get; set; }

    /// <summary>Gets or sets the seconds between archive passes.</summary>
    public int ArchiveIntervalSeconds { get; set; } = 60;

    /// <summary>Directory used for archive files.</summary>
    public string ResolvedArchiveDirectory => string.IsNullOrWhiteSpace(this.ArchiveDirectory) ? Path.Combine(AppContext.BaseDirectory, "archive") : this.ArchiveDirectory;

    /// <summary>Resolved worker id.</summary>
    public string Id => this.WorkerId ?? $"{Environment.MachineName}-{Environment.ProcessId}";

    /// <summary>Whether a loop is enabled.</summary>
    public bool Runs(string loop) => string.IsNullOrWhiteSpace(this.Loops) || this.Loops.Split(',', StringSplitOptions.TrimEntries).Contains(loop, StringComparer.OrdinalIgnoreCase);
}

/// <summary>The worker acts as a system user for audit and attribution.</summary>
public sealed class WorkerUser(WorkerOptions o) : ICurrentUser
{
    /// <inheritdoc/>
    public bool IsAuthenticated => true;

    /// <inheritdoc/>
    public long? UserId => null;

    /// <inheritdoc/>
    public string Username => "worker:" + o.Id;

    /// <inheritdoc/>
    public IReadOnlyList<string> Roles => ["SYSTEM"];

    /// <inheritdoc/>
    public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();

    /// <inheritdoc/>
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");

    /// <inheritdoc/>
    public string? ClientIp => null;
}

/// <summary>Shared loop scaffolding: claim in a short transaction, process each item in its own transaction, record job runs, back off when idle or failing.</summary>
public abstract partial class LoopBase(string name, SqlDb db, WorkerOptions options, TimeProvider clock, ILogger logger) : BackgroundService
{
    /// <summary>Gets the database.</summary>
    protected SqlDb Db => db;

    /// <summary>Gets the options.</summary>
    protected WorkerOptions Options => options;

    /// <summary>Gets the clock.</summary>
    protected TimeProvider Clock => clock;

    /// <summary>Gets the logger.</summary>
    protected ILogger Logger => logger;

    /// <summary>Gets the time of the last successful iteration (health).</summary>
    public DateTimeOffset LastBeat { get; private set; } = DateTimeOffset.MinValue;

    /// <summary>Gets the loop name.</summary>
    public string Name => name;

    /// <summary>Runs one iteration; returns the number of items processed.</summary>
    protected abstract Task<int> RunOnceAsync(CancellationToken ct);

    /// <summary>Runs exactly one iteration now (operations tooling and integration tests).</summary>
    public Task<int> DrainOnceAsync(CancellationToken ct) => this.RunOnceAsync(ct);

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            int n;
            var started = clock.GetUtcNow().UtcDateTime;
            try
            {
                n = await this.RunOnceAsync(stoppingToken).ConfigureAwait(false);
                failures = 0;
                this.LastBeat = clock.GetUtcNow();
                if (n > 0)
                {
                    await this.RecordAsync(started, "OK", n, null, stoppingToken).ConfigureAwait(false);
                    LoopProcessed(logger, name, n);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
#pragma warning disable CA1031 // a loop must survive any single failure; the error is logged and recorded
            catch (Exception ex)
#pragma warning restore CA1031
            {
                failures++;
                n = 0;
                LoopFailed(logger, ex, name, failures);
                try
                {
                    await this.RecordAsync(started, "FAILED", 0, ex.Message, stoppingToken).ConfigureAwait(false);
                }
#pragma warning disable CA1031
                catch (Exception)
#pragma warning restore CA1031
                {
                    // database unavailable: keep backing off
                }
            }

            if (n == 0)
            {
                var delay = TimeSpan.FromMilliseconds(options.PollMilliseconds * Math.Min(30, Math.Pow(2, Math.Min(failures, 5))));
                await Task.Delay(delay, clock, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
            }
        }
    }

    private async Task RecordAsync(DateTime started, string status, long items, string? error, CancellationToken ct)
    {
        await using var s = await db.OpenAsync(ct).ConfigureAwait(false);
        await s.ExecuteAsync(
            "INSERT INTO mdm.job_run (job_name, worker_id, started_at_utc, finished_at_utc, status, items_processed, error_text) VALUES (@j, @w, @s, @f, @st, @n, @e)",
            new { j = name, w = options.Id, s = started, f = clock.GetUtcNow().UtcDateTime, st = status, n = items, e = error is { Length: > 2000 } ? error[..2000] : error },
            ct).ConfigureAwait(false);
    }

    [LoggerMessage(2000, LogLevel.Information, "{Loop}: processed {Count}")]
    private static partial void LoopProcessed(ILogger logger, string loop, int count);

    [LoggerMessage(2001, LogLevel.Error, "{Loop}: iteration failed ({Failures} in a row)")]
    private static partial void LoopFailed(ILogger logger, Exception ex, string loop, int failures);
}

/// <summary>Ingestion: claims landing messages (SKIP LOCKED / READPAST) and runs VEE.</summary>
public sealed partial class IngestionLoop(SqlDb db, WorkerOptions options, ISettings settings, IPartitionMaintenance partitions, TimeProvider clock, ILogger<IngestionLoop> logger, int index)
    : LoopBase($"ingestion-{index}", db, options, clock, logger)
{
    private static readonly ClaimSpec Claim = new("hes.read_batch", ["id", "read_date"], "status = 'NEW'", "received_at_utc, id", "PICKED", ["id", "read_date"]);
    private readonly HashSet<DateOnly> ensured = [];
    private ActiveRules? rules;
    private DateTimeOffset rulesAt;

    /// <inheritdoc/>
    protected override async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var batchSize = await settings.GetIntAsync("ingest.claim_batch_size", 100, ct).ConfigureAwait(false);
        var maxAttempts = await settings.GetIntAsync("ingest.max_attempts", 5, ct).ConfigureAwait(false);
        var cal = LocalCalendar.ForId(await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, ct).ConfigureAwait(false));
        IReadOnlyList<Claimed> claimed;
        await using (var s = await this.Db.OpenAsync(ct).ConfigureAwait(false))
        {
            await s.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
            claimed = await s.ClaimAsync<Claimed>(Claim, this.Options.Id + "/" + this.Name, this.Clock.GetUtcNow().UtcDateTime, batchSize, null, ct).ConfigureAwait(false);
            await s.CommitAsync(ct).ConfigureAwait(false);
        }

        if (claimed.Count == 0)
        {
            return 0;
        }

        await using var session = await this.Db.OpenAsync(ct).ConfigureAwait(false);
        if (this.rules is null || this.Clock.GetUtcNow() - this.rulesAt > TimeSpan.FromSeconds(30))
        {
            this.rules = await IngestionProcessor.LoadActiveRulesAsync(session, ct).ConfigureAwait(false);
            this.rulesAt = this.Clock.GetUtcNow();
        }

        foreach (var d in claimed.Select(c => c.ReadDate).Distinct().Where(d => !this.ensured.Contains(d)))
        {
            await partitions.EnsureAsync(session, d.AddDays(-1), d.AddDays(1), ct).ConfigureAwait(false);
            this.ensured.Add(d);
        }

        var processor = new IngestionProcessor(cal, "worker:" + this.Options.Id);
        foreach (var c in claimed)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await session.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
                await processor.ProcessAsync(session, c.Id, c.ReadDate, this.rules, this.Clock.GetUtcNow().UtcDateTime, ct).ConfigureAwait(false);
                await session.CommitAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                MessageFailed(this.Logger, ex, c.Id);
                await IngestionProcessor.FailAsync(session, c.Id, c.ReadDate, ex.GetType().Name + ": " + ex.Message, maxAttempts, this.Clock.GetUtcNow().UtcDateTime, ct).ConfigureAwait(false);
            }
        }

        return claimed.Count;
    }

    [LoggerMessage(2100, LogLevel.Warning, "Landing message {BatchId} failed; released for retry or marked ERROR")]
    private static partial void MessageFailed(ILogger logger, Exception ex, long batchId);

    private sealed record Claimed(long Id, DateOnly ReadDate);
}

/// <summary>Device events and commissioning notices.</summary>
public sealed class HesLoop(SqlDb db, WorkerOptions options, TimeProvider clock, ILogger<HesLoop> logger) : LoopBase("hes-events", db, options, clock, logger)
{
    /// <inheritdoc/>
    protected override async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var p = new HesProcessors("worker:" + this.Options.Id);
        var n = 0;
        foreach (var (spec, isEvent) in new[] { (HesProcessors.EventClaim, true), (HesProcessors.CommissioningClaim, false) })
        {
            IReadOnlyList<long> ids;
            await using (var s = await this.Db.OpenAsync(ct).ConfigureAwait(false))
            {
                await s.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
                ids = await s.ClaimAsync<long>(spec, this.Options.Id, this.Clock.GetUtcNow().UtcDateTime, 200, null, ct).ConfigureAwait(false);
                await s.CommitAsync(ct).ConfigureAwait(false);
            }

            await using var session = await this.Db.OpenAsync(ct).ConfigureAwait(false);
            foreach (var id in ids)
            {
                await session.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
                try
                {
                    _ = isEvent
                        ? await p.ProcessEventAsync(session, id, this.Clock.GetUtcNow().UtcDateTime, ct).ConfigureAwait(false)
                        : await p.ProcessCommissioningAsync(session, id, this.Clock.GetUtcNow().UtcDateTime, ct).ConfigureAwait(false);
                    await session.CommitAsync(ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    await session.ExecuteAsync($"UPDATE {spec.Table} SET status = 'ERROR', error_text = @e WHERE id = @id", new { e = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message, id }, ct).ConfigureAwait(false);
                }

                n++;
            }
        }

        // Simulated command dispatch, results and expiry.
        await using (var s = await this.Db.OpenAsync(ct).ConfigureAwait(false))
        {
            await s.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
            n += await p.SyncCommandsAsync(s, this.Clock.GetUtcNow().UtcDateTime, ct).ConfigureAwait(false);
            await s.CommitAsync(ct).ConfigureAwait(false);
        }

        return n;
    }
}

/// <summary>Usage requests (calculation runs here, never in the API).</summary>
public sealed class UsageLoop(SqlDb db, WorkerOptions options, ISettings settings, TimeProvider clock, ILogger<UsageLoop> logger) : LoopBase("usage", db, options, clock, logger)
{
    /// <inheritdoc/>
    protected override async Task<int> RunOnceAsync(CancellationToken ct)
    {
        IReadOnlyList<long> ids;
        await using (var s = await this.Db.OpenAsync(ct).ConfigureAwait(false))
        {
            await s.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
            ids = await s.ClaimAsync<long>(UsageProcessor.RequestClaim, this.Options.Id, this.Clock.GetUtcNow().UtcDateTime, 5, null, ct).ConfigureAwait(false);
            await s.CommitAsync(ct).ConfigureAwait(false);
        }

        if (ids.Count == 0)
        {
            return 0;
        }

        var cal = LocalCalendar.ForId(await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, ct).ConfigureAwait(false));
        var allowEstimated = await settings.GetBoolAsync("billing.allow_estimated", true, ct).ConfigureAwait(false);
        var processor = new UsageProcessor(cal);
        await using var session = await this.Db.OpenAsync(ct).ConfigureAwait(false);
        foreach (var id in ids)
        {
            await session.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
            try
            {
                await processor.ProcessRequestAsync(session, id, allowEstimated, this.Clock.GetUtcNow().UtcDateTime, ct).ConfigureAwait(false);
                await session.CommitAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                await session.ExecuteAsync("UPDATE mdm.usage_request SET status = 'FAILED', error_text = @e, finished_at_utc = @now WHERE id = @id", new { e = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message, now = this.Clock.GetUtcNow().UtcDateTime, id }, ct).ConfigureAwait(false);
            }
        }

        return ids.Count;
    }
}

/// <summary>Billing outbox delivery with retries and idempotency keys.</summary>
public sealed class BillingLoop(SqlDb db, WorkerOptions options, ISettings settings, IBillingClient client, TimeProvider clock, ILogger<BillingLoop> logger) : LoopBase("billing", db, options, clock, logger)
{
    /// <inheritdoc/>
    protected override async Task<int> RunOnceAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(this.Options.BillingBaseUrl))
        {
            return 0;
        }

        var now = this.Clock.GetUtcNow().UtcDateTime;
        IReadOnlyList<long> ids;
        await using (var s = await this.Db.OpenAsync(ct).ConfigureAwait(false))
        {
            await s.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
            ids = await s.ClaimAsync<long>(UsageProcessor.OutboxClaim, this.Options.Id, now, 20, new { due = now }, ct).ConfigureAwait(false);
            await s.CommitAsync(ct).ConfigureAwait(false);
        }

        var max = await settings.GetIntAsync("billing.max_attempts", 8, ct).ConfigureAwait(false);
        await using var session = await this.Db.OpenAsync(ct).ConfigureAwait(false);
        foreach (var id in ids)
        {
            await UsageProcessor.DeliverAsync(session, client, id, max, this.Clock.GetUtcNow().UtcDateTime, "worker:" + this.Options.Id, ct).ConfigureAwait(false);
        }

        return ids.Count;
    }
}

/// <summary>Housekeeping: stale-claim release and partition maintenance.</summary>
public sealed class HousekeepingLoop(SqlDb db, WorkerOptions options, ISettings settings, IPartitionMaintenance partitions, TimeProvider clock, ILogger<HousekeepingLoop> logger) : LoopBase("housekeeping", db, options, clock, logger)
{
    private DateOnly lastPartitionDay;

    /// <inheritdoc/>
    protected override async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var now = this.Clock.GetUtcNow().UtcDateTime;
        var stale = await settings.GetIntAsync("ingest.stale_claim_minutes", 10, ct).ConfigureAwait(false);
        await using var s = await this.Db.OpenAsync(ct).ConfigureAwait(false);
        var n = await HesProcessors.ReleaseStaleClaimsAsync(s, now, stale, ct).ConfigureAwait(false);
        var today = DateOnly.FromDateTime(now);
        if (today != this.lastPartitionDay)
        {
            n += await partitions.EnsureAsync(s, today.AddDays(-this.Options.PartitionDaysBehind), today.AddDays(this.Options.PartitionDaysAhead), ct).ConfigureAwait(false);
            this.lastPartitionDay = today;
        }

        await Task.Delay(TimeSpan.FromSeconds(30), this.Clock, ct).ConfigureAwait(false);
        return n;
    }
}

/// <summary>
/// Archive / retention: exports old partitions of tables whose retention policy an administrator enabled, verifies the
/// files and records the result in mdm.partition_archive. Does nothing while every policy is disabled. Drops a partition
/// only when Mdms:Worker:ArchiveAllowDrop is true and its archive is VERIFIED.
/// </summary>
public sealed class ArchiveLoop(SqlDb db, WorkerOptions options, Advansys.Mdms.Application.Features.Operations.ArchiveJob job, TimeProvider clock, ILogger<ArchiveLoop> logger) : LoopBase("archive", db, options, clock, logger)
{
    /// <inheritdoc/>
    protected override async Task<int> RunOnceAsync(CancellationToken ct)
    {
        await using var s = await this.Db.OpenAsync(ct).ConfigureAwait(false);
        var result = await job.RunAsync(
            s,
            new Advansys.Mdms.Application.Features.Operations.ArchiveOptions(this.Options.ResolvedArchiveDirectory, this.Options.ArchiveAllowDrop, "worker:" + this.Options.Id),
            ct).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, this.Options.ArchiveIntervalSeconds)), this.Clock, ct).ConfigureAwait(false);
        return result.Changed;
    }
}

/// <summary>Posts determinants to the billing REST endpoint (mock billing in test). Contract PROPOSED (Q-06).</summary>
public sealed class HttpBillingClient(HttpClient http, WorkerOptions options) : IBillingClient
{
    /// <inheritdoc/>
    public async Task<DeliveryResult> DeliverAsync(string idempotencyKey, string payloadJson, string? correlationId, CancellationToken cancellationToken)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(options.BillingBaseUrl!.TrimEnd('/') + "/"), "api/billing/determinants"))
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json"),
        };
        req.Headers.Add("Idempotency-Key", idempotencyKey);
        if (!string.IsNullOrEmpty(correlationId))
        {
            req.Headers.Add("X-Correlation-ID", correlationId);
        }

        if (!string.IsNullOrEmpty(options.BillingApiKey))
        {
            req.Headers.Add("X-Api-Key", options.BillingApiKey);
        }

        using var resp = await http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        if (resp.IsSuccessStatusCode)
        {
            var body = await resp.Content.ReadFromJsonAsync<Receipt>(cancellationToken).ConfigureAwait(false);
            return new DeliveryResult(true, false, body?.ReceiptId, null);
        }

        var permanent = (int)resp.StatusCode is >= 400 and < 500 && resp.StatusCode is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);
        return new DeliveryResult(false, permanent, null, $"HTTP {((int)resp.StatusCode).ToString(CultureInfo.InvariantCulture)} {resp.ReasonPhrase}");
    }

    private sealed record Receipt(string ReceiptId);
}

/// <summary>The worker never signs users in; the auth handlers registered by the mediator are unused here.</summary>
public sealed class WorkerAuthInfo : Application.Features.Auth.IAuthInfo, Application.Features.Auth.ITokenIssuer
{
    /// <inheritdoc/>
    public string Mode => "Worker";

    /// <inheritdoc/>
    public string? OidcAuthority => null;

    /// <inheritdoc/>
    public string? OidcClientId => null;

    /// <inheritdoc/>
    public string? OidcScopes => null;

    /// <inheritdoc/>
    public TimeSpan AccessTokenLifetime => TimeSpan.Zero;

    /// <inheritdoc/>
    public TimeSpan RefreshTokenLifetime => TimeSpan.Zero;

    /// <inheritdoc/>
    public (string Token, DateTime ExpiresAtUtc) Issue(long userId, string username, IReadOnlyList<string> roles) => throw new NotSupportedException("The worker does not issue tokens.");
}
