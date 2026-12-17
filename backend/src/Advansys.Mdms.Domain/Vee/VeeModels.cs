using System.Globalization;
using System.Text.Json;

namespace Advansys.Mdms.Domain.Vee;

/// <summary>Interval and register quality codes (stored in mdm.interval_value.quality).</summary>
public static class Quality
{
    /// <summary>Validated.</summary>
    public const string Valid = "V";

    /// <summary>Estimated.</summary>
    public const string Estimated = "E";

    /// <summary>Edited by a user.</summary>
    public const string Edited = "D";

    /// <summary>Rejected / invalid, not usable.</summary>
    public const string Rejected = "R";

    /// <summary>Pending: missing and not yet estimated (day held).</summary>
    public const string Pending = "P";
}

/// <summary>A rule of the active rule set, as configured in mdm.vee_rule.</summary>
public sealed record VeeRule(
    string Code,
    int Sequence,
    string ServiceType,
    string ChannelKind,
    string Severity,
    bool Enabled,
    bool StopsChain,
    IReadOnlyDictionary<string, decimal> Parameters,
    IReadOnlyDictionary<string, string>? TextParameters = null)
{
    /// <summary>Gets a numeric parameter, or the default when absent.</summary>
    public decimal Param(string name, decimal fallback) => this.Parameters.TryGetValue(name, out var v) ? v : fallback;

    /// <summary>Gets the first numeric parameter present among <paramref name="names"/> (current name first, legacy names after), or the default.</summary>
    public decimal ParamAny(decimal fallback, params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        foreach (var n in names)
        {
            if (this.Parameters.TryGetValue(n, out var v))
            {
                return v;
            }
        }

        return fallback;
    }

    /// <summary>Gets a text parameter (for example the estimation method), or the default when absent.</summary>
    public string Text(string name, string fallback) => this.TextParameters is not null && this.TextParameters.TryGetValue(name, out var v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;

    /// <summary>Gets a value indicating whether the severity is ERROR. An ERROR finding holds the data; a WARNING passes.</summary>
    public bool IsError => string.Equals(this.Severity, "ERROR", StringComparison.OrdinalIgnoreCase);

    /// <summary>Builds a rule from its stored JSON parameters (numbers and text).</summary>
    public static VeeRule FromJson(string code, int sequence, string serviceType, string channelKind, string severity, bool enabled, bool stopsChain, string? json)
        => new(code, sequence, serviceType, channelKind, severity, enabled, stopsChain, ParseParameters(json), ParseTextParameters(json));

    /// <summary>Parses the non-numeric string values of a rule's JSON parameter object.</summary>
    public static IReadOnlyDictionary<string, string> ParseTextParameters(string? json)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Rule parameters must be a JSON object.");
        }

        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (p.Value.ValueKind == JsonValueKind.String && !decimal.TryParse(p.Value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            {
                result[p.Name] = p.Value.GetString()!;
            }
        }

        return result;
    }

    /// <summary>Whether the rule applies to a channel of the given service type ('E'/'W') and kind ('I'/'S').</summary>
    public bool AppliesTo(string serviceType, string channelKind) =>
        this.Enabled
        && (this.ServiceType == "A" || this.ServiceType == serviceType)
        && (this.ChannelKind == "A" || this.ChannelKind == channelKind);

    /// <summary>Parses the JSON parameter object of a rule (numbers only; other values are ignored).</summary>
    public static IReadOnlyDictionary<string, decimal> ParseParameters(string? json)
    {
        var result = new Dictionary<string, decimal>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Rule parameters must be a JSON object.");
        }

        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (p.Value.ValueKind == JsonValueKind.Number)
            {
                result[p.Name] = p.Value.GetDecimal();
            }
            else if (p.Value.ValueKind == JsonValueKind.String && decimal.TryParse(p.Value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d))
            {
                result[p.Name] = d;
            }
        }

        return result;
    }
}

/// <summary>History used by statistical rules (computed from stored FINAL days).</summary>
/// <param name="AverageInterval">Average valid interval value over the history window, or null.</param>
/// <param name="AverageDailyTotal">Average daily total over the history window, or null.</param>
/// <param name="TypicalProfile">Average value per interval position (seq 1..N) for profile estimation, or null.</param>
public sealed record ChannelHistory(decimal? AverageInterval, decimal? AverageDailyTotal, IReadOnlyList<decimal>? TypicalProfile)
{
    /// <summary>No history.</summary>
    public static ChannelHistory None { get; } = new(null, null, null);
}

/// <summary>One received interval (seq from 1).</summary>
public sealed record ReceivedInterval(int Seq, decimal? Value);

