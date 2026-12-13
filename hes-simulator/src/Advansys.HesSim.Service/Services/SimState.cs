using System.Collections.Concurrent;
using Advansys.HesSim.Generation;
using Advansys.HesSim.Options;

namespace Advansys.HesSim.Services;

/// <summary>Feed settings that can be changed at run time (API <c>PUT /settings</c>).</summary>
public sealed record FeedSettings
{
    /// <summary>Gets the messages per second.</summary>
    public double RatePerSecond { get; init; }

    /// <summary>Gets the messages per transaction.</summary>
    public int BatchSize { get; init; }

    /// <summary>Gets the defect share in percent.</summary>
    public double DefectPercent { get; init; }

    /// <summary>Gets the defect types in use.</summary>
    public IReadOnlyList<DefectType> DefectTypes { get; init; } = DefectInjector.All;

    /// <summary>Gets the late share in percent.</summary>
    public double LatePercent { get; init; }

    /// <summary>Gets the delay of late messages and corrections in minutes.</summary>
    public int LateDelayMinutes { get; init; }

    /// <summary>Gets the share of defective messages later corrected (percent).</summary>
    public double CorrectionPercent { get; init; }

    /// <summary>Gets the events per meter per day.</summary>
    public double EventsPerMeterPerDay { get; init; }

    /// <summary>Gets the new meters per day.</summary>
    public int CommissionPerDay { get; init; }

    /// <summary>Gets the command polling interval in seconds.</summary>
    public int CommandPollSeconds { get; init; }

    /// <summary>Gets the share of commands that fail (percent).</summary>
    public double CommandFailurePercent { get; init; }

    /// <summary>Creates the settings from configuration.</summary>
    public static FeedSettings From(SimulatorOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);
        return new FeedSettings
        {
            RatePerSecond = o.Feed.RatePerSecond,
            BatchSize = o.Feed.BatchSize,
            DefectPercent = o.Feed.DefectPercent,
            DefectTypes = DefectInjector.Parse(o.Feed.DefectTypes),
            LatePercent = o.Feed.LatePercent,
            LateDelayMinutes = o.Feed.LateDelayMinutes,
            CorrectionPercent = o.Feed.CorrectionPercent,
            EventsPerMeterPerDay = o.Feed.Events.PerMeterPerDay,
            CommissionPerDay = o.Feed.Events.CommissionPerDay,
            CommandPollSeconds = o.Commands.PollSeconds,
            CommandFailurePercent = o.Commands.FailurePercent,
        };
    }

    /// <summary>Validates ranges; returns an error text or null.</summary>
    public string? Validate()
    {
        if (this.RatePerSecond is <= 0 or > 10000)
        {
            return "ratePerSecond must be in (0, 10000].";
        }

        if (this.BatchSize is < 1 or > 5000)
        {
            return "batchSize must be in [1, 5000].";
        }

        if (this.DefectPercent is < 0 or > 100 || this.LatePercent is < 0 or > 100 || this.CorrectionPercent is < 0 or > 100 || this.CommandFailurePercent is < 0 or > 100)
        {
            return "percentages must be in [0, 100].";
        }

        if (this.LateDelayMinutes is < 0 or > 1440 || this.EventsPerMeterPerDay is < 0 or > 10 || this.CommissionPerDay is < 0 or > 1000 || this.CommandPollSeconds is < 1 or > 3600)
        {
            return "lateDelayMinutes [0,1440], eventsPerMeterPerDay [0,10], commissionPerDay [0,1000], commandPollSeconds [1,3600].";
        }

        return null;
    }
}

/// <summary>A message summary for the activity lists.</summary>
public sealed record MessageInfo(DateTime SentAtUtc, string BatchRef, string CorrId, string MeterNo, DateOnly ReadDate, int Intervals, bool IsLate, bool IsResend, string? Defect, string Origin);

/// <summary>An event summary for the activity lists.</summary>
public sealed record EventInfo(DateTime OccurredAtUtc, string EventRef, string MeterNo, string EventCode, string Severity, string? Details);

/// <summary>A log line.</summary>
public sealed record LogLine(DateTime AtUtc, string Level, string Text);

/// <summary>Progress of the current or last back-fill.</summary>
public sealed record BackfillProgress(bool Running, long? RunId, DateOnly From, DateOnly To, int Meters, long Done, long Total, long Messages, string? Error, DateTime StartedAtUtc, DateTime? FinishedAtUtc);

/// <summary>Counters, settings and recent activity shared by the feed, executor, back-fill, scenarios and API.</summary>
public sealed class SimState
{
    private const int Keep = 200;
    private readonly ConcurrentQueue<MessageInfo> messages = new();
    private readonly ConcurrentQueue<EventInfo> events = new();
    private readonly ConcurrentQueue<LogLine> log = new();
    private long sent;
    private long defects;
    private long late;
    private long corrections;
    private long duplicates;
    private long eventCount;
    private long commandsExecuted;
    private long commandsFailed;
    private long commandsExpired;
    private long commissioned;
    private FeedSettings settings;

    /// <summary>Initializes a new instance of the <see cref="SimState"/> class.</summary>
    public SimState(FeedSettings settings) => this.settings = settings ?? throw new ArgumentNullException(nameof(settings));

