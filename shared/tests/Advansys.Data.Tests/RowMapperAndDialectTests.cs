using System.Data;
using Advansys.Data.PostgreSql;

namespace Advansys.Data.Tests;

public sealed class RowMapperAndDialectTests
{
    private sealed record BatchRow(long Id, string MeterNo, DateOnly ReadDate, DateTime ReceivedAtUtc, bool IsLate, string? ErrorText);

    [Fact]
    public void Maps_snake_case_columns_to_record_constructor()
    {
        var table = new DataTable();
        table.Columns.Add("id", typeof(int));                 // provider returns int; record wants long
        table.Columns.Add("meter_no", typeof(string));
        table.Columns.Add("read_date", typeof(DateTime));     // provider returns DateTime; record wants DateOnly
        table.Columns.Add("received_at_utc", typeof(DateTime));
        table.Columns.Add("is_late", typeof(short));          // Oracle-style NUMBER(1)
        table.Columns.Add("error_text", typeof(string));
        table.Rows.Add(7, "EM100001", new DateTime(2026, 12, 10), new DateTime(2026, 12, 10, 1, 0, 0, DateTimeKind.Unspecified), (short)1, DBNull.Value);

        using var reader = table.CreateDataReader();
        Assert.True(reader.Read());
        var row = RowMapper.Map<BatchRow>(reader);

        Assert.Equal(7L, row.Id);
        Assert.Equal("EM100001", row.MeterNo);
        Assert.Equal(new DateOnly(2026, 12, 10), row.ReadDate);
        Assert.Equal(DateTimeKind.Utc, row.ReceivedAtUtc.Kind);
        Assert.True(row.IsLate);
        Assert.Null(row.ErrorText);
    }

    [Fact]
    public void Null_into_non_nullable_value_type_is_an_error()
    {
        Assert.Throws<InvalidCastException>(() => RowMapper.Convert(DBNull.Value, typeof(long)));
        Assert.Null(RowMapper.Convert(DBNull.Value, typeof(long?)));
    }

    [Fact]
    public void Postgres_claim_uses_skip_locked_and_stamps_the_worker()
    {
        var sql = PostgreSqlDialect.Instance.ClaimRows(new ClaimSpec(
            "hes.read_batch", ["id", "read_date"], "status = 'NEW'", "received_at_utc, id", "PICKED", ["id", "read_date", "batch_ref"]));
        Assert.Contains("FOR UPDATE SKIP LOCKED", sql, StringComparison.Ordinal);
        Assert.Contains("WHERE (id, read_date) IN (", sql, StringComparison.Ordinal);
        Assert.Contains("picked_by = @claim_worker", sql, StringComparison.Ordinal);
        Assert.Contains("attempt_count = attempt_count + 1", sql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @claim_limit", sql, StringComparison.Ordinal);
        Assert.EndsWith("RETURNING id, read_date, batch_ref", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Postgres_paging_and_returning()
    {
        Assert.Equal("SELECT 1 ORDER BY 1 LIMIT @take OFFSET @skip", PostgreSqlDialect.Instance.Page("SELECT 1 ORDER BY 1", "skip", "take"));
        Assert.Equal("INSERT INTO t (a) VALUES (@a) RETURNING id", PostgreSqlDialect.Instance.InsertReturningId("INSERT INTO t (a) VALUES (@a)", "id"));
    }

    [Fact]
    public void Script_splitter_drops_comment_only_batches()
    {
        var batches = new PostgreSqlModule().SplitScript("-- header\n-- more\n\nCREATE SCHEMA hes;\n-- @@batch\n\n-- only a comment\n-- @@batch\nCREATE SCHEMA mdm;\n-- @@batch\n");
        Assert.Equal(2, batches.Count);
        Assert.EndsWith("CREATE SCHEMA hes;", batches[0], StringComparison.Ordinal);
        Assert.Equal("CREATE SCHEMA mdm;", batches[1]);
    }
}
