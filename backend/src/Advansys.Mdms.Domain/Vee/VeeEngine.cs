using System.Globalization;

namespace Advansys.Mdms.Domain.Vee;

/// <summary>
/// Runs a rule set on one channel-day. Pure: no I/O. Rules run in sequence order and every rule is traced.
/// Semantics follow the functional reference prototype (<c>/index.html</c>, <c>RF</c>/<c>runVEE</c>/<c>estimate</c>/<c>sumCheck</c>);
/// thresholds are PROPOSED (Q-07) and configurable per rule set.
/// <list type="bullet">
/// <item>DEV, INST, UOM, CNT are gate rules: a failure makes the day not storable (Rejected) and stops the chain.
/// DEV and INST apply to every service and channel kind.</item>
/// <item>NEG and SPK invalidate single intervals (quality R). SPK compares each interval with
/// <c>factor × max(reference[i], average × 0.5, floor)</c>, where reference[i] is the typical value for that interval
/// position over recent FINAL days (falls back to the average interval).</item>
/// <item>MISS: when the number of missing plus invalid intervals is at most <c>maxEst</c>, all of them are estimated
/// (<c>method</c> INTERP/HIST/PROFILE, interpolation only across gaps of at most <c>maxInterp</c>); a finding is raised only
/// when <c>warnOnEst</c> is 1. Above the limit the day gets a MISS finding; missing intervals become P.</item>
/// <item>ZERO and HILO (<c>hi</c>, <c>lo</c> × recent average daily total) raise findings.</item>
/// <item>REG: a register below the previous one is a finding unless it is a dial rollover
/// (previous ≥ max × rollPct/100 and current &lt; max × (1 − rollPct/100)).</item>
/// <item>SUM (message level, on the register): |advance − interval sum| / interval sum × 100 &gt; <c>tol</c> %.</item>
/// <item>For non-gate rules, a finding of an ERROR rule holds the day (Pending); a WARNING passes.</item>
/// </list>
/// Legacy parameter names from rule sets seeded before 2026-12-16 are still read
/// (maxEstimateGap, highFactor, lowFactor, rolloverMargin, tolerancePct, toleranceAbs, minAverage).
/// </summary>
public static class VeeEngine
{
    /// <summary>Default interval count limit for estimation (prototype <c>maxEst</c>).</summary>
    public const int DefaultMaxEstimate = 8;

    /// <summary>Validates an interval channel-day.</summary>
    public static IntervalDayResult ValidateInterval(IReadOnlyList<VeeRule> rules, IntervalDayInput input)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(input);
        var findings = new List<VeeFinding>();
        var trace = new List<VeeTraceStep>();
        var n = input.ExpectedCount;
        var raw = new decimal?[Math.Max(n, 0)];
        var quality = new string[raw.Length];
        Array.Fill(quality, Quality.Valid);
        var received = input.Intervals;
        foreach (var iv in received)
        {
            if (iv.Seq >= 1 && iv.Seq <= raw.Length)
            {
                raw[iv.Seq - 1] = iv.Value;
            }
        }

