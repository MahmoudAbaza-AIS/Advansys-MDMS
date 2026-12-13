using System.Globalization;
using Advansys.HesSim.Generation;

namespace Advansys.HesSim.Options;

/// <summary>Root of the <c>Simulator</c> configuration section (HES Simulator Guide §7).</summary>
public sealed class SimulatorOptions
{
    /// <summary>Configuration section name.</summary>
    public const string Section = "Simulator";

    /// <summary>Gets or sets the business time zone; must equal the MDMS <c>Mdms:TimeZone</c>.</summary>
    public string TimeZone { get; set; } = "Africa/Cairo";

    /// <summary>Gets or sets the optional API key; when set, <c>/api/v1/sim/*</c> requires header <c>X-Api-Key</c>.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Gets or sets a value indicating whether the simulator may start in the Production environment.</summary>
    public bool AllowInProduction { get; set; }

    /// <summary>Gets or sets the instance name written to <c>picked_by</c> and <c>sim_run.started_by</c>.</summary>
    public string InstanceName { get; set; } = "hessim";

    /// <summary>Gets the database settings.</summary>
    public DatabaseOptions Database { get; init; } = new();

    /// <summary>Gets the fleet settings.</summary>
    public FleetOptions Fleet { get; init; } = new();

    /// <summary>Gets the feed settings.</summary>
    public FeedOptions Feed { get; init; } = new();

    /// <summary>Gets the command executor settings.</summary>
    public CommandOptions Commands { get; init; } = new();
}

/// <summary>Database settings: provider and a login in role <c>hes_writer</c>.</summary>
public sealed class DatabaseOptions
{
    /// <summary>Gets or sets the provider. Only <c>PostgreSql</c> is implemented.</summary>
    public string Provider { get; set; } = "PostgreSql";

    /// <summary>Gets or sets the connection string (login in role hes_writer).</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Gets or sets the command timeout.</summary>
    public int CommandTimeoutSeconds { get; set; } = 120;
}

/// <summary>Fleet settings.</summary>
public sealed class FleetOptions
{
    /// <summary>Gets or sets the number of electricity meters.</summary>
    public int ElectricityMeters { get; set; } = 1400;

    /// <summary>Gets or sets the number of water meters.</summary>
    public int WaterMeters { get; set; } = 600;

    /// <summary>Gets or sets the seed: same seed, same fleet and readings.</summary>
    public int Seed { get; set; } = 20261206;

    /// <summary>Gets or sets the first electricity number (EM100001).</summary>
    public int FirstElectricityNumber { get; set; } = 100001;

    /// <summary>Gets or sets the first water number (WM200001).</summary>
    public int FirstWaterNumber { get; set; } = 200001;

    /// <summary>Gets or sets the share of commercial meters.</summary>
    public double CommercialShare { get; set; } = 0.18;

    /// <summary>Gets or sets the share of three-phase electricity meters (ELEC-3P).</summary>
    public double ThreePhaseShare { get; set; } = 0.25;

    /// <summary>Gets or sets the number of meters whose register passes the dial maximum.</summary>
    public int RolloverMeters { get; set; } = 4;

    /// <summary>Gets or sets the local date the fleet was installed; registers are anchored at its start.</summary>
    public string EpochDate { get; set; } = "2026-01-01";

    /// <summary>Gets or sets the local date on which rollover meters pass the dial maximum.</summary>
    public string RolloverDate { get; set; } = "2026-12-06";

    /// <summary>Gets the parsed epoch date.</summary>
    public DateOnly Epoch => DateOnly.ParseExact(this.EpochDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Gets the parsed rollover date.</summary>
    public DateOnly Rollover => DateOnly.ParseExact(this.RolloverDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

/// <summary>Feed settings. Changeable at run time through <c>PUT /api/v1/sim/settings</c>.</summary>
public sealed class FeedOptions
{
    /// <summary>Gets or sets a value indicating whether the feed starts with the service. Default false.</summary>
    public bool AutoStart { get; set; }

    /// <summary>Gets or sets the messages per second.</summary>
    public double RatePerSecond { get; set; } = 5;

    /// <summary>Gets or sets the messages per database transaction.</summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>Gets or sets the share of defective messages (percent).</summary>
    public double DefectPercent { get; set; } = 10;

    /// <summary>Gets or sets the defect types in use: <c>all</c> or a comma-separated list of <see cref="DefectType"/> names.</summary>
    public string DefectTypes { get; set; } = "all";

    /// <summary>Gets or sets the share of late messages (percent).</summary>
    public double LatePercent { get; set; } = 5;

    /// <summary>Gets or sets the delay of late messages and corrections.</summary>
    public int LateDelayMinutes { get; set; } = 20;

    /// <summary>Gets or sets the share of defective messages later corrected by a resend (percent).</summary>
    public double CorrectionPercent { get; set; } = 30;

    /// <summary>Gets the event settings.</summary>
    public EventOptions Events { get; init; } = new();
}

/// <summary>Event and commissioning rates.</summary>
public sealed class EventOptions
{
    /// <summary>Gets or sets the expected events per meter per day.</summary>
    public double PerMeterPerDay { get; set; } = 0.02;

    /// <summary>Gets or sets the new meters commissioned per day.</summary>
    public int CommissionPerDay { get; set; } = 2;
}

/// <summary>Command executor settings.</summary>
public sealed class CommandOptions
{
    /// <summary>Gets or sets the polling interval.</summary>
    public int PollSeconds { get; set; } = 5;

    /// <summary>Gets or sets the share of commands that fail (percent).</summary>
    public double FailurePercent { get; set; } = 5;
}
