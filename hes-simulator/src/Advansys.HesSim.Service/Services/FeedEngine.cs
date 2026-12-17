using Advansys.HesSim.Generation;

namespace Advansys.HesSim.Services;

/// <summary>
/// Sends the messages of the collecting day (yesterday in the simulator's time zone) at the configured rate:
/// late messages after a delay, corrections for a share of defective messages, events and new meters.
/// Starts only on request unless <c>Simulator:Feed:AutoStart</c> is true.
/// </summary>
public sealed class FeedEngine : BackgroundService
{
    private readonly SimContext ctx;
    private readonly ILogger<FeedEngine> logger;
    private readonly object gate = new();
    private readonly SemaphoreSlim planGate = new(1, 1);
    private readonly Queue<SimMeter> plan = new();
    private int extraIndex;
    private readonly List<(DateTime DueUtc, LandingMessage Message)> delayed = [];
    private DateOnly? planDate;
    private int commissionedToday;
    private double tokens;
    private DateTime lastTick;
    private DateTime lastRunUpdate;

    /// <summary>Initializes a new instance of the <see cref="FeedEngine"/> class.</summary>
    public FeedEngine(SimContext ctx, ILogger<FeedEngine> logger)
    {
        this.ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Starts the feed. Returns false when it is already running.</summary>
    public async Task<bool> StartFeedAsync(string startedBy, CancellationToken ct)
    {
        lock (this.gate)
        {
            if (this.ctx.State.FeedRunning)
            {
                return false;
            }

            this.ctx.State.FeedRunning = true;
        }

        var s = this.ctx.State.Settings;
        try
        {
            this.ctx.State.FeedRunId = await this.ctx.Store.StartRunAsync("FEED", null, this.ctx.Fleet.Count, this.ctx.Options.Fleet.Seed, s.DefectPercent, string.Join(",", s.DefectTypes), startedBy, ct);
        }
        catch
        {
            this.ctx.State.FeedRunning = false;
            throw;
        }

        this.lastTick = this.ctx.UtcNow;
        this.tokens = 0;
        this.ctx.State.Write("INFO", $"Feed started (run {this.ctx.State.FeedRunId}).");
        return true;
    }

    /// <summary>Stops the feed. Returns false when it was not running.</summary>
    public async Task<bool> StopFeedAsync(CancellationToken ct)
    {
        lock (this.gate)
        {
            if (!this.ctx.State.FeedRunning)
            {
                return false;
            }

            this.ctx.State.FeedRunning = false;
        }

        if (this.ctx.State.FeedRunId is { } id)
        {
            await this.ctx.Store.UpdateRunAsync(id, this.ctx.State.Counters["sent"], this.ctx.UtcNow, ct);
        }

        this.ctx.State.Write("INFO", $"Feed stopped (run {this.ctx.State.FeedRunId}).");
        this.ctx.State.FeedRunId = null;
        return true;
    }

    /// <summary>Runs one feed step: plan the day, send what the rate allows, commission due meters. Public for tests.</summary>
    public async Task<int> StepAsync(CancellationToken ct)
    {
        await this.planGate.WaitAsync(ct);
        try
        {
            return await this.StepCoreAsync(ct);
        }
        finally
        {
            this.planGate.Release();
        }
    }

    /// <summary>
    /// Sends <paramref name="count"/> messages for the collecting day immediately (control page "Send now"), with the current
    /// defect settings. Takes the next meters of today's plan; when the plan is empty it cycles through the fleet.
    /// </summary>
    public async Task<int> SendNowAsync(int count, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 500);
        await this.planGate.WaitAsync(ct);
        try
        {
            var now = this.ctx.UtcNow;
            var settings = this.ctx.State.Settings;
            var collect = this.ctx.LocalToday.AddDays(-1);
            if (this.planDate != collect)
            {
                await this.PlanAsync(collect, settings, ct);
            }

            var batch = new List<LandingMessage>();
            var events = new List<DeviceEventRow>();
            var fleet = this.ctx.Fleet.All;
            for (var i = 0; i < count && fleet.Count > 0; i++)
            {
                var meter = this.plan.Count > 0 ? this.plan.Dequeue() : fleet[this.extraIndex++ % fleet.Count];
                var produced = this.ctx.Factory.Produce(meter, collect, now, settings.DefectPercent, settings.DefectTypes, settings.CorrectionPercent, settings.EventsPerMeterPerDay, false);
                batch.AddRange(produced.Messages);
                events.AddRange(produced.Events);
            }

            await this.ctx.DeliverAsync(batch, events, "send-now", ct);
            this.ctx.State.RemainingToday = this.plan.Count + this.delayed.Count;
            return batch.Count;
        }
        finally
        {
            this.planGate.Release();
        }
    }

