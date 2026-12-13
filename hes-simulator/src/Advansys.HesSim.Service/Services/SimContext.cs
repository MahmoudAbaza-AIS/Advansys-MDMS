using Advansys.Data;
using Advansys.Data.PostgreSql;
using Advansys.HesSim.Data;
using Advansys.HesSim.Generation;
using Advansys.HesSim.Options;
using Advansys.Mdms.Domain.Time;

namespace Advansys.HesSim.Services;

/// <summary>Raised when an operation needs the database but none is configured.</summary>
public sealed class DatabaseNotConfiguredException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="DatabaseNotConfiguredException"/> class.</summary>
    public DatabaseNotConfiguredException()
        : base("Simulator:Database:ConnectionString is not set.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DatabaseNotConfiguredException"/> class.</summary>
    public DatabaseNotConfiguredException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DatabaseNotConfiguredException"/> class.</summary>
    public DatabaseNotConfiguredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Everything the simulator components share: options, calendar, generator, fleet, store and state.</summary>
public sealed class SimContext
{
    private readonly HesStore? store;

    /// <summary>Initializes a new instance of the <see cref="SimContext"/> class.</summary>
    public SimContext(SimulatorOptions options, TimeProvider time)
    {
        this.Options = options ?? throw new ArgumentNullException(nameof(options));
        this.Time = time ?? throw new ArgumentNullException(nameof(time));
        this.Calendar = LocalCalendar.ForId(options.TimeZone);
        this.Consumption = new ConsumptionModel(options.Fleet.Seed, this.Calendar);
        this.Generator = new ReadingGenerator(this.Consumption);
        this.Factory = new MessageFactory(this.Generator);
        this.Fleet = new FleetRegistry(options.Fleet, this.Consumption);
        this.State = new SimState(FeedSettings.From(options));
        if (!string.IsNullOrWhiteSpace(options.Database.ConnectionString))
        {
            if (!string.Equals(options.Database.Provider, "PostgreSql", StringComparison.OrdinalIgnoreCase))
            {
                throw new NotSupportedException($"Database provider '{options.Database.Provider}' is not implemented by the simulator; use PostgreSql.");
            }

            this.store = new HesStore(new SqlDb(new PostgreSqlModule(), options.Database.ConnectionString, options.Database.CommandTimeoutSeconds));
        }
    }

    /// <summary>Gets the options.</summary>
    public SimulatorOptions Options { get; }

    /// <summary>Gets the clock.</summary>
    public TimeProvider Time { get; }

    /// <summary>Gets the local calendar.</summary>
    public LocalCalendar Calendar { get; }

    /// <summary>Gets the consumption model.</summary>
    public ConsumptionModel Consumption { get; }

    /// <summary>Gets the reading generator.</summary>
    public ReadingGenerator Generator { get; }

    /// <summary>Gets the message factory.</summary>
    public MessageFactory Factory { get; }

    /// <summary>Gets the fleet.</summary>
    public FleetRegistry Fleet { get; }

    /// <summary>Gets the shared state.</summary>
    public SimState State { get; }

    /// <summary>Gets a value indicating whether a database is configured.</summary>
    public bool HasDatabase => this.store is not null;

    /// <summary>Gets the store; throws when no database is configured.</summary>
    public HesStore Store => this.store ?? throw new DatabaseNotConfiguredException();

    /// <summary>Gets the current UTC time.</summary>
    public DateTime UtcNow => this.Time.GetUtcNow().UtcDateTime;

    /// <summary>Gets today's local date.</summary>
    public DateOnly LocalToday => this.Calendar.LocalDateOf(this.UtcNow);

    /// <summary>Synchronises hes.meter with the fleet: inserts missing fleet meters, loads commissioned meters and relay states.</summary>
    public async Task SyncFleetAsync(CancellationToken ct)
    {
        var store = this.Store;
        var inserted = await store.InsertMissingMetersAsync(this.Fleet.BaseFleet, ct);
        var rows = await store.ListMetersAsync(ct);
        this.Fleet.AddKnown(rows.Select(r => (r.MeterNo, r.ServiceType, r.RelayState, r.Commissioned)));
        this.State.Write("INFO", $"Fleet synchronised with hes.meter: {inserted} inserted, {rows.Count} known, {this.Fleet.Count} in fleet.");
    }

    /// <summary>Writes messages and events in one transaction and records them in the activity state.</summary>
    public async Task<WriteCounts> DeliverAsync(IReadOnlyList<LandingMessage> messages, IReadOnlyList<DeviceEventRow> events, string origin, CancellationToken ct)
    {
        var counts = await this.Store.WriteAsync(messages, events, ct);
        this.State.Delivered(messages, events, origin);
        return counts;
    }

    /// <summary>Commissions new meters: writes hes.commissioning and hes.meter.</summary>
    public async Task<IReadOnlyList<SimMeter>> CommissionAsync(int count, CancellationToken ct)
    {
        var now = this.UtcNow;
        var meters = this.Fleet.Commission(count, this.LocalToday, unchecked((int)now.Ticks));
        var rows = meters.Select(m => new CommissioningRow(m, now, LandingMessage.NewCorrId())).ToList();
        await this.Store.WriteCommissioningAsync(rows, ct);
        this.State.Commissioned(rows.Count);
        this.State.Write("INFO", $"Commissioned {rows.Count} meter(s): {string.Join(", ", meters.Select(m => m.MeterNo))}.");
        return meters;
    }
}
