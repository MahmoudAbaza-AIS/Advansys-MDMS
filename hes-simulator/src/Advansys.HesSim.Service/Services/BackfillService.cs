using Advansys.HesSim.Generation;

namespace Advansys.HesSim.Services;

/// <summary>A back-fill request (API body and CLI options).</summary>
/// <param name="From">First local date.</param>
/// <param name="To">Last local date (not later than yesterday).</param>
/// <param name="Meters">Number of meters; null for all.</param>
/// <param name="DefectPercent">Defect share; null for the feed setting.</param>
/// <param name="DefectTypes">Defect types; null for the feed setting.</param>
public sealed record BackfillRequest(DateOnly From, DateOnly To, int? Meters = null, double? DefectPercent = null, IReadOnlyList<DefectType>? DefectTypes = null);

/// <summary>Result of a back-fill.</summary>
public sealed record BackfillResult(long RunId, int Days, int Meters, long Messages, long Defects, long Corrections, long Intervals, long Registers, long Events, double Seconds);

/// <summary>Writes past days as fast as the database allows (one transaction per <c>BatchSize</c> messages).</summary>
public sealed class BackfillService
{
    private readonly SimContext ctx;
    private int running;

    /// <summary>Initializes a new instance of the <see cref="BackfillService"/> class.</summary>
    public BackfillService(SimContext ctx) => this.ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));

    /// <summary>Validates a request; returns an error text or null.</summary>
    public string? Validate(BackfillRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var yesterday = this.ctx.LocalToday.AddDays(-1);
        if (request.From > request.To)
        {
            return "from must not be after to.";
        }

        if (request.To > yesterday)
        {
            return $"to must not be later than yesterday ({yesterday:yyyy-MM-dd}); days are sent once they are complete.";
        }

        if (request.To.DayNumber - request.From.DayNumber > 366)
        {
            return "at most 367 days per back-fill.";
        }

        if (request.Meters is < 1)
        {
            return "meters must be positive.";
        }

        return request.DefectPercent is < 0 or > 100 ? "defectPercent must be in [0, 100]." : null;
    }

    /// <summary>Starts a back-fill in the background (API). Returns false when one is already running.</summary>
    public bool TryStart(BackfillRequest request, string startedBy)
    {
        if (Interlocked.CompareExchange(ref this.running, 1, 0) != 0)
        {
            return false;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await this.RunCoreAsync(request, startedBy, CancellationToken.None);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                var p = this.ctx.State.Backfill;
                this.ctx.State.Backfill = p is null ? null : p with { Running = false, Error = ex.Message, FinishedAtUtc = this.ctx.UtcNow };
                this.ctx.State.Write("ERROR", "Back-fill failed: " + ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref this.running, 0);
            }
        });
        return true;
    }

    /// <summary>Runs a back-fill to completion (CLI and tests).</summary>
    public async Task<BackfillResult> RunAsync(BackfillRequest request, string startedBy, CancellationToken ct)
    {
        if (Interlocked.CompareExchange(ref this.running, 1, 0) != 0)
        {
            throw new InvalidOperationException("A back-fill is already running.");
        }

        try
        {
            return await this.RunCoreAsync(request, startedBy, ct);
        }
        finally
        {
            Interlocked.Exchange(ref this.running, 0);
        }
    }

    private async Task<BackfillResult> RunCoreAsync(BackfillRequest request, string startedBy, CancellationToken ct)
    {
        var error = this.Validate(request);
        if (error is not null)
        {
            throw new ArgumentException(error, nameof(request));
        }

        var started = System.Diagnostics.Stopwatch.StartNew();
        var settings = this.ctx.State.Settings;
        double defectPct = request.DefectPercent ?? settings.DefectPercent;
        var types = request.DefectTypes is { Count: > 0 } t ? t : settings.DefectTypes;
        var meters = this.ctx.Fleet.Select(request.Meters);
        int days = request.To.DayNumber - request.From.DayNumber + 1;
        long total = (long)days * meters.Count;
        var store = this.ctx.Store;
        await store.EnsurePartitionsAsync(request.From, request.To, ct);
        long runId = await store.StartRunAsync("BACKFILL", null, meters.Count, this.ctx.Options.Fleet.Seed, defectPct, string.Join(",", types), startedBy, ct);
        this.ctx.State.Backfill = new BackfillProgress(true, runId, request.From, request.To, meters.Count, 0, total, 0, null, this.ctx.UtcNow, null);
        this.ctx.State.Write("INFO", $"Back-fill {runId} started: {request.From:yyyy-MM-dd}..{request.To:yyyy-MM-dd}, {meters.Count} meters, defects {defectPct}%.");

        long messages = 0, defects = 0, corrections = 0, intervals = 0, registers = 0, events = 0, done = 0;
        var batch = new List<LandingMessage>();
        var evBatch = new List<DeviceEventRow>();
        var pendingCorrections = new List<LandingMessage>();
        int batchSize = Math.Max(1, settings.BatchSize);

        async Task FlushAsync()
        {
            if (batch.Count == 0 && evBatch.Count == 0)
            {
                return;
            }

            var c = await this.ctx.DeliverAsync(batch, evBatch, "backfill", ct);
            messages += c.Batches;
            intervals += c.Intervals;
            registers += c.Registers;
            events += c.Events;
            batch.Clear();
            evBatch.Clear();
            this.ctx.State.Backfill = this.ctx.State.Backfill! with { Done = done, Messages = messages };
        }

        for (var date = request.From; date <= request.To; date = date.AddDays(1))
        {
            foreach (var meter in meters)
            {
                var produced = this.ctx.Factory.Produce(meter, date, this.ctx.UtcNow, defectPct, types, settings.CorrectionPercent, settings.EventsPerMeterPerDay, isLate: false);
                batch.AddRange(produced.Messages);
                evBatch.AddRange(produced.Events);
                if (produced.Defect is not null)
                {
                    defects++;
                }

                if (produced.Correction is { } corr)
                {
                    pendingCorrections.Add(corr);
                }

                done++;
                if (batch.Count >= batchSize)
                {
                    await FlushAsync();
                }
            }
        }

        // Corrections follow the originals, as a head-end would resend after its own checks.
        var now = this.ctx.UtcNow;
        foreach (var corr in pendingCorrections)
        {
            batch.Add(corr with { SentAtUtc = now });
            corrections++;
            if (batch.Count >= batchSize)
            {
                await FlushAsync();
            }
        }

        await FlushAsync();
        await store.UpdateRunAsync(runId, messages, this.ctx.UtcNow, ct);
        started.Stop();
        this.ctx.State.Backfill = this.ctx.State.Backfill! with { Running = false, Done = done, Messages = messages, FinishedAtUtc = this.ctx.UtcNow };
        var result = new BackfillResult(runId, days, meters.Count, messages, defects, corrections, intervals, registers, events, Math.Round(started.Elapsed.TotalSeconds, 2));
        this.ctx.State.Write("INFO", $"Back-fill {runId} finished: {messages} messages ({defects} defective, {corrections} corrections), {intervals} intervals, {events} events in {result.Seconds} s.");
        return result;
    }
}
