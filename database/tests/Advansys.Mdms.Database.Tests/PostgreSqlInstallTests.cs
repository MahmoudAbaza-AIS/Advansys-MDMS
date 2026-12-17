using Advansys.Data;
using Advansys.Mdms.DbModel;
using Advansys.Mdms.DbTool;
using Npgsql;

namespace Advansys.Mdms.Database.Tests;

/// <summary>M1 acceptance on PostgreSQL: fresh install, both schemas, seed data and runtime role permissions.</summary>
[Collection(PostgreSqlGroup.Name)]
[Trait("Category", "Integration")]
[Trait("Provider", "PostgreSql")]
public sealed class PostgreSqlInstallTests(PostgreSqlFixture db)
{
    private static readonly BulkTable IntervalRead = new("hes.interval_read",
    [
        new("batch_id", BulkColumnType.Int64),
        new("read_date", BulkColumnType.Date),
        new("channel_code", BulkColumnType.Text),
        new("uom_code", BulkColumnType.Text),
        new("seq_no", BulkColumnType.Int16),
        new("interval_start_utc", BulkColumnType.TimestampUtc),
        new("interval_minutes", BulkColumnType.Int16),
        new("value", BulkColumnType.Decimal),
    ]);

    [Fact]
    public async Task Verifier_passes_every_check_on_a_fresh_install()
    {
        var results = await new PostgreSqlVerifier(db.SetupConnection).VerifyAsync(MdmsModel.Build());
        var failed = results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}").ToList();
        Assert.True(failed.Count == 0, string.Join("\n", failed));
        Assert.True(results.Count >= 30);
    }

    [Fact]
    public async Task Install_created_partitions_for_the_whole_range()
    {
        // Install range: 21 days spanning November and December.
        // Daily tables x 21 days + monthly tables x 2 months, counted from the model (M1b: 2 daily, 8 monthly).
        var model = Advansys.Mdms.DbModel.MdmsModel.Build();
        var daily = model.Tables.Count(t => t.Partition?.Grain == Advansys.Mdms.DbModel.PartitionGrain.Day);
        var monthly = model.Tables.Count(t => t.Partition?.Grain == Advansys.Mdms.DbModel.PartitionGrain.Month);
        Assert.Equal((2, 8), (daily, monthly));
        Assert.Equal((daily * 21) + (monthly * 2), db.PartitionsCreated);
        await using var s = await PostgreSqlFixture.OpenAsync(db.SetupConnection);
        var names = await s.QueryAsync<string>("SELECT partition_name FROM mdm.v_partition WHERE table_name = 'interval_value' ORDER BY partition_name");
        Assert.Equal("interval_value_p20261125", names[0]);
        Assert.Equal("interval_value_p20261215", names[^1]);
    }

    [Fact]
    public async Task Second_install_into_the_same_database_is_refused()
    {
        var scripts = ScriptSet.Load(Path.Combine(RepoRoot.Path, "database", "generated", "postgresql"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new PostgreSqlInstaller(db.SetupConnection).InstallAsync(scripts, new LoginPasswords(null, null, null), PostgreSqlFixture.InstallRange.From, PostgreSqlFixture.InstallRange.To));
        Assert.Contains("already contains an MDMS installation", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hes_login_lands_a_batch_with_binary_copy_into_the_right_partition()
    {
        var readDate = new DateOnly(2026, 12, 1);
        await using var s = await PostgreSqlFixture.OpenAsync(db.HesConnection);
        await s.BeginAsync();
        var batchId = await s.InsertReturningIdAsync(
            "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, channel_count, corr_id) VALUES (@ref, @meter, @d, 1, @corr)",
            "id",
            new { @ref = "IT-COPY-1", meter = "EM100001", d = readDate, corr = "corr-it-copy-1" });
        var start = new DateTime(2026, 11, 30, 22, 0, 0, DateTimeKind.Utc); // local midnight Cairo, winter
        var rows = Enumerable.Range(0, 96).Select(i => new object?[] { batchId, readDate, "E_AI", "kWh", (short)(i + 1), start.AddMinutes(15 * i), (short)15, 0.25m });
        Assert.Equal(96, await s.BulkLoadAsync(IntervalRead, rows));
        await s.CommitAsync();

        var partitions = await s.QueryAsync<string>("SELECT DISTINCT CAST(tableoid::regclass AS text) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId });
        Assert.Equal(["hes.interval_read_p20261201"], partitions);
        Assert.Equal(24m, await s.ScalarAsync<decimal>("SELECT sum(value) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId }));
    }

    [Fact]
    public async Task Hes_login_creates_partitions_for_back_dated_data_through_the_definer_function()
    {
        var old = new DateOnly(2026, 6, 15); // outside the install range
        await using var s = await PostgreSqlFixture.OpenAsync(db.HesConnection);
        var insert = "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES ('IT-OLD-1', 'EM100002', @d, 'corr-it-old-1')";
        var ex = await Assert.ThrowsAsync<PostgresException>(() => s.ExecuteAsync(insert, new { d = old }));
        Assert.Equal("23514", ex.SqlState); // no partition of relation found for row

        // One back-dated day needs three hes partitions: read_batch (June), interval_read (the day), register_read (June).
        Assert.Equal(3, await s.ScalarAsync<int>("SELECT hes.ensure_partitions(@d, @d)", new { d = old }));
        Assert.Equal(1, await s.ExecuteAsync(insert, new { d = old }));
        Assert.Equal(0, await s.ScalarAsync<int>("SELECT hes.ensure_partitions(@d, @d)", new { d = old })); // idempotent
    }

    [Fact]
    public async Task Hes_login_cannot_read_or_write_mdm()
    {
        await using var s = await PostgreSqlFixture.OpenAsync(db.HesConnection);
        await AssertDenied(() => s.ScalarAsync<long>("SELECT count(*) FROM mdm.device"));
        await AssertDenied(() => s.ScalarAsync<int>("SELECT mdm.ensure_partitions(CURRENT_DATE, CURRENT_DATE)"));
    }

    [Fact]
    public async Task Hes_login_cannot_delete_landing_rows()
    {
        await using var s = await PostgreSqlFixture.OpenAsync(db.HesConnection);
        await AssertDenied(() => s.ExecuteAsync("DELETE FROM hes.read_batch WHERE batch_ref = 'none'"));
    }

    [Fact]
    public async Task Reporting_login_sees_masked_personal_data_only()
    {
        await using (var admin = await PostgreSqlFixture.OpenAsync(db.SetupConnection))
        {
            await admin.ExecuteAsync(
                "INSERT INTO mdm.account (account_no, customer_name, phone, email) VALUES ('ACC-IT-1', 'Synthetic Customer', '+20 100 000 0000', 'synthetic@example.invalid')");
        }

        await using var s = await PostgreSqlFixture.OpenAsync(db.ReportConnection);
        await AssertDenied(() => s.ScalarAsync<string>("SELECT customer_name FROM mdm.account WHERE account_no = 'ACC-IT-1'"));
        var row = await s.QuerySingleOrDefaultAsync<MaskedAccount>("SELECT account_no, customer_name, phone, email FROM mdm.v_account WHERE account_no = 'ACC-IT-1'");
        Assert.NotNull(row);
        Assert.Equal("ACC-IT-1", row.AccountNo);
        Assert.Null(row.CustomerName);
        Assert.Null(row.Phone);
        Assert.Null(row.Email);
        await AssertDenied(() => s.ScalarAsync<long>("SELECT count(*) FROM hes.read_batch"));
        await AssertDenied(() => s.ExecuteAsync("UPDATE mdm.app_setting SET setting_value = 'UTC' WHERE setting_key = 'display.time_zone'"));
    }

    [Fact]
    public async Task App_login_cannot_delete_measurements_or_change_schema_version()
    {
        await using var s = await PostgreSqlFixture.OpenAsync(db.AppConnection);
        await AssertDenied(() => s.ExecuteAsync("DELETE FROM mdm.interval_value WHERE mc_id = -1"));
        await AssertDenied(() => s.ExecuteAsync("UPDATE mdm.schema_version SET model_version = 'x'"));
        await AssertDenied(() => s.ExecuteAsync("CREATE TABLE mdm.rogue (id int)"));
        Assert.Equal(MdmsModel.Version, await s.ScalarAsync<string>("SELECT model_version FROM mdm.schema_version"));
    }

    [Fact]
    public async Task Check_constraints_reject_invalid_codes()
    {
        await using var s = await PostgreSqlFixture.OpenAsync(db.AppConnection);
        var ex = await Assert.ThrowsAsync<PostgresException>(() => s.ExecuteAsync(
            "INSERT INTO mdm.retention_policy (table_name, partition_grain, is_enabled) VALUES ('x.y', 'DAY', true)"));
        Assert.Equal("23514", ex.SqlState); // enabling retention without a period is rejected
        ex = await Assert.ThrowsAsync<PostgresException>(() => s.ExecuteAsync(
            "INSERT INTO mdm.uom (code, name, dimension) VALUES ('X', 'x', 'BOGUS')"));
        Assert.Equal("23514", ex.SqlState);
    }

    [Fact]
    public async Task Audit_log_and_histories_are_append_only_for_the_app_login()
    {
        await using var s = await PostgreSqlFixture.OpenAsync(db.AppConnection);
        await s.ExecuteAsync(
            "INSERT INTO mdm.audit_log (username, action, entity_type, chain_id, chain_seq, row_hash) VALUES ('it', 'TEST', 'test', 'it-chain', 1, 'x')");
        await AssertDenied(() => s.ExecuteAsync("UPDATE mdm.audit_log SET note = 'tamper' WHERE chain_id = 'it-chain'"));
        await AssertDenied(() => s.ExecuteAsync("DELETE FROM mdm.audit_log WHERE chain_id = 'it-chain'"));
        await AssertDenied(() => s.ExecuteAsync("UPDATE mdm.interval_change SET reason = 'x' WHERE mc_id = -1"));
        await AssertDenied(() => s.ExecuteAsync("DELETE FROM mdm.exception_history WHERE exception_id = -1"));
        await using var r = await PostgreSqlFixture.OpenAsync(db.ReportConnection);
        await AssertDenied(() => r.ScalarAsync<long>("SELECT count(*) FROM mdm.refresh_token"));
        Assert.Null(await r.ScalarAsync<string>("SELECT client_ip FROM mdm.v_audit_log WHERE chain_id = 'it-chain'"));
    }

    [Fact]
    public async Task Remote_command_cannot_be_approved_by_its_requester()
    {
        await using var s = await PostgreSqlFixture.OpenAsync(db.AppConnection);
        await s.BeginAsync();
        var user = await s.ScalarAsync<long>("INSERT INTO mdm.app_user (username, display_name) VALUES ('it-four-eyes', 'IT') RETURNING id");
        var dev = await s.ScalarAsync<long>(
            "INSERT INTO mdm.device (meter_no, service_type, device_config_id, manufacturer, model, serial_no) SELECT 'EM-4EYES', 'E', id, 'm', 'm', 'S-4EYES' FROM mdm.device_config WHERE code = 'ELEC-1P' RETURNING id");
        var ex = await Assert.ThrowsAsync<PostgresException>(() => s.ExecuteAsync(
            "INSERT INTO mdm.remote_command (command_no, device_id, meter_no, command_type, reason, requested_by_user_id, requested_by, approved_by_user_id, expires_at_utc) VALUES ('CMD-IT', @d, 'EM-4EYES', 'DISCONNECT', 'it', @u, 'it', @u, now())",
            new { d = dev, u = user }));
        Assert.Equal("23514", ex.SqlState);
        await s.RollbackAsync();
    }

    [Fact]
    public async Task Seeded_vee_rule_set_is_active_and_proposed()
    {
        await using var s = await PostgreSqlFixture.OpenAsync(db.AppConnection);
        Assert.Equal(1L, await s.ScalarAsync<long>("SELECT count(*) FROM mdm.vee_rule_set WHERE status = 'ACTIVE'"));
        Assert.Equal(MdmsModel.VeeRules.Count, (int)await s.ScalarAsync<long>("SELECT count(*) FROM mdm.vee_rule r JOIN mdm.vee_rule_set s ON s.id = r.rule_set_id WHERE s.version_no = 1"));
        // Prototype (/index.html RULES0) thresholds, PROPOSED (Q-07)
        Assert.Equal(8, (int)await s.ScalarAsync<int>("SELECT (params->>'factor')::int FROM mdm.vee_rule WHERE rule_code = 'SPK'"));
        Assert.Equal("INTERP", await s.ScalarAsync<string>("SELECT params->>'method' FROM mdm.vee_rule WHERE rule_code = 'MISS'"));
        Assert.Equal("DEV,INST", await s.ScalarAsync<string>("SELECT string_agg(rule_code, ',' ORDER BY sequence_no) FROM mdm.vee_rule WHERE is_locked"));
        Assert.Contains("PROPOSED", await s.ScalarAsync<string>("SELECT change_reason FROM mdm.vee_rule_set WHERE version_no = 1"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Concurrent_workers_claim_disjoint_batches_with_skip_locked()
    {
        var readDate = new DateOnly(2026, 12, 2);
        await using (var hes = await PostgreSqlFixture.OpenAsync(db.HesConnection))
        {
            for (int i = 0; i < 30; i++)
            {
                await hes.ExecuteAsync(
                    "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES (@r, 'EM-CLAIM', @d, @r)",
                    new { r = $"IT-CLAIM-{i:D2}", d = readDate });
            }
        }

        var spec = new ClaimSpec("hes.read_batch", ["id", "read_date"], "status = 'NEW' AND meter_no = 'EM-CLAIM'", "received_at_utc, id", "PICKED", ["id", "batch_ref"]);
        await using var w1 = await PostgreSqlFixture.OpenAsync(db.AppConnection);
        await using var w2 = await PostgreSqlFixture.OpenAsync(db.AppConnection);
        await w1.BeginAsync();
        await w2.BeginAsync();

        // Worker 1 holds its locks (transaction open) while worker 2 claims: SKIP LOCKED must not block or overlap.
        var first = await w1.ClaimAsync<Claimed>(spec, "worker-1", DateTime.UtcNow, 12);
        var second = await w2.ClaimAsync<Claimed>(spec, "worker-2", DateTime.UtcNow, 12).WaitAsync(TimeSpan.FromSeconds(10));
        await w1.CommitAsync();
        await w2.CommitAsync();

        Assert.Equal(12, first.Count);
        Assert.Equal(12, second.Count);
        Assert.Empty(first.Select(c => c.Id).Intersect(second.Select(c => c.Id)));

        await using var check = await PostgreSqlFixture.OpenAsync(db.AppConnection);
        var states = await check.QueryAsync<ClaimState>("SELECT status, picked_by, count(*) AS n FROM hes.read_batch WHERE meter_no = 'EM-CLAIM' GROUP BY status, picked_by ORDER BY status, picked_by");
        Assert.Equal([new ClaimState("NEW", null, 6), new ClaimState("PICKED", "worker-1", 12), new ClaimState("PICKED", "worker-2", 12)], states);
    }

    private static async Task AssertDenied(Func<Task> action)
    {
        var ex = await Assert.ThrowsAsync<PostgresException>(action);
        Assert.Equal("42501", ex.SqlState); // insufficient_privilege
    }

    private sealed record MaskedAccount(string AccountNo, string? CustomerName, string? Phone, string? Email);

    private sealed record Claimed(long Id, string BatchRef);

    private sealed record ClaimState(string Status, string? PickedBy, long N);
}
