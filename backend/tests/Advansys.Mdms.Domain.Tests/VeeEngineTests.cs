using Advansys.Mdms.Domain.Vee;

namespace Advansys.Mdms.Domain.Tests;

/// <summary>
/// VEE engine against the functional reference prototype (/index.html RULES0, RF, runVEE, estimate, sumCheck).
/// Rule order DEV, INST, UOM, CNT, NEG, SPK, MISS, ZERO, HILO, REG, SUM; PROPOSED thresholds (Q-07):
/// spike factor 8, max estimate 8, interpolation gap 4, high 4x, low 0.15x, rollover 90 %, SUM tolerance 10 %.
/// </summary>
public sealed class VeeEngineTests
{
    private const int N = 96;

    private static readonly ChannelHistory Flat = new(0.25m, 24m, Enumerable.Repeat(0.25m, N).ToList());

    /// <summary>The prototype's default rule set (same as the generated seed).</summary>
    private static List<VeeRule> Rules(Action<Dictionary<string, VeeRule>>? change = null)
    {
        var list = new[]
        {
            VeeRule.FromJson("DEV", 10, "A", "A", "ERROR", true, true, "{}"),
            VeeRule.FromJson("INST", 20, "A", "A", "ERROR", true, true, "{}"),
            VeeRule.FromJson("UOM", 30, "A", "A", "ERROR", true, true, "{}"),
            VeeRule.FromJson("CNT", 40, "A", "I", "ERROR", true, true, "{}"),
            VeeRule.FromJson("NEG", 50, "A", "I", "WARNING", true, false, "{}"),
            VeeRule.FromJson("SPK", 60, "A", "I", "WARNING", true, false, "{\"factor\": 8, \"historyDays\": 7}"),
            VeeRule.FromJson("MISS", 70, "A", "I", "ERROR", true, false, "{\"maxEst\": 8, \"method\": \"INTERP\", \"maxInterp\": 4, \"warnOnEst\": 0}"),
            VeeRule.FromJson("ZERO", 80, "A", "I", "WARNING", true, false, "{}"),
            VeeRule.FromJson("HILO", 90, "A", "I", "WARNING", true, false, "{\"hi\": 4, \"lo\": 0.15, \"historyDays\": 7}"),
            VeeRule.FromJson("REG", 100, "A", "S", "ERROR", true, false, "{\"rollPct\": 90}"),
            VeeRule.FromJson("SUM", 110, "A", "S", "WARNING", true, false, "{\"tol\": 10}"),
        }.ToDictionary(r => r.Code, StringComparer.Ordinal);
        change?.Invoke(list);
        return [.. list.Values];
    }

    private static IntervalDayInput Day(Func<int, decimal?> value, ChannelHistory? history = null, int expected = N, int? received = null, string uom = "kWh", bool known = true, bool channel = true, bool installed = true, string service = "E")
        => new(service, known, channel, installed, "kWh", uom, expected, Enumerable.Range(1, received ?? expected).Select(s => new ReceivedInterval(s, value(s - 1))).ToList(), history ?? Flat);

    private static RegisterDayInput Reg(decimal? value, decimal? previous, decimal? linkedSum = null, decimal? dialMax = 99999.999m)
        => new("E", true, true, true, "kWh", "kWh", value, previous, dialMax, linkedSum);

    private static string Outcome(IntervalDayResult r, string code) => r.Trace.Single(t => t.RuleCode == code).Outcome;

