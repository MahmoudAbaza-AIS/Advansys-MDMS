using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using Advansys.Data.Odbc;
using Advansys.Data.Oracle;
using Advansys.Data.PostgreSql;
using Advansys.Data.SqlServer;
using Microsoft.Data.SqlClient;

namespace Advansys.Data.Tests;

/// <summary>SQL text produced by the SQL Server, ODBC and Oracle modules (no database needed).</summary>
public sealed class ProviderDialectTests
{
    private static readonly ClaimSpec ReadBatchClaim = new(
        "hes.read_batch", ["id", "read_date"], "status = 'NEW' AND meter_no = @meter", "received_at_utc, id", "PICKED", ["id", "read_date", "batch_ref"]);

    private static readonly BulkTable IntervalRead = new("hes.interval_read",
    [
        new("batch_id", BulkColumnType.Int64),
        new("read_date", BulkColumnType.Date),
        new("value", BulkColumnType.Decimal),
    ]);

    // ---- SQL Server ----------------------------------------------------------------------------------------

    [Fact]
    public void SqlServer_paging_booleans_and_marker()
    {
        var d = SqlServerDialect.Instance;
        Assert.Equal("SELECT 1 ORDER BY 1 OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY", d.Page("SELECT 1 ORDER BY 1", "skip", "take"));
        Assert.Equal(("1", "0"), (d.BoolLiteral(true), d.BoolLiteral(false)));
        Assert.Equal('@', d.ParameterMarker);
        Assert.False(d.PositionalParameters);
        Assert.Null(((ISqlDialect)d).ReturnedIdParameter);
    }

    [Theory]
    [InlineData("INSERT INTO t (a, b) VALUES (@a, @b)", "INSERT INTO t (a, b) OUTPUT INSERTED.id VALUES (@a, @b)")]
    [InlineData("insert into hes.read_batch(a, [b)]) select @a, @b", "insert into hes.read_batch(a, [b)]) OUTPUT INSERTED.id select @a, @b")]
    [InlineData("INSERT INTO t\n  (a, f(x))\nVALUES (@a, 1)", "INSERT INTO t\n  (a, f(x)) OUTPUT INSERTED.id VALUES (@a, 1)")]
    [InlineData("INSERT INTO t DEFAULT VALUES", "INSERT INTO t OUTPUT INSERTED.id DEFAULT VALUES")]
    public void SqlServer_insert_returning_uses_output_inserted(string insert, string expected)
        => Assert.Equal(expected, SqlServerDialect.Instance.InsertReturningId(insert, "id"));

    [Fact]
    public void SqlServer_insert_returning_rejects_non_insert()
        => Assert.Throws<ArgumentException>(() => SqlServerDialect.Instance.InsertReturningId("UPDATE t SET a = 1", "id"));

