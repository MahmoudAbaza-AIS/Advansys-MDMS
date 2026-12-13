using System.Data.Odbc;
using Advansys.Data.PostgreSql;

namespace Advansys.Data.Odbc.Tests;

/// <summary>
/// Advansys.Data.Odbc through psqlODBC against PostgreSQL 16 with the generated MDMS schema (installed by dbtool init,
/// install range 2026-11-25..2026-12-15). Connection strings come from the environment; without them every test is
/// skipped. Run: shared/tests/odbc/run-odbc-tests.sh (everything inside Docker).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Provider", "Odbc")]
public sealed class OdbcPostgreSqlTests
{
    private static readonly string? AppConnection = Environment.GetEnvironmentVariable("MDMS_ODBC_APP_CONNECTION");
    private static readonly string? HesConnection = Environment.GetEnvironmentVariable("MDMS_ODBC_HES_CONNECTION");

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
    public async Task Reports_driver_and_server()
    {
        await using var s = await OpenAsync(AppConnection);
        var odbc = (OdbcConnection)s.Connection;
        var server = await s.ScalarAsync<string>("SELECT version()");
        var tz = await s.ScalarAsync<string>("SELECT current_setting('TimeZone')");
        var report = $"ODBC driver: {odbc.Driver}\nserver version (SQLGetInfo): {odbc.ServerVersion}\nversion(): {server}\nTimeZone: {tz}\n";
        TestContext.Current.SendDiagnosticMessage(report);
        if (Environment.GetEnvironmentVariable("MDMS_ODBC_REPORT") is { Length: > 0 } path)
        {
            await File.WriteAllTextAsync(path, report, TestContext.Current.CancellationToken);
        }

        Assert.StartsWith("psqlodbc", odbc.Driver, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("PostgreSQL 16", server, StringComparison.Ordinal);
        Assert.Equal("UTC", tz);
    }

    [Fact]
    public async Task Insert_returning_id_and_typed_parameters_round_trip()
    {
        await using var s = await OpenAsync(HesConnection);
        const string insert = "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, sent_at_utc, is_late, corr_id) VALUES (@r, 'EM-ODBC-IDS', @d, @sent, @late, @r)";
        var sent = new DateTime(2026, 12, 3, 21, 59, 30, 123, DateTimeKind.Utc);
        var first = await s.InsertReturningIdAsync(insert, "id", new { r = "ODBC-IDS-1", d = new DateOnly(2026, 12, 3), sent, late = true });
        var second = await s.InsertReturningIdAsync(insert, "id", new { r = "ODBC-IDS-2", d = new DateOnly(2026, 12, 3), sent, late = false });
        Assert.True(second > first && first > 0);

        var row = await s.QuerySingleOrDefaultAsync<BatchRow>(
            "SELECT id, batch_ref, read_date, sent_at_utc, is_late FROM hes.read_batch WHERE id = @id", new { id = first });
        Assert.NotNull(row);
        Assert.Equal(("ODBC-IDS-1", new DateOnly(2026, 12, 3), sent, true), (row.BatchRef, row.ReadDate, row.SentAtUtc, row.IsLate));
    }

    [Fact]
    public async Task Paging_with_positional_parameters_returns_the_requested_window()
    {
        await using var s = await OpenAsync(HesConnection);
        for (int i = 0; i < 10; i++)
        {
            await s.ExecuteAsync(
                "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES (@r, 'EM-ODBC-PAGE', @d, @r)",
                new { r = $"ODBC-PAGE-{i:D2}", d = new DateOnly(2026, 12, 4) });
        }

        var sql = s.Dialect.Page("SELECT batch_ref FROM hes.read_batch WHERE meter_no = @meter AND batch_ref IN (@refs) ORDER BY batch_ref", "skip", "take");
        var refs = Enumerable.Range(0, 10).Select(i => $"ODBC-PAGE-{i:D2}").ToArray();
        var page = await s.QueryAsync<string>(sql, new { meter = "EM-ODBC-PAGE", refs, skip = 3, take = 4 });
        Assert.Equal(["ODBC-PAGE-03", "ODBC-PAGE-04", "ODBC-PAGE-05", "ODBC-PAGE-06"], page);
    }

    [Fact]
    public async Task Bulk_fallback_lands_rows_in_the_right_partition_across_several_statements()
    {
        var readDate = new DateOnly(2026, 12, 1);
        await using var s = await OpenAsync(HesConnection);
        await s.BeginAsync();
        var batchId = await s.InsertReturningIdAsync(
            "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, channel_count, corr_id) VALUES ('ODBC-COPY-1', 'EM-ODBC', @d, 1, 'corr-odbc-copy-1')",
            "id",
            new { d = readDate });
        var start = new DateTime(2026, 11, 30, 22, 0, 0, DateTimeKind.Utc);
        const int rows = 600; // 50 rows per statement for 8 columns: twelve INSERT statements
        var data = Enumerable.Range(0, rows).Select(i => new object?[] { batchId, readDate, "E_AI", "kWh", (short)(i + 1), start.AddMinutes(15 * (i % 96)), (short)15, 0.25m });
        Assert.Equal(rows, await s.BulkLoadAsync(IntervalRead, data));
        await s.CommitAsync();

        var partitions = await s.QueryAsync<string>("SELECT DISTINCT CAST(tableoid::regclass AS text) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId });
        Assert.Equal(["hes.interval_read_p20261201"], partitions);
        Assert.Equal(150m, await s.ScalarAsync<decimal>("SELECT sum(value) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId }));
        Assert.Equal(start, await s.ScalarAsync<DateTime>("SELECT min(interval_start_utc) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId }));
    }

    [Fact]
    public async Task Concurrent_workers_claim_disjoint_batches_with_skip_locked()
    {
        var readDate = new DateOnly(2026, 12, 2);
        await using (var hes = await OpenAsync(HesConnection))
        {
            for (int i = 0; i < 30; i++)
            {
                await hes.ExecuteAsync(
                    "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES (@r, 'EM-ODBC-CLAIM', @d, @r)",
                    new { r = $"ODBC-CLAIM-{i:D2}", d = readDate });
            }
        }

        var spec = new ClaimSpec("hes.read_batch", ["id", "read_date"], "status = 'NEW' AND meter_no = @meter", "received_at_utc, id", "PICKED", ["id", "batch_ref"]);
        await using var w1 = await OpenAsync(AppConnection);
        await using var w2 = await OpenAsync(AppConnection);
        await w1.BeginAsync();
        await w2.BeginAsync();
        var first = await w1.ClaimAsync<Claimed>(spec, "odbc-worker-1", DateTime.UtcNow, 12, new { meter = "EM-ODBC-CLAIM" });
        var second = await w2.ClaimAsync<Claimed>(spec, "odbc-worker-2", DateTime.UtcNow, 12, new { meter = "EM-ODBC-CLAIM" }).WaitAsync(TimeSpan.FromSeconds(10));
        await w1.CommitAsync();
        await w2.CommitAsync();

        Assert.Equal(12, first.Count);
        Assert.Equal(12, second.Count);
        Assert.Empty(first.Select(c => c.Id).Intersect(second.Select(c => c.Id)));

        await using var check = await OpenAsync(AppConnection);
        var states = await check.QueryAsync<ClaimState>(
            "SELECT status, picked_by, count(*) AS n, max(attempt_count) AS max_attempts FROM hes.read_batch WHERE meter_no = 'EM-ODBC-CLAIM' GROUP BY status, picked_by ORDER BY status, picked_by");
        Assert.Equal(
            [new ClaimState("NEW", null, 6, 0), new ClaimState("PICKED", "odbc-worker-1", 12, 1), new ClaimState("PICKED", "odbc-worker-2", 12, 1)],
            states);
    }

    [Fact]
    public async Task Json_parameter_lands_in_a_jsonb_column()
    {
        await using var s = await OpenAsync(AppConnection);
        await s.ExecuteAsync(
            "INSERT INTO mdm.audit_log (username, action, entity_type, chain_id, chain_seq, row_hash, after_data) VALUES ('odbc', 'TEST', 'test', 'odbc-chain', 1, 'x', CAST(@after AS jsonb))",
            new { after = new SqlJson("""{"meter_no":"EM100001"}""") });
        Assert.Equal("EM100001", await s.ScalarAsync<string>("SELECT after_data->>'meter_no' FROM mdm.audit_log WHERE chain_id = 'odbc-chain'"));
    }

    private static async Task<DbSession> OpenAsync(string? connectionString)
    {
        Assert.SkipWhen(string.IsNullOrEmpty(connectionString), "MDMS_ODBC_*_CONNECTION not set; run shared/tests/odbc/run-odbc-tests.sh.");
        return await new SqlDb(new OdbcModule(PostgreSqlDialect.Instance), connectionString!).OpenAsync();
    }

    private sealed record BatchRow(long Id, string BatchRef, DateOnly ReadDate, DateTime SentAtUtc, bool IsLate);

    private sealed record Claimed(long Id, string BatchRef);

    private sealed record ClaimState(string Status, string? PickedBy, long N, short MaxAttempts);
}