    private async Task<int> StepCoreAsync(CancellationToken ct)
    {
        var now = this.ctx.UtcNow;
        var settings = this.ctx.State.Settings;
        var collect = this.ctx.LocalToday.AddDays(-1);
        if (this.planDate != collect)
        {
            await this.PlanAsync(collect, settings, ct);
        }

        double elapsed = Math.Max(0, (now - this.lastTick).TotalSeconds);
        this.lastTick = now;
        this.tokens = Math.Min(this.tokens + (elapsed * settings.RatePerSecond), Math.Max(1, settings.BatchSize));
        int allowed = (int)Math.Floor(this.tokens);
        int sent = 0;
        while (allowed > 0)
        {
            int take = Math.Min(allowed, settings.BatchSize);
            var batch = new List<LandingMessage>();
            var events = new List<DeviceEventRow>();
            for (int i = this.delayed.Count - 1; i >= 0 && batch.Count < take; i--)
            {
                if (this.delayed[i].DueUtc <= now)
                {
                    batch.Add(this.delayed[i].Message with { SentAtUtc = now });
                    this.delayed.RemoveAt(i);
                }
            }

            while (batch.Count < take && this.plan.Count > 0)
            {
                var meter = this.plan.Dequeue();
                var lateRng = new DetRandom(this.ctx.Options.Fleet.Seed, meter.Key, collect.DayNumber, DetRandom.Tag("late"));
                bool late = lateRng.Chance(settings.LatePercent);
                var produced = this.ctx.Factory.Produce(meter, collect, now, settings.DefectPercent, settings.DefectTypes, settings.CorrectionPercent, settings.EventsPerMeterPerDay, late);
                events.AddRange(produced.Events);
                if (produced.Correction is { } corr)
                {
                    this.delayed.Add((now.AddMinutes(settings.LateDelayMinutes), corr));
                }

                if (late)
                {
                    foreach (var m in produced.Messages)
                    {
                        this.delayed.Add((now.AddMinutes(settings.LateDelayMinutes), m));
                    }
                }
                else
                {
                    batch.AddRange(produced.Messages);
                }
            }

            if (batch.Count == 0 && events.Count == 0)
            {
                break;
            }

            await this.ctx.DeliverAsync(batch, events, "feed", ct);
            sent += batch.Count;
            allowed -= Math.Max(1, batch.Count);
            this.tokens -= Math.Max(1, batch.Count);
        }

        this.ctx.State.RemainingToday = this.plan.Count + this.delayed.Count;
        await this.CommissionDueAsync(now, settings, ct);
        if (this.ctx.State.FeedRunId is { } runId && (now - this.lastRunUpdate).TotalSeconds >= 10)
        {
            this.lastRunUpdate = now;
            await this.ctx.Store.UpdateRunAsync(runId, this.ctx.State.Counters["sent"], null, ct);
        }

        return sent;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (this.ctx.Options.Feed.AutoStart)
        {
            try
            {
                await this.StartFeedAsync("autostart", stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Failed(this.logger, ex, "Feed auto-start");
                this.ctx.State.Write("ERROR", "Feed auto-start failed: " + ex.Message);
            }
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (this.ctx.State.FeedRunning)
                {
                    await this.StepAsync(stoppingToken);
                }
                else
                {
                    this.lastTick = this.ctx.UtcNow;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Failed(this.logger, ex, "Feed step");
                this.ctx.State.Write("ERROR", "Feed step failed: " + ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), stoppingToken);
        }
    }

    private async Task PlanAsync(DateOnly collect, FeedSettings settings, CancellationToken ct)
    {
        await this.ctx.Store.EnsurePartitionsAsync(collect, collect.AddDays(1), ct);
        var already = await this.ctx.Store.MetersWithStandardMessageAsync(collect, ct);
        var meters = this.ctx.Fleet.All.Where(m => !already.Contains(m.MeterNo)).ToList();
        new DetRandom(this.ctx.Options.Fleet.Seed, collect.DayNumber, DetRandom.Tag("plan")).Shuffle(meters);
        this.plan.Clear();
        foreach (var m in meters)
        {
            this.plan.Enqueue(m);
        }

        this.planDate = collect;
        this.commissionedToday = 0;
        this.ctx.State.CollectingDate = collect;
        this.ctx.State.PlannedToday = meters.Count;
        this.ctx.State.RemainingToday = meters.Count + this.delayed.Count;
        this.ctx.State.Write("INFO", $"Collecting {collect:yyyy-MM-dd}: {meters.Count} messages planned, {already.Count} already landed; rate {settings.RatePerSecond}/s.");
    }

    private async Task CommissionDueAsync(DateTime now, FeedSettings settings, CancellationToken ct)
    {
        if (settings.CommissionPerDay <= 0)
        {
            return;
        }

        var today = this.ctx.LocalToday;
        var start = this.ctx.Calendar.StartUtc(today);
        double fraction = (now - start).TotalHours / this.ctx.Consumption.DayHours(today);
        int due = (int)Math.Floor(settings.CommissionPerDay * Math.Clamp(fraction, 0, 1)) - this.commissionedToday;
        if (due > 0)
        {
            await this.ctx.CommissionAsync(due, ct);
            this.commissionedToday += due;
        }
    }
}