    [Fact]
    public void SqlServer_claim_picks_candidates_with_readpast_and_updates_with_rowlock_readpast()
    {
        var sql = SqlServerDialect.Instance.ClaimRows(ReadBatchClaim);
        Assert.Contains("SELECT TOP (@claim_limit) id, read_date\n      FROM hes.read_batch WITH (READPAST)", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("UPDLOCK", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY received_at_utc, id)", sql, StringComparison.Ordinal);
        Assert.Contains("SET status = N'PICKED'", sql, StringComparison.Ordinal);
        Assert.Contains("picked_by = @claim_worker", sql, StringComparison.Ordinal);
        Assert.Contains("picked_at_utc = @claim_now", sql, StringComparison.Ordinal);
        Assert.Contains("attempt_count = attempt_count + 1", sql, StringComparison.Ordinal);
        Assert.Contains("OUTPUT inserted.id, inserted.read_date, inserted.batch_ref", sql, StringComparison.Ordinal);
        Assert.Contains("FROM hes.read_batch AS target WITH (ROWLOCK, READPAST)", sql, StringComparison.Ordinal);
        Assert.Equal(2, sql.Split("WHERE status = 'NEW' AND meter_no = @meter").Length - 1); // filter re-checked under lock
        Assert.EndsWith("EXISTS (SELECT 1 FROM candidate c WHERE c.id = target.id AND c.read_date = target.read_date);", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void SqlServer_script_splits_on_go_lines_only()
    {
        var batches = new SqlServerModule().SplitScript("-- header\nCREATE SCHEMA hes;\nGO\n-- only a comment\n  go  \nSELECT 'GO' AS x; -- GO\nGOTO_label:\nGO\n");
        Assert.Equal(2, batches.Count);
        Assert.EndsWith("CREATE SCHEMA hes;", batches[0], StringComparison.Ordinal);
        Assert.Equal("SELECT 'GO' AS x; -- GO\nGOTO_label:", batches[1]);
    }

    [Fact]
    public void SqlServer_binds_timestamps_as_datetime2_dates_as_date_and_json_as_nvarchar_max()
    {
        var module = new SqlServerModule();
        var ts = new SqlParameter { Value = DateTime.UtcNow };
        module.PrepareParameter(ts, ts.Value);
        Assert.Equal(SqlDbType.DateTime2, ts.SqlDbType);
        var date = new SqlParameter { Value = new DateOnly(2026, 12, 1) };
        module.PrepareParameter(date, date.Value);
        Assert.Equal(SqlDbType.Date, date.SqlDbType);
        var json = new SqlParameter { Value = "{}" };
        module.PrepareParameter(json, new SqlJson("{}"));
        Assert.Equal((SqlDbType.NVarChar, -1), (json.SqlDbType, json.Size));
    }

    // ---- ODBC ----------------------------------------------------------------------------------------------

    [Fact]
    public void Odbc_delegates_fragments_to_the_target_and_binds_by_position()
    {
        var d = new OdbcModule(PostgreSqlDialect.Instance).Dialect;
        Assert.Equal(DbProviderKind.Odbc, d.Kind);
        Assert.True(d.PositionalParameters);
        var paged = SqlParameterRewriter.Rewrite(
            d.Page("SELECT id FROM t WHERE m = @m ORDER BY id", "skip", "take"),
            new Dictionary<string, object?> { ["m"] = "EM1", ["skip"] = 10, ["take"] = 5 },
            d);
        Assert.Equal("SELECT id FROM t WHERE m = ? ORDER BY id LIMIT ? OFFSET ?", paged.Sql);
        Assert.Equal(["m", "take", "skip"], paged.Parameters.Select(p => p.Key));
    }

    [Fact]
    public void Odbc_claim_on_postgresql_binds_every_occurrence_in_order()
    {
        var d = new OdbcDialect(PostgreSqlDialect.Instance);
        var r = SqlParameterRewriter.Rewrite(
            d.ClaimRows(ReadBatchClaim),
            new Dictionary<string, object?> { ["meter"] = "EM1", ["claim_limit"] = 3, ["claim_worker"] = "w", ["claim_now"] = DateTime.UtcNow },
            d);
        Assert.DoesNotContain("@", r.Sql, StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE SKIP LOCKED", r.Sql, StringComparison.Ordinal);
        Assert.Equal(["claim_worker", "claim_now", "meter", "claim_limit"], r.Parameters.Select(p => p.Key));
        Assert.Equal(4, r.Sql.Count(c => c == '?'));
    }

    [Fact]
    public void Odbc_on_sql_server_uses_the_sql_server_fragments()
    {
        var d = new OdbcDialect(SqlServerDialect.Instance);
        Assert.Equal("1", d.BoolLiteral(true));
        Assert.Contains("OUTPUT INSERTED.id", d.InsertReturningId("INSERT INTO t (a) VALUES (@a)", "id"), StringComparison.Ordinal);
    }

    [Fact]
    public void Odbc_refuses_targets_it_cannot_drive()
    {
        Assert.Throws<ArgumentException>(() => new OdbcDialect(OracleDialect.Instance)); // ids come back through output binds
        Assert.Throws<ArgumentException>(() => new OdbcDialect(new OdbcDialect(PostgreSqlDialect.Instance)));
    }

    [Fact]
    public void Odbc_bulk_fallback_builds_multi_row_insert_within_limits()
    {
        Assert.Equal(
            "INSERT INTO hes.interval_read (batch_id, read_date, value) VALUES (?, ?, ?), (?, ?, ?)",
            OdbcModule.BuildMultiRowInsert(IntervalRead, 2));
        Assert.Equal(133, OdbcModule.RowsPerStatement(IntervalRead)); // 400 parameters / 3 columns (psqlODBC truncates type names in larger statements)
        Assert.Equal(400, OdbcModule.RowsPerStatement(new BulkTable("t", [new("a", BulkColumnType.Int32)])));
    }

    [Fact]
    public void Odbc_binds_dates_and_decimals_explicitly()
    {
        var module = new OdbcModule(PostgreSqlDialect.Instance);
        var date = new OdbcParameter { Value = new DateOnly(2026, 12, 1) };
        module.PrepareParameter(date, date.Value);
        Assert.Equal((OdbcType.Date, new DateTime(2026, 12, 1)), (date.OdbcType, (DateTime)date.Value));
        var dec = new OdbcParameter { Value = 0.2500m };
        module.PrepareParameter(dec, dec.Value);
        Assert.Equal((OdbcType.Decimal, (byte)4), (dec.OdbcType, dec.Scale));
    }

    [Fact]
    public void Odbc_splits_scripts_by_the_target_convention()
    {
        Assert.Equal(2, new OdbcModule(PostgreSqlDialect.Instance).SplitScript("SELECT 1;\n-- @@batch\nSELECT 2;").Count);
        Assert.Equal(2, new OdbcModule(SqlServerDialect.Instance).SplitScript("SELECT 1;\nGO\nSELECT 2;").Count);
    }

    // ---- Oracle --------------------------------------------------------------------------------------------

    [Fact]
    public void Oracle_rewrites_to_colon_binds_with_offset_fetch_paging()
    {
        var d = OracleDialect.Instance;
        var r = SqlParameterRewriter.Rewrite(
            d.Page("SELECT id FROM mdm.device WHERE meter_no = @m ORDER BY id", "skip", "take"),
            new Dictionary<string, object?> { ["m"] = "EM1", ["skip"] = 0, ["take"] = 50 },
            d);
        Assert.Equal("SELECT id FROM mdm.device WHERE meter_no = :m ORDER BY id OFFSET :skip ROWS FETCH NEXT :take ROWS ONLY", r.Sql);
        Assert.Equal(("1", "0"), (d.BoolLiteral(true), d.BoolLiteral(false)));
    }

    [Fact]
    public void Oracle_insert_returns_the_id_through_an_output_bind()
    {
        var d = OracleDialect.Instance;
        Assert.Equal("returned_id", d.ReturnedIdParameter);
        var r = SqlParameterRewriter.Rewrite(
            d.InsertReturningId("INSERT INTO hes.read_batch (batch_ref) VALUES (@r)", "id"),
            new Dictionary<string, object?> { ["r"] = "B1", ["returned_id"] = null },
            d);
        Assert.Equal("INSERT INTO hes.read_batch (batch_ref) VALUES (:r) RETURNING id INTO :returned_id", r.Sql);
    }

    [Fact]
    public void Oracle_claim_locks_with_skip_locked_then_updates_and_returns_an_implicit_result()
    {
        var sql = SqlParameterRewriter.Rewrite(
            OracleDialect.Instance.ClaimRows(ReadBatchClaim),
            new Dictionary<string, object?> { ["meter"] = "EM1", ["claim_limit"] = 3, ["claim_worker"] = "w", ["claim_now"] = DateTime.UtcNow },
            OracleDialect.Instance).Sql;
        Assert.Contains("WHERE status = 'NEW' AND meter_no = :meter", sql, StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE SKIP LOCKED;", sql, StringComparison.Ordinal);
        Assert.Contains("FETCH c_claim BULK COLLECT INTO v_rowids LIMIT :claim_limit;", sql, StringComparison.Ordinal);
        Assert.Contains("FORALL i IN 1 .. v_rowids.COUNT", sql, StringComparison.Ordinal);
        Assert.Contains("picked_by = :claim_worker", sql, StringComparison.Ordinal);
        Assert.Contains("picked_at_utc = CAST(:claim_now AS TIMESTAMP(3))", sql, StringComparison.Ordinal);
        Assert.Contains("attempt_count = attempt_count + 1", sql, StringComparison.Ordinal);
        Assert.Contains("SELECT id, read_date, batch_ref", sql, StringComparison.Ordinal);
        Assert.Contains("DBMS_SQL.RETURN_RESULT(v_result);", sql, StringComparison.Ordinal);
        Assert.StartsWith("DECLARE", sql, StringComparison.Ordinal);
        Assert.EndsWith("END;", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Oracle_splits_on_slash_lines_and_strips_semicolons_from_plain_sql_only()
    {
        var batches = new OracleModule().SplitScript("CREATE TABLE t (a NUMBER(1));\n/\n-- note\nBEGIN\n    NULL;\nEND;\n/\n-- only comment\n/\nCREATE OR REPLACE PROCEDURE p AS BEGIN NULL; END;\n/\n");
        Assert.Equal(["CREATE TABLE t (a NUMBER(1))", "-- note\nBEGIN\n    NULL;\nEND;", "CREATE OR REPLACE PROCEDURE p AS BEGIN NULL; END;"], batches);
    }

    [Fact]
    public void Oracle_generated_scripts_split_into_driver_ready_batches()
    {
        var folder = Path.Combine(RepoRootPath(), "database", "generated", "oracle");
        int total = 0;
        foreach (var file in Directory.GetFiles(folder, "0*.sql").Order(StringComparer.Ordinal))
        {
            foreach (var batch in new OracleModule().SplitScript(File.ReadAllText(file)))
            {
                total++;
                Assert.False(batch.EndsWith('/'), $"{Path.GetFileName(file)}: separator left in batch");
                if (!OracleModule.IsPlSql(batch))
                {
                    Assert.False(batch.EndsWith(';'), $"{Path.GetFileName(file)}: plain SQL ends with ';'");
                }
            }
        }

        Assert.True(total > 100, $"only {total} batches");
    }

    [Fact]
    public void Oracle_bulk_uses_insert_all_within_the_column_limit()
    {
        var r = SqlParameterRewriter.Rewrite(
            OracleModule.BuildInsertAll(IntervalRead, 2),
            Enumerable.Range(0, 6).ToDictionary(i => $"b{i}", i => (object?)i),
            OracleDialect.Instance);
        Assert.Equal(
            "INSERT ALL\n  INTO hes.interval_read (batch_id, read_date, value) VALUES (:b0, :b1, :b2)\n  INTO hes.interval_read (batch_id, read_date, value) VALUES (:b3, :b4, :b5)\nSELECT 1 FROM DUAL",
            r.Sql);
        Assert.Equal(333, OracleModule.RowsPerStatement(IntervalRead));
    }

    [Fact]
    public void Oracle_module_needs_a_site_registered_provider_factory()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new OracleModule("Advansys.Tests.NotRegistered").CreateConnection("Data Source=x"));
        Assert.Contains("ships no Oracle driver", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Oracle_module_turns_on_bind_by_name_and_maps_types_without_provider_types()
    {
        var module = new OracleModule();
        using var cmd = new FakeOracleCommand();
        module.PrepareCommand(cmd);
        Assert.True(cmd.BindByName);

        var flag = cmd.CreateParameter();
        module.PrepareParameter(flag, true);
        Assert.Equal((DbType.Int16, (object)(short)1), (flag.DbType, flag.Value));
        var ts = cmd.CreateParameter();
        module.PrepareParameter(ts, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(DbType.DateTime2, ts.DbType);
    }

    private static string RepoRootPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Advansys.Mdms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    /// <summary>Stands in for a provider command that has a BindByName switch (as ODP.NET's OracleCommand does).</summary>
    private sealed class FakeOracleCommand : DbCommand
    {
        public bool BindByName { get; set; }

        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string CommandText { get; set; } = string.Empty;

        public override int CommandTimeout { get; set; }

        public override CommandType CommandType { get; set; }

        public override bool DesignTimeVisible { get; set; }

        public override UpdateRowSource UpdatedRowSource { get; set; }

        protected override DbConnection? DbConnection { get; set; }

        protected override DbParameterCollection DbParameterCollection { get; } = new SqlCommand().Parameters;

        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel()
        {
        }

        public override int ExecuteNonQuery() => throw new NotSupportedException();

        public override object? ExecuteScalar() => throw new NotSupportedException();

        public override void Prepare()
        {
        }

        protected override DbParameter CreateDbParameter() => new SqlParameter();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    }
}