    /// <summary>Gets or sets the current feed settings.</summary>
    public FeedSettings Settings
    {
        get => Volatile.Read(ref this.settings);
        set => Volatile.Write(ref this.settings, value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>Gets or sets a value indicating whether the feed is running.</summary>
    public bool FeedRunning { get; set; }

    /// <summary>Gets or sets the date being collected.</summary>
    public DateOnly? CollectingDate { get; set; }

    /// <summary>Gets or sets the messages planned for the collecting date.</summary>
    public int PlannedToday { get; set; }

    /// <summary>Gets or sets the messages still to send for the collecting date (incl. late and corrections pending).</summary>
    public int RemainingToday { get; set; }

    /// <summary>Gets or sets the current feed run id.</summary>
    public long? FeedRunId { get; set; }

    /// <summary>Gets or sets the back-fill progress.</summary>
    public BackfillProgress? Backfill { get; set; }

    /// <summary>Gets or sets the last clean message delivered (for the duplicate-message scenario).</summary>
    public LandingMessage? LastMessage { get; set; }

    /// <summary>Gets a snapshot of the counters.</summary>
    public IReadOnlyDictionary<string, long> Counters => new Dictionary<string, long>(StringComparer.Ordinal)
    {
        ["sent"] = Interlocked.Read(ref this.sent),
        ["defects"] = Interlocked.Read(ref this.defects),
        ["late"] = Interlocked.Read(ref this.late),
        ["corrections"] = Interlocked.Read(ref this.corrections),
        ["duplicates"] = Interlocked.Read(ref this.duplicates),
        ["events"] = Interlocked.Read(ref this.eventCount),
        ["commandsExecuted"] = Interlocked.Read(ref this.commandsExecuted),
        ["commandsFailed"] = Interlocked.Read(ref this.commandsFailed),
        ["commandsExpired"] = Interlocked.Read(ref this.commandsExpired),
        ["commissioned"] = Interlocked.Read(ref this.commissioned),
    };

    /// <summary>Gets recent messages, newest first.</summary>
    public IReadOnlyList<MessageInfo> RecentMessages => this.messages.Reverse().ToList();

    /// <summary>Gets recent events, newest first.</summary>
    public IReadOnlyList<EventInfo> RecentEvents => this.events.Reverse().ToList();

    /// <summary>Gets the activity log, newest first.</summary>
    public IReadOnlyList<LogLine> Log => this.log.Reverse().ToList();

    /// <summary>Records delivered messages and events.</summary>
    public void Delivered(IEnumerable<LandingMessage> delivered, IEnumerable<DeviceEventRow> evs, string origin)
    {
        ArgumentNullException.ThrowIfNull(delivered);
        ArgumentNullException.ThrowIfNull(evs);
        foreach (var m in delivered)
        {
            Interlocked.Increment(ref this.sent);
            if (m.Defect is { } d)
            {
                if (d.StartsWith(nameof(DefectType.Duplicate), StringComparison.Ordinal))
                {
                    if (!d.Contains("original", StringComparison.Ordinal))
                    {
                        Interlocked.Increment(ref this.duplicates);
                        Interlocked.Increment(ref this.defects);
                    }
                }
                else
                {
                    Interlocked.Increment(ref this.defects);
                }
            }
            else if (!m.IsResend && m.SourceSystem == "HES_SIM")
            {
                this.LastMessage = m;
            }

            if (m.IsLate)
            {
                Interlocked.Increment(ref this.late);
            }

            if (m.IsResend)
            {
                Interlocked.Increment(ref this.corrections);
            }

            Push(this.messages, new MessageInfo(m.SentAtUtc, m.BatchRef, m.CorrId, m.MeterNo, m.ReadDate, m.Intervals.Count, m.IsLate, m.IsResend, m.Defect, origin));
        }

        foreach (var e in evs)
        {
            Interlocked.Increment(ref this.eventCount);
            Push(this.events, new EventInfo(e.OccurredAtUtc, e.EventRef, e.MeterNo, e.EventCode, e.Severity, e.Details));
        }
    }

    /// <summary>Records a command outcome.</summary>
    public void CommandDone(string status)
    {
        switch (status)
        {
            case "EXECUTED":
                Interlocked.Increment(ref this.commandsExecuted);
                break;
            case "FAILED":
                Interlocked.Increment(ref this.commandsFailed);
                break;
            default:
                Interlocked.Increment(ref this.commandsExpired);
                break;
        }
    }

    /// <summary>Records expired commands.</summary>
    public void CommandsExpired(int n) => Interlocked.Add(ref this.commandsExpired, n);

    /// <summary>Records commissioned meters.</summary>
    public void Commissioned(int n) => Interlocked.Add(ref this.commissioned, n);

    /// <summary>Adds a log line.</summary>
    public void Write(string level, string text) => Push(this.log, new LogLine(DateTime.UtcNow, level, text));

    private static void Push<T>(ConcurrentQueue<T> queue, T item)
    {
        queue.Enqueue(item);
        while (queue.Count > Keep && queue.TryDequeue(out _))
        {
        }
    }
}
