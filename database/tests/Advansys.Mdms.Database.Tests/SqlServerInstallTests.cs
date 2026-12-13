using Advansys.Data;
using Advansys.Mdms.DbModel;
using Advansys.Mdms.DbTool;
using Microsoft.Data.SqlClient;

namespace Advansys.Mdms.Database.Tests;

/// <summary>SQL Server: install with the real installer, verifier, and login-level permission checks.</summary>
[Collection(SqlServerGroup.Name)]
[Trait("Category", "Integration")]
[Trait("Provider", "SqlServer")]
public sealed class SqlServerInstallTests(SqlServerFixture db)
{
    private const int PermissionDenied = 229;
    private const int CheckViolation = 547;

    [Fact]
    public async Task Verifier_passes_every_check_on_a_fresh_install()
    {
        var results = await new SqlServerVerifier(db.SetupConnection).VerifyAsync(MdmsModel.Build());
        var failed = results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}").ToList();
        Assert.True(failed.Count == 0, string.Join("\n", failed));
        Assert.True(results.Count >= 30, $"only {results.Count} checks");
        TestContext.Current.SendDiagnosticMessage($"SQL Server verifier: {results.Count} checks passed on {db.EngineVersion.Split('\n')[0]}");
    }

    [Fact]
    public async Task Install_added_boundaries_for_the_whole_range()
    {
        // Install range 2026-11-25..2026-12-15: 21 day boundaries per daily function, 2 month boundaries per monthly one.
        await using var s = await SqlServerFixture.OpenAsync(db.SetupConnection);
        var functions = await s.QueryAsync<string>("SELECT name FROM sys.partition_functions WHERE name LIKE N'pf[_]mdms[_]%'");
        int daily = functions.Count(f => f.StartsWith("pf_mdms_day_", StringComparison.Ordinal));
        int monthly = functions.Count(f => f.StartsWith("pf_mdms_month_", StringComparison.Ordinal));
        Assert.True(daily > 0 && monthly > 0);
        Assert.Equal((daily * 21) + (monthly * 2), db.BoundariesCreated);
        var first = await s.ScalarAsync<DateTime>(
            "SELECT MIN(CAST(v.value AS date)) FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id WHERE f.name = N'pf_mdms_day_date'");
        Assert.Equal(new DateTime(2026, 11, 25), first);
    }

    [Fact]
    public async Task Second_install_into_the_same_database_is_refused()
    {
        var scripts = ScriptSet.Load(Path.Combine(RepoRoot.Path, "database", "generated", "sqlserver"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SqlServerInstaller(db.SetupConnection).InstallAsync(scripts, new LoginPasswords(null, null, null), PostgreSqlFixture.InstallRange.From, PostgreSqlFixture.InstallRange.To));
        Assert.Contains("already contains an MDMS installation", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logins_are_mapped_to_their_roles_only()
    {
        await using var s = await SqlServerFixture.OpenAsync(db.SetupConnection);
        var members = await s.QueryAsync<Membership>(
            """
            SELECT m.name AS member_name, r.name AS role_name
              FROM sys.database_role_members rm
              JOIN sys.database_principals r ON r.principal_id = rm.role_principal_id
              JOIN sys.database_principals m ON m.principal_id = rm.member_principal_id
             WHERE m.name LIKE N'mdms[_]%'
             ORDER BY m.name, r.name
            """);
        Assert.Equal([new Membership("mdms_app", "mdm_app"), new Membership("mdms_hes", "hes_writer"), new Membership("mdms_report", "mdm_reader")], members);
    }

    [Fact]
    public async Task Hes_login_cannot_read_mdm_or_delete_landing_rows()
    {
        await using var s = await SqlServerFixture.OpenAsync(db.HesConnection);
        await AssertDenied(() => s.ScalarAsync<long>("SELECT COUNT_BIG(*) FROM mdm.device"));
        await AssertDenied(() => s.ExecuteAsync("DELETE FROM hes.read_batch WHERE batch_ref = N'none'"));
        await AssertDenied(() => s.ExecuteAsync("INSERT INTO mdm.interval_value (mc_id) VALUES (-1)"));
    }

    [Fact]
    public async Task Reporting_login_sees_masked_personal_data_only()
    {
        await using (var admin = await SqlServerFixture.OpenAsync(db.SetupConnection))
        {
            await admin.ExecuteAsync(
                "INSERT INTO mdm.account (account_no, customer_name, phone, email, created_by) VALUES (N'ACC-IT-1', N'Synthetic Customer', N'+20 100 000 0000', N'synthetic@example.invalid', N'it')");
        }

        await using var s = await SqlServerFixture.OpenAsync(db.ReportConnection);
        await AssertDenied(() => s.ScalarAsync<string>("SELECT customer_name FROM mdm.account WHERE account_no = N'ACC-IT-1'"));
        var row = await s.QuerySingleOrDefaultAsync<MaskedAccount>("SELECT account_no, customer_name, phone, email FROM mdm.v_account WHERE account_no = N'ACC-IT-1'");
        Assert.NotNull(row);
        Assert.Equal("ACC-IT-1", row.AccountNo);
        Assert.Null(row.CustomerName);
        Assert.Null(row.Phone);
        Assert.Null(row.Email);
        await AssertDenied(() => s.ScalarAsync<long>("SELECT COUNT_BIG(*) FROM hes.read_batch"));
        await AssertDenied(() => s.ExecuteAsync("UPDATE mdm.app_setting SET setting_value = N'UTC' WHERE setting_key = N'display.time_zone'"));
    }

    [Fact]
    public async Task App_login_cannot_delete_measurements_change_schema_version_or_create_tables()
    {
        await using var s = await SqlServerFixture.OpenAsync(db.AppConnection);
        await AssertDenied(() => s.ExecuteAsync("DELETE FROM mdm.interval_value WHERE mc_id = -1"));
        await AssertDenied(() => s.ExecuteAsync("UPDATE mdm.schema_version SET model_version = N'x'"));
        var ex = await Assert.ThrowsAsync<SqlException>(() => s.ExecuteAsync("CREATE TABLE mdm.rogue (id int)"));
        Assert.Equal(262, ex.Number); // CREATE TABLE permission denied
        Assert.Equal(MdmsModel.Version, await s.ScalarAsync<string>("SELECT model_version FROM mdm.schema_version"));
    }

    [Fact]
    public async Task Audit_log_is_append_only_and_takes_json_parameters()
    {
        await using var s = await SqlServerFixture.OpenAsync(db.AppConnection);
        await s.ExecuteAsync(
            "INSERT INTO mdm.audit_log (username, action, entity_type, chain_id, chain_seq, row_hash, after_data) VALUES (N'it', N'TEST', N'test', N'it-chain', 1, N'x', @after)",
            new { after = new SqlJson("""{"meter_no":"EM100001","values":[1.5,2]}""") });
        Assert.Equal("EM100001", await s.ScalarAsync<string>("SELECT JSON_VALUE(after_data, '$.meter_no') FROM mdm.audit_log WHERE chain_id = N'it-chain'"));
        var bad = await Assert.ThrowsAsync<SqlException>(() => s.ExecuteAsync(
            "INSERT INTO mdm.audit_log (username, action, entity_type, chain_id, chain_seq, row_hash, after_data) VALUES (N'it', N'TEST', N'test', N'it-chain', 2, N'x', @after)",
            new { after = new SqlJson("not json") }));
        Assert.Equal(CheckViolation, bad.Number);
        await AssertDenied(() => s.ExecuteAsync("UPDATE mdm.audit_log SET note = N'tamper' WHERE chain_id = N'it-chain'"));
        await AssertDenied(() => s.ExecuteAsync("DELETE FROM mdm.audit_log WHERE chain_id = N'it-chain'"));
    }

    private static async Task AssertDenied(Func<Task> action)
    {
        var ex = await Assert.ThrowsAsync<SqlException>(action);
        Assert.Equal(PermissionDenied, ex.Number);
    }

    private sealed record Membership(string MemberName, string RoleName);

    private sealed record MaskedAccount(string AccountNo, string? CustomerName, string? Phone, string? Email);
}