        string? method = null;
        decimal?[]? original = null;
        var outcome = DayOutcome.Final;
        foreach (var rule in rules.OrderBy(r => r.Sequence))
        {
            if (Skip(rule, input.ServiceType, "I", trace))
            {
                continue;
            }

            if (rule.Code == "SUM")
            {
                trace.Add(new(rule.Code, TraceOutcome.MessageLevel));
                continue;
            }

            var before = findings.Count;
            switch (rule.Code)
            {
                case "DEV":
                    if (!input.DeviceKnown || !input.ChannelKnown)
                    {
                        findings.Add(Gate(rule, input.DeviceKnown ? "Channel not configured for the meter" : "Unknown meter", null));
                    }

                    break;
                case "INST":
                    if (!input.Installed)
                    {
                        findings.Add(Gate(rule, "Meter not installed on the day", null));
                    }

                    break;
                case "UOM":
                    if (!string.Equals(input.ExpectedUom, input.ReceivedUom, StringComparison.Ordinal))
                    {
                        findings.Add(Gate(rule, "Unit does not match the channel", $"expected {input.ExpectedUom}, received {input.ReceivedUom}"));
                    }

                    break;
                case "CNT":
                    var seqs = received.Select(r => r.Seq).ToList();
                    var distinct = seqs.Distinct().Count();
                    if (seqs.Count != n || distinct != seqs.Count || seqs.Any(s => s < 1 || s > n))
                    {
                        findings.Add(Gate(rule, "Wrong number of intervals for the day", $"expected {n}, received {seqs.Count} (distinct {distinct})"));
                    }

                    break;
                case "NEG":
                    var neg = Positions(raw, (v, _) => v < 0);
                    foreach (var p in neg)
                    {
                        quality[p] = Quality.Rejected;
                    }

                    if (neg.Count > 0)
                    {
                        findings.Add(Finding(rule, "Negative interval values", $"{neg.Count} interval(s): {Seqs(neg)}"));
                    }

                    break;
                case "SPK":
                    if (input.History.AverageInterval is { } avg)
                    {
                        var factor = rule.Param("factor", 8m);
                        var floor = rule.Param("minAverage", 0.001m);
                        var profile = input.History.TypicalProfile;
                        var spikes = Positions(raw, (v, i) =>
                        {
                            var reference = profile is not null && i < profile.Count ? profile[i] : avg;
                            return quality[i] == Quality.Valid && v > factor * Math.Max(Math.Max(reference, avg * 0.5m), floor);
                        });
                        foreach (var p in spikes)
                        {
                            quality[p] = Quality.Rejected;
                        }

                        if (spikes.Count > 0)
                        {
                            findings.Add(Finding(rule, "Spike above the recent reference", $"{spikes.Count} interval(s) above {factor.ToString(CultureInfo.InvariantCulture)}x the reference: {Seqs(spikes)}"));
                        }
                    }

                    break;
                case "MISS":
                    var usable = Enumerable.Range(0, raw.Length).Select(i => raw[i] is not null && quality[i] == Quality.Valid).ToArray();
                    var bad = usable.Count(u => !u);
                    if (bad == 0)
                    {
                        break;
                    }

                    var missing = raw.Count(v => v is null);
                    var maxEst = (int)rule.Param("maxEst", DefaultMaxEstimate);
                    var maxInterp = (int)rule.ParamAny(4m, "maxInterp", "maxEstimateGap");
                    var requested = Estimator.Normalize(rule.Text("method", Estimator.Interpolation)) ?? Estimator.Interpolation;
                    var filled = bad <= maxEst ? Estimator.Fill(raw, usable, input.History, requested, maxInterp) : null;
                    if (filled is not null && Enumerable.Range(0, raw.Length).All(i => usable[i] || filled[i] is not null))
                    {
                        method = requested;
                        original = (decimal?[])raw.Clone();
                        for (var i = 0; i < raw.Length; i++)
                        {
                            if (!usable[i])
                            {
                                quality[i] = Quality.Estimated;
                                raw[i] = filled[i];
                            }
                        }

                        if (rule.Param("warnOnEst", 0m) >= 1m)
                        {
                            findings.Add(new(rule.Code, "WARNING", false, $"{bad} interval(s) estimated", $"{missing} missing, {bad - missing} invalidated, method {requested}"));
                        }
                    }
                    else
                    {
                        for (var i = 0; i < raw.Length; i++)
                        {
                            if (!usable[i] && quality[i] == Quality.Valid)
                            {
                                quality[i] = Quality.Pending;
                            }
                        }

                        findings.Add(Finding(rule, $"{bad} missing or invalid intervals exceed the estimation limit of {maxEst}", $"{missing} missing, {bad - missing} invalidated. Day held for review."));
                    }

                    break;
                case "ZERO":
                    if (raw.Length > 0 && raw.All(v => v == 0m))
                    {
                        findings.Add(Finding(rule, "Zero consumption all day", "Check supply status, vacancy or a stopped register."));
                    }

                    break;
                case "HILO":
                    var daily = input.History.AverageDailyTotal;
                    var total = Sum(raw, quality);
                    if (daily is { } d && d > 0 && total is { } t && t != 0)
                    {
                        if (t > d * rule.ParamAny(4m, "hi", "highFactor"))
                        {
                            findings.Add(Finding(rule, "High daily consumption vs the recent average", Fmt(t, d)));
                        }
                        else if (t < d * rule.ParamAny(0.15m, "lo", "lowFactor"))
                        {
                            findings.Add(Finding(rule, "Low daily consumption vs the recent average", Fmt(t, d)));
                        }
                    }

                    break;
            }

            var raised = findings.Count > before;
            var stop = raised && ((findings[^1].Blocking && IsGate(rule.Code)) || (rule.StopsChain && findings[^1].Severity == "ERROR"));
            trace.Add(new(rule.Code, !raised ? TraceOutcome.Passed : stop ? TraceOutcome.Stopped : TraceOutcome.Flagged));
            if (stop)
            {
                if (IsGate(rule.Code))
                {
                    outcome = DayOutcome.Rejected;
                }

                break;
            }
        }