    [Fact]
    public void Clean_day_is_final_and_every_rule_is_traced_in_order()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => 0.25m));
        Assert.Equal(DayOutcome.Final, r.Outcome);
        Assert.Empty(r.Findings);
        Assert.All(r.Intervals, i => Assert.Equal(Quality.Valid, i.Quality));
        Assert.Equal(["DEV", "INST", "UOM", "CNT", "NEG", "SPK", "MISS", "ZERO", "HILO", "REG", "SUM"], r.Trace.Select(t => t.RuleCode));
        Assert.Equal(TraceOutcome.NotForChannel, Outcome(r, "REG"));
        Assert.Equal(TraceOutcome.Passed, Outcome(r, "HILO"));
    }

    [Fact]
    public void DEV_unknown_meter_rejects_and_stops_the_chain()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => 0.25m, known: false));
        Assert.Equal(DayOutcome.Rejected, r.Outcome);
        Assert.Equal("Unknown meter", Assert.Single(r.Findings).Message);
        Assert.Equal([new VeeTraceStep("DEV", TraceOutcome.Stopped)], r.Trace);
    }

    [Fact]
    public void DEV_channel_not_in_configuration_rejects()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => 0.25m, channel: false));
        Assert.Equal(DayOutcome.Rejected, r.Outcome);
        Assert.Equal("Channel not configured for the meter", Assert.Single(r.Findings).Message);
    }

    [Fact]
    public void INST_not_installed_rejects_after_DEV_passes()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => 0.25m, installed: false));
        Assert.Equal(DayOutcome.Rejected, r.Outcome);
        Assert.Equal("INST", Assert.Single(r.Findings).RuleCode);
        Assert.Equal(2, r.Trace.Count);
    }

    [Fact]
    public void UOM_mismatch_rejects_and_later_rules_do_not_run()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => 250m, uom: "Wh"));
        Assert.Equal(DayOutcome.Rejected, r.Outcome);
        Assert.Equal("UOM", Assert.Single(r.Findings).RuleCode);
        Assert.Equal(TraceOutcome.Stopped, r.Trace[^1].Outcome);
        Assert.DoesNotContain(r.Trace, t => t.RuleCode == "SPK");
    }

    [Theory]
    [InlineData(96, 95)]
    [InlineData(96, 97)]
    [InlineData(92, 96)]
    [InlineData(100, 96)]
    public void CNT_wrong_interval_count_rejects(int expected, int received)
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => 0.25m, history: ChannelHistory.None, expected: expected, received: received));
        Assert.Equal(DayOutcome.Rejected, r.Outcome);
        Assert.Equal("CNT", Assert.Single(r.Findings).RuleCode);
    }

    [Theory]
    [InlineData(92)] // Cairo DST start day (23 h)
    [InlineData(100)] // Cairo DST end day (25 h)
    public void CNT_accepts_DST_days_with_their_own_interval_count(int expected)
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => 0.25m, history: ChannelHistory.None, expected: expected));
        Assert.Equal(DayOutcome.Final, r.Outcome);
        Assert.Equal(expected, r.Intervals.Count);
    }

    [Fact]
    public void CNT_rejects_duplicated_sequence_numbers()
    {
        var intervals = Enumerable.Range(1, N).Select(s => new ReceivedInterval(s == 5 ? 4 : s, 0.25m)).ToList();
        var r = VeeEngine.ValidateInterval(Rules(), new IntervalDayInput("E", true, true, true, "kWh", "kWh", N, intervals, Flat));
        Assert.Equal(DayOutcome.Rejected, r.Outcome);
    }

    [Fact]
    public void NEG_invalidates_the_interval_which_MISS_then_estimates()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(i => i == 20 ? -0.4m : 0.25m));
        Assert.Equal(DayOutcome.Final, r.Outcome);
        Assert.Equal("WARNING", Assert.Single(r.Findings, f => f.RuleCode == "NEG").Severity);
        Assert.Equal(Quality.Estimated, r.Intervals[20].Quality);
        Assert.Equal(0.25m, r.Intervals[20].Value);
        Assert.Equal(-0.4m, r.Intervals[20].OriginalValue);
    }

    [Fact]
    public void A_warning_passes_but_the_same_rule_as_ERROR_holds_the_day()
    {
        var input = Day(i => i == 20 ? -0.4m : 0.25m);
        var asError = Rules(d => d["NEG"] = d["NEG"] with { Severity = "ERROR" });
        var r = VeeEngine.ValidateInterval(asError, input);
        Assert.Equal(DayOutcome.Pending, r.Outcome);
        Assert.True(Assert.Single(r.Findings, f => f.RuleCode == "NEG").Blocking);
    }

    [Fact]
    public void SPK_flags_an_interval_above_8x_the_reference_and_it_is_estimated()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(i => i == 9 ? 2.1m : i == 10 ? 1.9m : 0.25m));
        var spk = Assert.Single(r.Findings, f => f.RuleCode == "SPK");
        Assert.Contains("1 interval(s)", spk.Detail, StringComparison.Ordinal);
        Assert.Equal(Quality.Estimated, r.Intervals[9].Quality);
        Assert.Equal(Quality.Valid, r.Intervals[10].Quality);
        Assert.Equal(DayOutcome.Final, r.Outcome);
    }

    [Fact]
    public void SPK_reference_is_per_interval_position_with_half_average_floor()
    {
        var profile = Enumerable.Repeat(0.25m, N).ToList();
        profile[10] = 1.0m; // busy interval: limit 8.0
        profile[30] = 0.01m; // quiet interval: limit 8 x max(0.01, 0.125) = 1.0
        var history = new ChannelHistory(0.25m, 24m, profile);
        var r = VeeEngine.ValidateInterval(Rules(), Day(i => i == 10 ? 3m : i == 30 ? 1.5m : 0.25m, history));
        Assert.Equal(Quality.Valid, r.Intervals[10].Quality);
        Assert.Equal(Quality.Estimated, r.Intervals[30].Quality);
    }

    [Fact]
    public void SPK_without_history_does_not_flag()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(i => i == 9 ? 50m : 0.25m, ChannelHistory.None));
        Assert.DoesNotContain(r.Findings, f => f.RuleCode == "SPK");
    }

    [Fact]
    public void MISS_short_gap_is_interpolated_without_an_exception_by_default()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(i => i is >= 40 and <= 42 ? null : i * 0.01m));
        Assert.Equal(DayOutcome.Final, r.Outcome);
        Assert.Empty(r.Findings);
        Assert.Equal(Estimator.Interpolation, r.EstimationMethod);
        Assert.Equal([0.40m, 0.41m, 0.42m], r.Intervals.Skip(40).Take(3).Select(i => i.Value!.Value));
        Assert.All(r.Intervals.Skip(40).Take(3), i => Assert.Equal(Quality.Estimated, i.Quality));
        Assert.All(r.Intervals.Skip(40).Take(3), i => Assert.Null(i.OriginalValue));
    }

    [Fact]
    public void MISS_warnOnEst_raises_a_warning_but_the_day_stays_final()
    {
        var rules = Rules(d => d["MISS"] = VeeRule.FromJson("MISS", 70, "A", "I", "ERROR", true, false, "{\"maxEst\": 8, \"method\": \"INTERP\", \"maxInterp\": 4, \"warnOnEst\": 1}"));
        var r = VeeEngine.ValidateInterval(rules, Day(i => i == 40 ? null : 0.25m));
        var f = Assert.Single(r.Findings);
        Assert.Equal(("MISS", "WARNING", false), (f.RuleCode, f.Severity, f.Blocking));
        Assert.Equal(DayOutcome.Final, r.Outcome);
    }

    [Fact]
    public void MISS_gap_longer_than_maxInterp_falls_back_to_historical()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(i => i is >= 40 and <= 45 ? null : i * 0.01m));
        Assert.Equal(DayOutcome.Final, r.Outcome);
        Assert.All(r.Intervals.Skip(40).Take(6), i => Assert.Equal(0.25m, i.Value));
    }

    [Fact]
    public void MISS_more_than_8_bad_intervals_holds_the_day_and_missing_values_stay_null_and_pending()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(i => i is >= 10 and <= 18 ? null : 0.25m));
        Assert.Equal(DayOutcome.Pending, r.Outcome);
        var f = Assert.Single(r.Findings);
        Assert.Equal(("MISS", "ERROR", true), (f.RuleCode, f.Severity, f.Blocking));
        Assert.Contains("limit of 8", f.Message, StringComparison.Ordinal);
        Assert.Null(r.Intervals[10].Value);
        Assert.Equal(Quality.Pending, r.Intervals[10].Quality);
        Assert.Null(r.EstimationMethod);
    }

    [Fact]
    public void MISS_counts_invalidated_and_missing_together_against_the_limit()
    {
        // 6 missing + 3 negatives = 9 > 8: held; negatives stay R.
        var r = VeeEngine.ValidateInterval(Rules(), Day(i => i is >= 10 and <= 15 ? null : i is 50 or 51 or 52 ? -1m : 0.25m));
        Assert.Equal(DayOutcome.Pending, r.Outcome);
        Assert.Equal(Quality.Rejected, r.Intervals[50].Quality);
        Assert.Equal(Quality.Pending, r.Intervals[12].Quality);
    }

    [Theory]
    [InlineData("HIST", 0.25)]
    [InlineData("hist", 0.25)]
    [InlineData("PROFILE", 0.5)]
    public void MISS_estimation_method_is_configurable(string method, double expected)
    {
        var history = new ChannelHistory(0.25m, 48m, Enumerable.Repeat(0.25m, N).ToList()); // shape sums to 24; PROFILE scales to 48
        var rules = Rules(d => d["MISS"] = VeeRule.FromJson("MISS", 70, "A", "I", "ERROR", true, false, $"{{\"maxEst\": 8, \"method\": \"{method}\", \"maxInterp\": 4}}"));
        var r = VeeEngine.ValidateInterval(rules, Day(i => i == 40 ? null : i * 0.01m, history));
        Assert.Equal((decimal)expected, r.Intervals[40].Value);
        Assert.Equal(Estimator.Normalize(method), r.EstimationMethod);
    }

    [Fact]
    public void ZERO_day_is_a_warning_and_HILO_does_not_also_fire()
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => 0m));
        Assert.Equal(DayOutcome.Final, r.Outcome);
        Assert.Equal("ZERO", Assert.Single(r.Findings).RuleCode);
        Assert.Equal(TraceOutcome.Passed, Outcome(r, "HILO"));
    }

    [Theory]
    [InlineData(1.25, "High")] // 120 > 4 x 24
    [InlineData(0.03, "Low")] // 2.88 < 0.15 x 24
    public void HILO_compares_the_daily_total_with_the_7_day_average(double value, string word)
    {
        var r = VeeEngine.ValidateInterval(Rules(), Day(_ => (decimal)value));
        var f = Assert.Single(r.Findings, x => x.RuleCode == "HILO");
        Assert.StartsWith(word, f.Message, StringComparison.Ordinal);
        Assert.Equal(DayOutcome.Final, r.Outcome);
    }

    [Fact]
    public void Disabled_rule_is_traced_and_skipped()
    {
        var rules = Rules(d => d["NEG"] = d["NEG"] with { Enabled = false });
        var r = VeeEngine.ValidateInterval(rules, Day(i => i == 20 ? -0.4m : 0.25m));
        Assert.Equal(TraceOutcome.Disabled, Outcome(r, "NEG"));
        Assert.Equal(Quality.Valid, r.Intervals[20].Quality);
    }

    [Fact]
    public void Service_specific_rule_is_not_applied_to_another_service()
    {
        var rules = Rules(d => d["ZERO"] = d["ZERO"] with { ServiceType = "W" });
        var r = VeeEngine.ValidateInterval(rules, Day(_ => 0m));
        Assert.Equal(TraceOutcome.NotForService, Outcome(r, "ZERO"));
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void Legacy_parameter_names_are_still_read()
    {
        var rules = Rules(d =>
        {
            d["MISS"] = VeeRule.FromJson("MISS", 70, "A", "I", "ERROR", true, false, "{\"maxEstimateGap\": 1}");
            d["HILO"] = VeeRule.FromJson("HILO", 90, "A", "I", "WARNING", true, false, "{\"highFactor\": 5, \"lowFactor\": 0.1}");
        });
        var r = VeeEngine.ValidateInterval(rules, Day(i => i is 40 or 41 ? null : 1.1m)); // 105.6 total: > 4x but < 5x
        Assert.DoesNotContain(r.Findings, f => f.RuleCode == "HILO");
        Assert.Equal(0.25m, r.Intervals[40].Value); // gap 2 > maxEstimateGap 1: historical, not interpolated 1.1
    }

    [Fact]
    public void REG_decrease_that_is_not_a_rollover_holds_the_register()
    {
        var r = VeeEngine.ValidateRegister(Rules(), Reg(50m, 1200m));
        Assert.Equal(DayOutcome.Pending, r.Outcome);
        Assert.Equal(Quality.Rejected, r.Quality);
        Assert.False(r.IsRollover);
        Assert.Equal("REG", Assert.Single(r.Findings).RuleCode);
    }

    [Fact]
    public void REG_dial_rollover_is_recognised_and_advance_wraps()
    {
        var r = VeeEngine.ValidateRegister(Rules(), Reg(5m, 99990m, linkedSum: 15m));
        Assert.Equal(DayOutcome.Final, r.Outcome);
        Assert.True(r.IsRollover);
        Assert.Equal(15.000m, r.Advance);
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void REG_drop_from_below_the_90_percent_threshold_is_not_a_rollover()
    {
        var r = VeeEngine.ValidateRegister(Rules(), Reg(5m, 85000m));
        Assert.False(r.IsRollover);
        Assert.Equal(DayOutcome.Pending, r.Outcome);
    }

    [Fact]
    public void REG_without_previous_reading_is_accepted()
    {
        var r = VeeEngine.ValidateRegister(Rules(), Reg(1200m, null));
        Assert.Equal(DayOutcome.Final, r.Outcome);
        Assert.Empty(r.Findings);
    }

    [Theory]
    [InlineData(24, 23, false)] // 4.3 % within 10 %
    [InlineData(24, 20, true)] // 20 %
    [InlineData(5, 0, true)] // interval sum zero: 100 %
    [InlineData(0, 0, false)] // nothing to compare
    public void SUM_compares_register_advance_with_the_interval_sum_within_10_percent(double advance, double sum, bool flagged)
    {
        var r = VeeEngine.ValidateRegister(Rules(), Reg(1000m + (decimal)advance, 1000m, (decimal)sum));
        Assert.Equal(flagged, r.Findings.Any(f => f.RuleCode == "SUM"));
        Assert.Equal(DayOutcome.Final, r.Outcome); // WARNING passes
    }

    [Fact]
    public void SUM_as_ERROR_holds_the_register()
    {
        var rules = Rules(d => d["SUM"] = d["SUM"] with { Severity = "ERROR" });
        var r = VeeEngine.ValidateRegister(rules, Reg(1024m, 1000m, 20m));
        Assert.Equal(DayOutcome.Pending, r.Outcome);
    }

    [Fact]
    public void SUM_legacy_tolerancePct_is_read()
    {
        var rules = Rules(d => d["SUM"] = VeeRule.FromJson("SUM", 110, "A", "S", "WARNING", true, false, "{\"tolerancePct\": 2}"));
        var r = VeeEngine.ValidateRegister(rules, Reg(1024m, 1000m, 23m));
        Assert.Contains(r.Findings, f => f.RuleCode == "SUM");
    }

    [Fact]
    public void Register_trace_marks_interval_rules_not_applicable()
    {
        var r = VeeEngine.ValidateRegister(Rules(), Reg(1024m, 1000m, 24m));
        Assert.Equal(TraceOutcome.NotForChannel, r.Trace.Single(t => t.RuleCode == "SPK").Outcome);
        Assert.Equal(TraceOutcome.Passed, r.Trace.Single(t => t.RuleCode == "SUM").Outcome);
    }
}

/// <summary>Estimator methods (prototype estimate()).</summary>
public sealed class EstimatorTests
{
    [Theory]
    [InlineData("interp", "INTERP")]
    [InlineData("Hist", "HIST")]
    [InlineData("PROFILE", "PROFILE")]
    [InlineData("median", null)]
    public void Normalize_accepts_the_three_methods_in_any_case(string input, string? expected)
        => Assert.Equal(expected, Estimator.Normalize(input));

    [Fact]
    public void Interpolation_at_the_day_edge_uses_history()
    {
        decimal?[] values = [null, null, 0.3m, 0.3m];
        var filled = Estimator.Fill(values, [false, false, true, true], new ChannelHistory(0.2m, 4.8m, [0.11m, 0.12m, 0.3m, 0.3m]), "INTERP", 4);
        Assert.Equal([0.11m, 0.12m, 0.3m, 0.3m], filled);
    }

    [Fact]
    public void Results_are_rounded_to_3_decimals_and_never_negative()
    {
        decimal?[] values = [0.1m, null, null, 0.2m, null];
        var filled = Estimator.Fill(values, [true, false, false, true, false], new ChannelHistory(-1m, null, null), "INTERP", 4);
        Assert.Equal(0.133m, filled[1]);
        Assert.Equal(0.167m, filled[2]);
        Assert.Equal(0m, filled[4]);
    }

    [Fact]
    public void Unknown_method_is_refused()
        => Assert.Throws<ArgumentException>(() => Estimator.Fill([null], [false], ChannelHistory.None, "median", 4));
}
