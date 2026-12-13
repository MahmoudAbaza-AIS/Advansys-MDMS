using System.Globalization;

namespace Advansys.Mdms.Domain.Vee;

/// <summary>
/// Runs a rule set on one channel-day. Pure: no I/O. The order of execution is the rules' sequence numbers.
/// Rule semantics (PROPOSED, Q-07):
/// DEV, INST, UOM, CNT are gate rules — when they fail the day is not storable (Rejected) and the chain stops.
/// NEG and SPK mark single intervals invalid (R). MISS then estimates every unusable interval when the longest gap
/// is at most <c>maxEstimateGap</c>; otherwise the day is held (Pending) with a blocking ERROR.
/// ZERO and HILO raise warnings. REG checks the register against the previous day (dial rollover recognised);
/// SUM compares the register advance with the linked interval sum.
/// </summary>
public static class VeeEngine
{
    /// <summary>Validates an interval channel-day.</summary>
    public static IntervalDayResult ValidateInterval(IReadOnlyList<VeeRule> rules, IntervalDayInput input)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(input);
        var findings = new List<VeeFinding>();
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
        foreach (var rule in rules.Where(r => r.AppliesTo(input.ServiceType, "I")).OrderBy(r => r.Sequence))
        {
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
                        findings.Add(new(rule.Code, rule.Severity, false, "Negative interval values", $"intervals {Seqs(neg)}"));
                    }

                    break;
                case "SPK":
                    var avg = input.History.AverageInterval;
                    if (avg is { } a && a >= rule.Param("minAverage", 0.01m))
                    {
                        var limit = a * rule.Param("factor", 10m);
                        var spikes = Positions(raw, (v, i) => quality[i] == Quality.Valid && v > limit);
                        foreach (var p in spikes)
                        {
                            quality[p] = Quality.Rejected;
                        }

                        if (spikes.Count > 0)
                        {
                            findings.Add(new(rule.Code, rule.Severity, false, "Spike above the recent average", $"intervals {Seqs(spikes)} above {limit.ToString("0.####", CultureInfo.InvariantCulture)}"));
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

                    var gap = Estimator.LongestGap(usable);
                    var maxGap = (int)rule.Param("maxEstimateGap", 4m);
                    if (gap <= maxGap && (usable.Any(u => u) || input.History.AverageInterval is not null))
                    {
                        var (filled, m) = Estimator.Fill(raw, usable, input.History);
                        method = m;
                        for (var i = 0; i < raw.Length; i++)
                        {
                            if (!usable[i] && filled[i] is not null)
                            {
                                quality[i] = Quality.Estimated;
                                original ??= (decimal?[])raw.Clone();
                                raw[i] = filled[i];
                            }
                        }

                        findings.Add(new(rule.Code, "WARNING", false, "Missing or invalid intervals estimated", $"{bad} interval(s), longest gap {gap}, method {m}"));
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

                        findings.Add(new(rule.Code, rule.Severity, true, "Missing intervals beyond the estimation limit", $"{bad} interval(s), longest gap {gap} > {maxGap}"));
                    }

                    break;
                case "ZERO":
                    if (raw.Length > 0 && raw.All(v => v == 0m))
                    {
                        findings.Add(new(rule.Code, rule.Severity, false, "Zero consumption all day", null));
                    }

                    break;
                case "HILO":
                    var daily = input.History.AverageDailyTotal;
                    var total = Sum(raw, quality);
                    if (daily is { } d && d > 0 && total is { } t)
                    {
                        if (t > d * rule.Param("highFactor", 5m))
                        {
                            findings.Add(new(rule.Code, rule.Severity, false, "Daily total far above the recent average", Fmt(t, d)));
                        }
                        else if (t < d * rule.Param("lowFactor", 0.1m))
                        {
                            findings.Add(new(rule.Code, rule.Severity, false, "Daily total far below the recent average", Fmt(t, d)));
                        }
                    }

                    break;
            }

            if (findings.Count > before && findings[^1].Blocking && IsGate(rule.Code))
            {
                outcome = DayOutcome.Rejected;
                break;
            }

            if (findings.Count > before && rule.StopsChain && findings[^1].Severity == "ERROR")
            {
                break;
            }
        }

        if (outcome != DayOutcome.Rejected && findings.Any(f => f.Blocking))
        {
            outcome = DayOutcome.Pending;
        }

        var intervals = Enumerable.Range(0, raw.Length)
            .Select(i => new ValidatedInterval(i + 1, raw[i], quality[i], original?[i] ?? (quality[i] == Quality.Estimated ? null : raw[i]), quality[i] == Quality.Estimated ? method : null))
            .ToList();
        return new IntervalDayResult(outcome, intervals, findings, method);
    }

    /// <summary>Validates a register channel-day.</summary>
    public static RegisterDayResult ValidateRegister(IReadOnlyList<VeeRule> rules, RegisterDayInput input)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(input);
        var findings = new List<VeeFinding>();
        var quality = input.Value is null ? Quality.Pending : Quality.Valid;
        var rollover = false;
        decimal? advance = null;
        var outcome = DayOutcome.Final;
        if (input.Value is { } cur && input.PreviousValue is { } prev)
        {
            advance = cur - prev;
        }

        foreach (var rule in rules.Where(r => r.AppliesTo(input.ServiceType, "S")).OrderBy(r => r.Sequence))
        {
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
                        var margin = rule.Param("rolloverMargin", 0.1m);
                        if (input.DialMax is { } max && p >= max * (1 - margin) && c <= max * margin)
                        {
                            rollover = true;
                            advance = (max - p) + c + Step(max);
                        }
                        else
                        {
                            quality = Quality.Rejected;
                            advance = null;
                            findings.Add(new(rule.Code, rule.Severity, true, "Register decreased", $"previous {p.ToString(CultureInfo.InvariantCulture)}, current {c.ToString(CultureInfo.InvariantCulture)}"));
                        }
                    }

                    break;
                case "SUM":
                    if (advance is { } adv && input.LinkedIntervalSum is { } sum)
                    {
                        var tol = Math.Max(Math.Abs(sum) * rule.Param("tolerancePct", 2m) / 100m, rule.Param("toleranceAbs", 0.01m));
                        if (Math.Abs(adv - sum) > tol)
                        {
                            findings.Add(new(rule.Code, rule.Severity, false, "Register advance does not match the interval sum", $"advance {adv.ToString("0.######", CultureInfo.InvariantCulture)}, interval sum {sum.ToString("0.####", CultureInfo.InvariantCulture)}"));
                        }
                    }

                    break;
            }

            if (findings.Count > before && findings[^1].Blocking && IsGate(rule.Code))
            {
                outcome = DayOutcome.Rejected;
                break;
            }
        }

        if (outcome != DayOutcome.Rejected && findings.Any(f => f.Blocking))
        {
            outcome = DayOutcome.Pending;
        }

        return new RegisterDayResult(outcome, input.Value, quality, rollover, advance, findings);
    }

    private static bool IsGate(string code) => code is "DEV" or "INST" or "UOM" or "CNT";

    private static VeeFinding Gate(VeeRule rule, string message, string? detail) => new(rule.Code, "ERROR", true, message, detail);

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

    private static string Fmt(decimal total, decimal avg) => $"total {total.ToString("0.###", CultureInfo.InvariantCulture)}, average {avg.ToString("0.###", CultureInfo.InvariantCulture)}";
}