        if (outcome != DayOutcome.Rejected && findings.Any(f => f.Blocking))
        {
            outcome = DayOutcome.Pending;
        }

        var intervals = Enumerable.Range(0, raw.Length)
            .Select(i => new ValidatedInterval(i + 1, raw[i], quality[i], quality[i] == Quality.Estimated ? original?[i] : raw[i], quality[i] == Quality.Estimated ? method : null))
            .ToList();
        return new IntervalDayResult(outcome, intervals, findings, method) { Trace = trace };
    }

    /// <summary>Validates a register channel-day.</summary>
    public static RegisterDayResult ValidateRegister(IReadOnlyList<VeeRule> rules, RegisterDayInput input)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(input);
        var findings = new List<VeeFinding>();
        var trace = new List<VeeTraceStep>();
        var quality = input.Value is null ? Quality.Pending : Quality.Valid;
        var rollover = false;
        decimal? advance = null;
        var outcome = DayOutcome.Final;
        if (input.Value is { } cur && input.PreviousValue is { } prev)
        {
            advance = cur - prev;
        }

        foreach (var rule in rules.OrderBy(r => r.Sequence))
        {
            if (Skip(rule, input.ServiceType, "S", trace))
            {
                continue;
            }

            var before = findings.Count;
            switch (rule.Code)
            {
                case "DEV":
                    if (!input.DeviceKnown || !input.ChannelKnown)
                    {
                        findings.Add(Gate(rule, input.DeviceKnown ? "Channel not configured for the meter" : "Unknown meter", null));
                    }

                    break;
                case "INST":
                    if (!input.Installed)
                    {
                        findings.Add(Gate(rule, "Meter not installed on the day", null));
                    }

                    break;
                case "UOM":
                    if (!string.Equals(input.ExpectedUom, input.ReceivedUom, StringComparison.Ordinal))
                    {
                        findings.Add(Gate(rule, "Unit does not match the channel", $"expected {input.ExpectedUom}, received {input.ReceivedUom}"));
                    }

                    break;
                case "REG":
                    if (input.Value is { } c && input.PreviousValue is { } p && c < p)
                    {
                        var rollPct = rule.Parameters.ContainsKey("rollPct") || !rule.Parameters.ContainsKey("rolloverMargin")
                            ? rule.Param("rollPct", 90m)
                            : (1m - rule.Param("rolloverMargin", 0.1m)) * 100m;
                        if (input.DialMax is { } max && p >= max * rollPct / 100m && c < max * (1m - (rollPct / 100m)))
                        {
                            rollover = true;
                            advance = (max - p) + c + Step(max);
                        }
                        else
                        {
                            quality = Quality.Rejected;
                            advance = null;
                            findings.Add(Finding(rule, "Register decreased", $"previous {p.ToString(CultureInfo.InvariantCulture)}, current {c.ToString(CultureInfo.InvariantCulture)}; not a rollover"));
                        }
                    }

                    break;
                case "SUM":
                    if (advance is { } adv && input.LinkedIntervalSum is { } sum && !(sum <= 0 && adv <= 0))
                    {
                        var diff = Math.Abs(adv - sum);
                        var withinAbs = rule.Parameters.TryGetValue("toleranceAbs", out var abs) && diff <= abs;
                        var pct = sum > 0 ? diff / sum * 100m : 100m;
                        if (!withinAbs && pct > rule.ParamAny(10m, "tol", "tolerancePct"))
                        {
                            findings.Add(Finding(rule, "Register advance does not match the interval sum", $"advance {adv.ToString("0.######", CultureInfo.InvariantCulture)}, interval sum {sum.ToString("0.####", CultureInfo.InvariantCulture)} ({pct.ToString("0.#", CultureInfo.InvariantCulture)}% difference)"));
                        }
                    }

                    break;
            }

            var raised = findings.Count > before;
            var stop = raised && ((findings[^1].Blocking && IsGate(rule.Code)) || (rule.StopsChain && findings[^1].Severity == "ERROR"));
            trace.Add(new(rule.Code, !raised ? TraceOutcome.Passed : stop ? TraceOutcome.Stopped : TraceOutcome.Flagged));
            if (stop)
            {
                if (IsGate(rule.Code))
                {
                    outcome = DayOutcome.Rejected;
                }

                break;
            }
        }

        if (outcome != DayOutcome.Rejected && findings.Any(f => f.Blocking))
        {
            outcome = DayOutcome.Pending;
        }

        return new RegisterDayResult(outcome, input.Value, quality, rollover, advance, findings) { Trace = trace };
    }

    private static bool Skip(VeeRule rule, string serviceType, string channelKind, List<VeeTraceStep> trace)
    {
        if (!rule.Enabled)
        {
            trace.Add(new(rule.Code, TraceOutcome.Disabled));
            return true;
        }

        if (rule.Code is "DEV" or "INST")
        {
            return false;
        }

        if (rule.ServiceType != "A" && rule.ServiceType != serviceType)
        {
            trace.Add(new(rule.Code, TraceOutcome.NotForService));
            return true;
        }

        if (rule.ChannelKind != "A" && rule.ChannelKind != channelKind)
        {
            trace.Add(new(rule.Code, TraceOutcome.NotForChannel));
            return true;
        }

        return false;
    }

    private static bool IsGate(string code) => code is "DEV" or "INST" or "UOM" or "CNT";

    private static VeeFinding Gate(VeeRule rule, string message, string? detail) => new(rule.Code, "ERROR", true, message, detail);

    private static VeeFinding Finding(VeeRule rule, string message, string? detail) => new(rule.Code, rule.IsError ? "ERROR" : "WARNING", rule.IsError, message, detail);

    private static decimal Step(decimal dialMax)
    {
        // Smallest register step implied by the dial maximum (999999.999 -> 0.001).
        var scale = (decimal.GetBits(dialMax)[3] >> 16) & 0xFF;
        return scale == 0 ? 1m : 1m / (decimal)Math.Pow(10, scale);
    }

    private static List<int> Positions(decimal?[] values, Func<decimal, int, bool> predicate)
    {
        var list = new List<int>();
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] is { } v && predicate(v, i))
            {
                list.Add(i);
            }
        }

        return list;
    }

    private static decimal? Sum(decimal?[] values, string[] quality)
    {
        decimal total = 0;
        var any = false;
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] is { } v && quality[i] != Quality.Rejected)
            {
                total += v;
                any = true;
            }
        }

        return any ? total : null;
    }

    private static string Seqs(List<int> positions) => string.Join(",", positions.Take(20).Select(p => (p + 1).ToString(CultureInfo.InvariantCulture))) + (positions.Count > 20 ? ",..." : string.Empty);

    private static string Fmt(decimal total, decimal avg) => $"total {total.ToString("0.###", CultureInfo.InvariantCulture)}, 7-day average {avg.ToString("0.###", CultureInfo.InvariantCulture)}";
}
