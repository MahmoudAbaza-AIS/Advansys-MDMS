using Advansys.HesSim.Generation;
using Advansys.HesSim.Services;
using Advansys.Mdms.Landing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Advansys.HesSim.Tests;

/// <summary>The simulator against a real database (PostgreSQL, or SQL Server with MDMS_SIM_PROVIDER=SqlServer) with the generated schema, connected as the hes login.</summary>
[Collection(HesDbGroup.Name)]
[Trait("Category", "Integration")]
public sealed class LandingIntegrationTests(HesDbFixture db)
{
    private SimContext Context(int firstE, int firstW, int e = 40, int w = 20) => Sim.Context(Sim.Options(e, w, firstE: firstE, firstW: firstW, connection: db.HesConnection));

    [Fact]
    public async Task Backfill_lands_batches_intervals_and_registers_through_the_hes_login()
    {
        var ctx = this.Context(300001, 400001);
        await ctx.SyncFleetAsync(CancellationToken.None);
        var result = await new BackfillService(ctx).RunAsync(new BackfillRequest(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), Meters: 20, DefectPercent: 0), "test", CancellationToken.None);
        Assert.Equal(40, result.Messages);
        // 20 of 40 E + 20 W meters in fleet proportion: 13 electricity, 7 water.
        Assert.Equal((13 * 2 * 96 * 2) + (7 * 2 * 24), result.Intervals);
        Assert.Equal(40, result.Registers);

        await using var s = await HesDbFixture.OpenAsync(db.HesConnection);
        Assert.Equal("mdms_hes", await s.ScalarAsync<string>("SELECT current_user"));
        var p = new { e = "EM300%", w = "WM400%" };
        Assert.Equal(40, await s.ScalarAsync<long>("SELECT count(*) FROM hes.read_batch WHERE (meter_no LIKE @e OR meter_no LIKE @w) AND read_date BETWEEN '2026-12-01' AND '2026-12-02'", p));
        Assert.Equal(40, await s.ScalarAsync<long>("SELECT count(DISTINCT corr_id) FROM hes.read_batch WHERE meter_no LIKE @e OR meter_no LIKE @w", p));
        Assert.Equal(0, await s.ScalarAsync<long>("SELECT count(*) FROM hes.read_batch WHERE (meter_no LIKE @e OR meter_no LIKE @w) AND (payload_hash IS NULL OR status <> 'NEW' OR source_system <> 'HES_SIM' OR batch_ref NOT LIKE 'HS-%')", p));
        Assert.Equal(result.Intervals, await s.ScalarAsync<long>("SELECT count(*) FROM hes.interval_read i JOIN hes.read_batch b ON b.id = i.batch_id AND b.read_date = i.read_date WHERE b.meter_no LIKE @e OR b.meter_no LIKE @w", p));

        // The stored payload hash equals the hash recomputed from the stored rows.
        var batch = await s.QuerySingleOrDefaultAsync<BatchRow>(
            "SELECT id, read_date, payload_hash FROM hes.read_batch WHERE meter_no = 'EM300001' AND read_date = '2026-12-01'");
        var intervals = await s.QueryAsync<LandingIntervalRow>("SELECT channel_code, uom_code, seq_no, value FROM hes.interval_read WHERE batch_id = @id AND read_date = @d", new { id = batch!.Id, d = batch.ReadDate });
        var registers = await s.QueryAsync<LandingRegisterRow>("SELECT channel_code, uom_code, value FROM hes.register_read WHERE batch_id = @id AND read_date = @d", new { id = batch.Id, d = batch.ReadDate });
        Assert.Equal(batch.PayloadHash, LandingContract.PayloadHash(
            intervals.Select(i => new LandingInterval(i.ChannelCode, i.UomCode, i.SeqNo, i.Value)),
            registers.Select(r => new LandingRegister(r.ChannelCode, r.UomCode, r.Value))));

