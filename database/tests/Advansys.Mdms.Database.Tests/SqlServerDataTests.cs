using Advansys.Data;

namespace Advansys.Mdms.Database.Tests;

/// <summary>Advansys.Data.SqlServer against SQL Server 2022 with the generated schema: ids, paging, claims, bulk copy.</summary>
[Collection(SqlServerGroup.Name)]
[Trait("Category", "Integration")]
[Trait("Provider", "SqlServer")]
public sealed class SqlServerDataTests(SqlServerFixture db)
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
    public async Task Insert_returning_id_gives_the_identity_value()
    {
        await using var s = await SqlServerFixture.OpenAsync(db.HesConnection);
        const string insert = "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES (@r, N'EM-IDS', @d, @r)";
        var first = await s.InsertReturningIdAsync(insert, "id", new { r = "IT-IDS-1", d = new DateOnly(2026, 12, 3) });
        var second = await s.InsertReturningIdAsync(insert, "id", new { r = "IT-IDS-2", d = new DateOnly(2026, 12, 3) });
        Assert.True(first > 0);
        Assert.True(second > first);
        Assert.Equal("IT-IDS-2", await s.ScalarAsync<string>("SELECT batch_ref FROM hes.read_batch WHERE id = @id", new { id = second }));
    }

    [Fact]
    public async Task Offset_fetch_paging_returns_the_requested_window()
    {
        await using var s = await SqlServerFixture.OpenAsync(db.HesConnection);
        for (int i = 0; i < 10; i++)
        {
            await s.ExecuteAsync(
                "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES (@r, N'EM-PAGE', @d, @r)",
                new { r = $"IT-PAGE-{i:D2}", d = new DateOnly(2026, 12, 4) });
        }

        var sql = s.Dialect.Page("SELECT batch_ref FROM hes.read_batch WHERE meter_no = @meter ORDER BY batch_ref", "skip", "take");
        var page = await s.QueryAsync<string>(sql, new { meter = "EM-PAGE", skip = 3, take = 4 });
        Assert.Equal(["IT-PAGE-03", "IT-PAGE-04", "IT-PAGE-05", "IT-PAGE-06"], page);
    }

    [Fact]
    public async Task Hes_login_bulk_copies_a_batch_into_the_right_partition()
    {
        var readDate = new DateOnly(2026, 12, 1);
        await using var s = await SqlServerFixture.OpenAsync(db.HesConnection);
        await s.BeginAsync();
        var batchId = await s.InsertReturningIdAsync(
            "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, channel_count, corr_id) VALUES (@ref, @meter, @d, 1, @corr)",
            "id",
            new { @ref = "IT-COPY-1", meter = "EM100001", d = readDate, corr = "corr-it-copy-1" });
        var start = new DateTime(2026, 11, 30, 22, 0, 0, DateTimeKind.Utc); // local midnight Cairo, winter
        var rows = Enumerable.Range(0, 96).Select(i => new object?[] { batchId, readDate, "E_AI", "kWh", (short)(i + 1), start.AddMinutes(15 * i), (short)15, 0.25m });
        Assert.Equal(96, await s.BulkLoadAsync(IntervalRead, rows));
        await s.CommitAsync();

        Assert.Equal(24m, await s.ScalarAsync<decimal>("SELECT SUM(value) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId }));
        Assert.Equal(start, await s.ScalarAsync<DateTime>("SELECT MIN(interval_start_utc) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId }));

        // RANGE RIGHT boundaries: the partition whose lower boundary is 2026-12-01 holds the rows.
        await using var admin = await SqlServerFixture.OpenAsync(db.SetupConnection);
        var partitions = await admin.QueryAsync<int>(
            "SELECT DISTINCT $PARTITION.pf_mdms_day_date(read_date) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId });
        var expected = await admin.ScalarAsync<int>(
            "SELECT v.boundary_id + 1 FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id WHERE f.name = N'pf_mdms_day_date' AND CAST(v.value AS date) = @d",
            new { d = readDate });
        Assert.Equal([expected], partitions);
        Assert.Equal(96L, await admin.ScalarAsync<long>(
            """
            SELECT p.rows FROM sys.partitions p
             WHERE p.object_id = OBJECT_ID(N'hes.interval_read') AND p.index_id IN (0, 1) AND p.partition_number = @n
            """,
            new { n = expected }));
    }

    [Fact]
    public async Task Bulk_copy_enforces_check_constraints_and_rolls_back_with_the_transaction()
    {
        await using var s = await SqlServerFixture.OpenAsync(db.HesConnection);
        await s.BeginAsync();
        var batchId = await s.InsertReturningIdAsync(
            "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES (N'IT-COPY-RB', N'EM-RB', @d, N'corr-rb')", "id", new { d = new DateOnly(2026, 12, 5) });
        var rows = Enumerable.Range(0, 10).Select(i => new object?[] { batchId, new DateOnly(2026, 12, 5), "E_AI", "kWh", (short)(i + 1), DateTime.UtcNow, (short)15, null });
        Assert.Equal(10, await s.BulkLoadAsync(IntervalRead, rows));
        await s.RollbackAsync();
        Assert.Equal(0L, await s.ScalarAsync<long>("SELECT COUNT_BIG(*) FROM hes.interval_read WHERE batch_id = @id", new { id = batchId }));
    }

    [Fact]
    public async Task Concurrent_workers_claim_disjoint_batches_with_readpast()
    {
        var readDate = new DateOnly(2026, 12, 2);
        await using (var hes = await SqlServerFixture.OpenAsync(db.HesConnection))
        {
            for (int i = 0; i < 30; i++)
            {
                await hes.ExecuteAsync(
                    "INSERT INTO hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES (@r, N'EM-CLAIM', @d, @r)",
                    new { r = $"IT-CLAIM-{i:D2}", d = readDate });
            }
        }

        var spec = new ClaimSpec("hes.read_batch", ["id", "read_date"], "status = N'NEW' AND meter_no = N'EM-CLAIM'", "received_at_utc, id", "PICKED", ["id", "batch_ref"]);
        await using var w1 = await SqlServerFixture.OpenAsync(db.AppConnection);
        await using var w2 = await SqlServerFixture.OpenAsync(db.AppConnection);
        await w1.BeginAsync();
        await w2.BeginAsync();

        // Worker 1 holds its locks (transaction open) while worker 2 claims: READPAST must not block or overlap.
        var first = await w1.ClaimAsync<Claimed>(spec, "worker-1", DateTime.UtcNow, 12);
        var second = await w2.ClaimAsync<Claimed>(spec, "worker-2", DateTime.UtcNow, 12).WaitAsync(TimeSpan.FromSeconds(10));
        await w1.CommitAsync();
        await w2.CommitAsync();

        Assert.Equal(12, first.Count);
        Assert.Equal(12, second.Count);
        Assert.Empty(first.Select(c => c.Id).Intersect(second.Select(c => c.Id)));

        await using var check = await SqlServerFixture.OpenAsync(db.AppConnection);
        var states = await check.QueryAsync<ClaimState>(
            "SELECT status, picked_by, COUNT_BIG(*) AS n, MAX(attempt_count) AS max_attempts FROM hes.read_batch WHERE meter_no = N'EM-CLAIM' GROUP BY status, picked_by ORDER BY status, picked_by");
        Assert.Equal(
            [new ClaimState("NEW", null, 6, 0), new ClaimState("PICKED", "worker-1", 12, 1), new ClaimState("PICKED", "worker-2", 12, 1)],
            states);

        // Oldest first: worker 1 took the 12 oldest rows.
        Assert.Equal(Enumerable.Range(0, 12).Select(i => $"IT-CLAIM-{i:D2}"), first.Select(c => c.BatchRef).Order(StringComparer.Ordinal));
    }

    private sealed record Claimed(long Id, string BatchRef);

    private sealed record ClaimState(string Status, string? PickedBy, long N, short MaxAttempts);
}