/// <summary>Everything the engine needs to validate one interval channel-day.</summary>
public sealed record IntervalDayInput(
    string ServiceType,
    bool DeviceKnown,
    bool ChannelKnown,
    bool Installed,
    string ExpectedUom,
    string ReceivedUom,
    int ExpectedCount,
    IReadOnlyList<ReceivedInterval> Intervals,
    ChannelHistory History);

/// <summary>Everything the engine needs to validate one register channel-day.</summary>
public sealed record RegisterDayInput(
    string ServiceType,
    bool DeviceKnown,
    bool ChannelKnown,
    bool Installed,
    string ExpectedUom,
    string ReceivedUom,
    decimal? Value,
    decimal? PreviousValue,
    decimal? DialMax,
    decimal? LinkedIntervalSum);

/// <summary>A rule finding.</summary>
/// <param name="RuleCode">Rule code (DEV, CNT, ...).</param>
/// <param name="Severity">ERROR or WARNING.</param>
/// <param name="Blocking">True when the day must be held (PENDING) or rejected until resolved.</param>
/// <param name="Message">Short message for the exception list.</param>
/// <param name="Detail">Details (positions, values).</param>
public sealed record VeeFinding(string RuleCode, string Severity, bool Blocking, string Message, string? Detail);

/// <summary>Outcome of the engine for a channel-day.</summary>
public enum DayOutcome
{
    /// <summary>Stored as FINAL (possibly with warnings and estimates).</summary>
    Final,

    /// <summary>Stored but held (PENDING) until an exception is resolved.</summary>
    Pending,

    /// <summary>Not storable: device/channel unknown, not installed, wrong unit or wrong count. IMD FAILED/HELD.</summary>
    Rejected,
}

/// <summary>One step of the rule trace: what each rule of the set did for a channel-day.</summary>
/// <param name="RuleCode">Rule code.</param>
/// <param name="Outcome">One of the <see cref="TraceOutcome"/> values.</param>
public sealed record VeeTraceStep(string RuleCode, string Outcome);

/// <summary>Trace outcomes (same wording as the prototype's rule trace).</summary>
public static class TraceOutcome
{
    /// <summary>The rule ran and found nothing.</summary>
    public const string Passed = "passed";

    /// <summary>The rule raised a finding and the chain continued.</summary>
    public const string Flagged = "flagged";

    /// <summary>The rule failed and stopped the chain.</summary>
    public const string Stopped = "failed - stop";

    /// <summary>The rule is disabled in this rule set.</summary>
    public const string Disabled = "disabled";

    /// <summary>The rule does not apply to the service type.</summary>
    public const string NotForService = "n/a for service";

    /// <summary>The rule does not apply to the channel kind.</summary>
    public const string NotForChannel = "n/a for channel type";

    /// <summary>The rule runs at message level (register vs intervals), not on an interval channel.</summary>
    public const string MessageLevel = "message level";
}

/// <summary>A validated interval value.</summary>
public sealed record ValidatedInterval(int Seq, decimal? Value, string Quality, decimal? OriginalValue, string? Method);

/// <summary>Result of validating an interval channel-day.</summary>
public sealed record IntervalDayResult(
    DayOutcome Outcome,
    IReadOnlyList<ValidatedInterval> Intervals,
    IReadOnlyList<VeeFinding> Findings,
    string? EstimationMethod)
{
    /// <summary>Gets the per-rule trace, in execution order.</summary>
    public IReadOnlyList<VeeTraceStep> Trace { get; init; } = [];

    /// <summary>Gets the sum of usable values (V, E, D), or null when none.</summary>
    public decimal? Total => this.Intervals.Any(i => i.Value is not null && i.Quality != Vee.Quality.Rejected)
        ? this.Intervals.Where(i => i.Value is not null && i.Quality != Vee.Quality.Rejected).Sum(i => i.Value!.Value)
        : null;

    /// <summary>Gets the number of intervals without a usable value.</summary>
    public int MissingCount => this.Intervals.Count(i => i.Value is null || i.Quality is Vee.Quality.Pending or Vee.Quality.Rejected);

    /// <summary>Gets the number of estimated intervals.</summary>
    public int EstimatedCount => this.Intervals.Count(i => i.Quality == Vee.Quality.Estimated);

    /// <summary>Gets the number of rejected intervals.</summary>
    public int RejectedCount => this.Intervals.Count(i => i.Quality == Vee.Quality.Rejected);
}

/// <summary>Result of validating a register channel-day.</summary>
public sealed record RegisterDayResult(DayOutcome Outcome, decimal? Value, string Quality, bool IsRollover, decimal? Advance, IReadOnlyList<VeeFinding> Findings)
{
    /// <summary>Gets the per-rule trace, in execution order.</summary>
    public IReadOnlyList<VeeTraceStep> Trace { get; init; } = [];
}