        var run = await s.QuerySingleOrDefaultAsync<SimRunRow>("SELECT run_type, meter_count, messages_sent, stopped_at_utc FROM hes.sim_run WHERE id = @id", new { id = result.RunId });
        Assert.Equal(("BACKFILL", 20, 40L), (run!.RunType, run.MeterCount, run.MessagesSent));
        Assert.NotNull(run.StoppedAtUtc);
    }

    [Fact]
    public async Task Backfill_creates_missing_partitions_and_writes_100_quarter_hours_on_the_autumn_dst_day()
    {
        var ctx = this.Context(310001, 410001, 2, 1);
        var result = await new BackfillService(ctx).RunAsync(new BackfillRequest(new DateOnly(2026, 10, 29), new DateOnly(2026, 10, 29), DefectPercent: 0), "test", CancellationToken.None);
        Assert.Equal(3, result.Messages);
        await using var s = await HesDbFixture.OpenAsync(db.HesConnection);
        Assert.Equal(100, await s.ScalarAsync<long>("SELECT count(*) FROM hes.interval_read i JOIN hes.read_batch b ON b.id = i.batch_id AND b.read_date = i.read_date WHERE b.meter_no = 'EM310001' AND i.channel_code = 'E_AI'"));
        Assert.Equal(25, await s.ScalarAsync<long>("SELECT count(*) FROM hes.interval_read i JOIN hes.read_batch b ON b.id = i.batch_id AND b.read_date = i.read_date WHERE b.meter_no = 'WM410001'"));
    }

    [Fact]
    public async Task Backfill_with_defects_writes_defective_rows_and_resends()
    {
        var ctx = this.Context(320001, 420001);
        ctx.State.Settings = ctx.State.Settings with { CorrectionPercent = 100 };
        var result = await new BackfillService(ctx).RunAsync(new BackfillRequest(new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 3), DefectPercent: 100), "test", CancellationToken.None);
        Assert.Equal(60, result.Defects);
        Assert.True(result.Corrections > 0);
        await using var s = await HesDbFixture.OpenAsync(db.HesConnection);
        Assert.Equal(result.Corrections, await s.ScalarAsync<long>("SELECT count(*) FROM hes.read_batch WHERE read_date = '2026-12-03' AND is_resend = @t AND (meter_no LIKE 'EM32%' OR meter_no LIKE 'WM42%')", new { t = true }));
        Assert.Equal(result.Messages, ctx.State.Counters["sent"]);
    }

    [Fact]
    public async Task Command_executor_executes_fails_and_expires_commands()
    {
        var ctx = this.Context(330001, 430001, 5, 5);
        ctx.State.Settings = ctx.State.Settings with { CommandFailurePercent = 0 };
        await ctx.SyncFleetAsync(CancellationToken.None);
        var now = Sim.Now;
        await using (var app = await HesDbFixture.OpenAsync(db.AppConnection))
        {
            const string Sql = "INSERT INTO hes.command_request (command_ref, mdm_command_id, meter_no, command_type, requested_at_utc, expires_at_utc, corr_id) VALUES (@r, @id, @m, @t, @req, @exp, @corr)";
            await app.ExecuteAsync(Sql, new { r = "CMD-T-1", id = 1L, m = "EM330001", t = "DISCONNECT", req = now.AddMinutes(-5), exp = (DateTime?)now.AddHours(1), corr = "c1" });
            await app.ExecuteAsync(Sql, new { r = "CMD-T-2", id = 2L, m = "WM430001", t = "DISCONNECT", req = now.AddMinutes(-4), exp = (DateTime?)null, corr = "c2" });
            await app.ExecuteAsync(Sql, new { r = "CMD-T-3", id = 3L, m = "EM330002", t = "ON_DEMAND_READ", req = now.AddMinutes(-3), exp = (DateTime?)null, corr = "c3" });
            await app.ExecuteAsync(Sql, new { r = "CMD-T-4", id = 4L, m = "WM430002", t = "TIME_SYNC", req = now.AddMinutes(-2), exp = (DateTime?)null, corr = "c4" });
            await app.ExecuteAsync(Sql, new { r = "CMD-T-5", id = 5L, m = "EM330003", t = "RECONNECT", req = now.AddHours(-3), exp = (DateTime?)now.AddHours(-1), corr = "c5" });
            await app.ExecuteAsync(Sql, new { r = "CMD-T-6", id = 6L, m = "EM999999", t = "DISCONNECT", req = now.AddMinutes(-1), exp = (DateTime?)null, corr = "c6" });
        }

        var outcomes = await new CommandExecutor(ctx, NullLogger<CommandExecutor>.Instance).PollOnceAsync(CancellationToken.None);
        Assert.Equal(5, outcomes.Count);

        await using var s = await HesDbFixture.OpenAsync(db.HesConnection);
        var rows = (await s.QueryAsync<Data.CommandRow>("SELECT id, command_ref, meter_no, command_type, requested_at_utc, expires_at_utc, status, result_code, result_text, result_batch_ref, executed_at_utc, corr_id FROM hes.command_request WHERE command_ref LIKE 'CMD-T-%'"))
            .ToDictionary(r => r.CommandRef);
        Assert.Equal(("EXECUTED", "OK"), (rows["CMD-T-1"].Status, rows["CMD-T-1"].ResultCode));
        Assert.Equal("DISCONNECTED", await s.ScalarAsync<string>("SELECT relay_state FROM hes.meter WHERE meter_no = 'EM330001'"));
        Assert.Equal(("FAILED", "UNSUPPORTED"), (rows["CMD-T-2"].Status, rows["CMD-T-2"].ResultCode));
        Assert.Equal("NONE", await s.ScalarAsync<string>("SELECT relay_state FROM hes.meter WHERE meter_no = 'WM430001'"));
        Assert.Equal(("EXECUTED", "OK", "OD-CMD-T-3"), (rows["CMD-T-3"].Status, rows["CMD-T-3"].ResultCode, rows["CMD-T-3"].ResultBatchRef));
        Assert.Equal(1, await s.ScalarAsync<long>("SELECT count(*) FROM hes.register_read r JOIN hes.read_batch b ON b.id = r.batch_id AND b.read_date = r.read_date WHERE b.batch_ref = 'OD-CMD-T-3' AND r.channel_code = 'E_AI_REG' AND r.value > 0"));
        Assert.Equal(("EXECUTED", "OK"), (rows["CMD-T-4"].Status, rows["CMD-T-4"].ResultCode));
        Assert.Equal(("EXPIRED", "EXPIRED"), (rows["CMD-T-5"].Status, rows["CMD-T-5"].ResultCode));
        Assert.Equal(("FAILED", "UNKNOWN_METER"), (rows["CMD-T-6"].Status, rows["CMD-T-6"].ResultCode));
        Assert.All(rows.Values, r => Assert.NotNull(r.ExecutedAtUtc));
        Assert.Equal(1, await s.ScalarAsync<long>("SELECT count(*) FROM hes.device_event WHERE meter_no = 'EM330001' AND event_code = 'RELAY_CHANGE'"));
        Assert.Equal(1, await s.ScalarAsync<long>("SELECT count(*) FROM hes.device_event WHERE meter_no = 'WM430002' AND event_code = 'CLOCK_SYNC'"));

        // A second poll finds nothing new.
        Assert.Empty(await new CommandExecutor(ctx, NullLogger<CommandExecutor>.Instance).PollOnceAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Command_executor_fails_commands_at_the_configured_failure_share()
    {
        var ctx = this.Context(340001, 440001, 2, 0);
        ctx.State.Settings = ctx.State.Settings with { CommandFailurePercent = 100 };
        await ctx.SyncFleetAsync(CancellationToken.None);
        await using (var app = await HesDbFixture.OpenAsync(db.AppConnection))
        {
            await app.ExecuteAsync("INSERT INTO hes.command_request (command_ref, mdm_command_id, meter_no, command_type) VALUES ('CMD-F-1', 11, 'EM340001', 'DISCONNECT')");
        }

        var outcome = Assert.Single(await new CommandExecutor(ctx, NullLogger<CommandExecutor>.Instance).PollOnceAsync(CancellationToken.None));
        Assert.Equal(("FAILED", "COMM_FAILURE"), (outcome.Status, outcome.ResultCode));
        await using var s = await HesDbFixture.OpenAsync(db.HesConnection);
        Assert.Equal("CONNECTED", await s.ScalarAsync<string>("SELECT relay_state FROM hes.meter WHERE meter_no = 'EM340001'"));
    }

    [Fact]
    public async Task Scenarios_write_the_expected_rows()
    {
        var ctx = this.Context(350001, 450001);
        await ctx.SyncFleetAsync(CancellationToken.None);
        var runner = new ScenarioRunner(ctx);
        var results = new Dictionary<string, ScenarioResult>();
        foreach (var sc in ScenarioRunner.Scenarios)
        {
            results[sc.Name] = await runner.RunAsync(sc.Name, "test", CancellationToken.None);
        }

        await using var s = await HesDbFixture.OpenAsync(db.HesConnection);

        // duplicate-message: the original, a copy with the same ID and a copy with a new ID, all with the same content.
        var dup = results["duplicate-message"];
        Assert.Equal(3, dup.Messages);
        var dupRows = await s.QueryAsync<RefHashRow>("SELECT batch_ref, payload_hash FROM hes.read_batch WHERE meter_no = 'EM350001' AND read_date = '2026-12-12' AND batch_ref LIKE 'HS-%' ORDER BY id");
        Assert.Equal(3, dupRows.Count);
        Assert.Single(dupRows.Select(r => r.PayloadHash).Distinct());
        Assert.Equal(dupRows[0].BatchRef, dupRows[1].BatchRef);
        Assert.NotEqual(dupRows[0].BatchRef, dupRows[2].BatchRef);

        Assert.Equal(3, await s.ScalarAsync<long>("SELECT count(*) FROM hes.read_batch WHERE meter_no IN (@m)", new { m = results["unknown-meter"].Meters }));
        Assert.All(results["unknown-meter"].Meters, m => Assert.Matches("^(EM|WM)9[0-9]{5}$", m));
        Assert.Equal(5, results["malformed"].Messages);
        Assert.Equal(20, results["spike-burst"].Messages);
        Assert.Equal(10, results["missing-day"].Messages);
        long nullValues = await s.ScalarAsync<long>(
            "SELECT count(*) FROM hes.interval_read i JOIN hes.read_batch b ON b.id = i.batch_id AND b.read_date = i.read_date WHERE b.batch_ref LIKE @p AND i.value IS NULL",
            new { p = $"SC{results["missing-day"].RunId}-%" });
        Assert.True(nullValues >= 10 * 4, $"long gaps expected, got {nullValues} null values");

        // dst-days: 2 days x 20 meters, 92 and 100 quarter-hours.
        Assert.Equal(40, results["dst-days"].Messages);
        var dst = await s.QueryAsync<DateCountRow>(
            "SELECT b.read_date, count(*) AS cnt FROM hes.interval_read i JOIN hes.read_batch b ON b.id = i.batch_id AND b.read_date = i.read_date WHERE b.batch_ref LIKE @p AND b.meter_no = 'EM350001' AND i.channel_code = 'E_AI' GROUP BY b.read_date ORDER BY b.read_date",
            new { p = $"SC{results["dst-days"].RunId}-%" });
        Assert.Equal([new DateCountRow(new DateOnly(2026, 4, 24), 92L), new DateCountRow(new DateOnly(2026, 10, 29), 100L)], dst);

        // rollover: 14 days for the 4 rollover meters; every register series wraps once.
        Assert.Equal(56, results["rollover"].Messages);
        var regs = await s.QueryAsync<MeterRegRow>(
            "SELECT b.meter_no, b.read_date, r.value FROM hes.register_read r JOIN hes.read_batch b ON b.id = r.batch_id AND b.read_date = r.read_date WHERE b.batch_ref LIKE @p ORDER BY b.meter_no, b.read_date",
            new { p = $"SC{results["rollover"].RunId}-%" });
        foreach (var g in regs.GroupBy(r => r.MeterNo))
        {
            var values = g.Select(r => r.Value).ToList();
            Assert.Equal(14, values.Count);
            Assert.Equal(1, values.Zip(values.Skip(1)).Count(p => p.Second < p.First));
        }

        Assert.Equal(20, results["power-outage"].Events);
        Assert.Equal(10, await s.ScalarAsync<long>("SELECT count(*) FROM hes.device_event WHERE event_code = 'POWER_OUT' AND severity = 'CRITICAL' AND meter_no LIKE 'EM35%'"));
        Assert.Equal(10, await s.ScalarAsync<long>("SELECT count(*) FROM hes.device_event WHERE event_code = 'POWER_RESTORE' AND meter_no LIKE 'EM35%'"));

        Assert.Equal(5, results["commission-5"].Commissioned);
        Assert.Equal(5, await s.ScalarAsync<long>("SELECT count(*) FROM hes.commissioning WHERE meter_no IN (@m) AND device_config_code IN ('ELEC-1P', 'ELEC-3P', 'WATER') AND status = 'NEW'", new { m = results["commission-5"].Meters }));
        Assert.Equal(5, await s.ScalarAsync<long>("SELECT count(*) FROM hes.meter WHERE meter_no IN (@m)", new { m = results["commission-5"].Meters }));
        Assert.Equal(9, await s.ScalarAsync<long>("SELECT count(*) FROM hes.sim_run WHERE run_type = 'SCENARIO' AND id IN (@ids)", new { ids = results.Values.Select(r => r.RunId).ToList() }));
    }

    [Fact]
    public async Task Feed_sends_the_collecting_day_with_late_messages_after_the_delay()
    {
        var time = new FixedTime(Sim.Now);
        var ctx = new SimContext(Sim.Options(20, 10, firstE: 360001, firstW: 460001, connection: db.HesConnection), time);
        ctx.State.Settings = ctx.State.Settings with { DefectPercent = 0, LatePercent = 50, RatePerSecond = 100, BatchSize = 100, CommissionPerDay = 0, EventsPerMeterPerDay = 0 };
        // No fleet sync: the shared test database holds meters of other tests.
        var feed = new FeedEngine(ctx, NullLogger<FeedEngine>.Instance);
        Assert.True(await feed.StartFeedAsync("test", CancellationToken.None));
        time.Utc = time.Utc.AddSeconds(5);
        int first = await feed.StepAsync(CancellationToken.None);
        Assert.InRange(first, 1, 29);
        Assert.Equal(new DateOnly(2026, 12, 12), ctx.State.CollectingDate);
        time.Utc = time.Utc.AddMinutes(21);
        int second = await feed.StepAsync(CancellationToken.None);
        Assert.Equal(30, first + second);
        Assert.True(await feed.StopFeedAsync(CancellationToken.None));

        await using var s = await HesDbFixture.OpenAsync(db.HesConnection);
        Assert.Equal(30, await s.ScalarAsync<long>("SELECT count(*) FROM hes.read_batch WHERE read_date = '2026-12-12' AND (meter_no LIKE 'EM36%' OR meter_no LIKE 'WM46%')"));
        Assert.Equal(second, await s.ScalarAsync<long>("SELECT count(*) FROM hes.read_batch WHERE read_date = '2026-12-12' AND is_late = @t AND (meter_no LIKE 'EM36%' OR meter_no LIKE 'WM46%')", new { t = true }));
        Assert.Equal(1, await s.ScalarAsync<long>("SELECT count(*) FROM hes.sim_run WHERE run_type = 'FEED' AND stopped_at_utc IS NOT NULL AND messages_sent = 30"));

        // A restarted feed does not resend what already landed.
        var again = new FeedEngine(ctx, NullLogger<FeedEngine>.Instance);
        Assert.True(await again.StartFeedAsync("test", CancellationToken.None));
        time.Utc = time.Utc.AddSeconds(5);
        Assert.Equal(0, await again.StepAsync(CancellationToken.None));
        await again.StopFeedAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Migration_import_and_reconcile_match()
    {
        var ctx = this.Context(370001, 470001, 3, 2);
        var tool = new MigrationTool(ctx);
        var dir = Directory.CreateTempSubdirectory("hessim-mig-");
        try
        {
            string legacy = Path.Combine(dir.FullName, "legacy.csv");
            string baseline = Path.Combine(dir.FullName, "baseline.csv");
            string report = Path.Combine(dir.FullName, "report.csv");
            int rows = await tool.ExportLegacySampleAsync(legacy, 3, 5, new DateOnly(2026, 12, 10), CancellationToken.None);
            Assert.Equal((3 * 3 * ((96 * 2) + 1)) + (2 * 3 * (24 + 1)), rows);
            var (messages, baselineRows, _) = await tool.ImportAsync(legacy, "T01", baseline, "test", CancellationToken.None);
            Assert.Equal(15, messages);
            Assert.Equal((3 * 3 * 2) + (2 * 3), baselineRows);
            var rec = await tool.ReconcileAsync("T01", baseline, report, CancellationToken.None);
            Assert.All(rec, r => Assert.Equal("MATCHED", r.Result));
            Assert.Equal(baselineRows, rec.Count);

            await using var s = await HesDbFixture.OpenAsync(db.HesConnection);
            Assert.Equal(15, await s.ScalarAsync<long>("SELECT count(*) FROM hes.read_batch WHERE source_system = 'MIGRATION' AND batch_ref LIKE 'MIG-T01-%'"));
        }
        finally
        {
            dir.Delete(true);
        }
    }

    private sealed record LandingIntervalRow(string ChannelCode, string UomCode, short SeqNo, decimal? Value);

    private sealed record LandingRegisterRow(string ChannelCode, string UomCode, decimal? Value);

    private sealed record BatchRow(long Id, DateOnly ReadDate, string PayloadHash);

    private sealed record RefHashRow(string BatchRef, string PayloadHash);

    private sealed record DateCountRow(DateOnly ReadDate, long Cnt);

    private sealed record MeterRegRow(string MeterNo, DateOnly ReadDate, decimal Value);

    private sealed record SimRunRow(string RunType, int MeterCount, long MessagesSent, DateTime? StoppedAtUtc);
}
