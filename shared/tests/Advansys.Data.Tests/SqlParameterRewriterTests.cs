using Advansys.Data.PostgreSql;

namespace Advansys.Data.Tests;

public sealed class SqlParameterRewriterTests
{
    private static readonly ISqlDialect Pg = PostgreSqlDialect.Instance;

    [Fact]
    public void Named_parameters_are_kept_and_bound_once()
    {
        var r = SqlParameterRewriter.Rewrite(
            "SELECT * FROM mdm.device WHERE meter_no = @meter AND (serial_no = @meter OR id = @id)",
            new Dictionary<string, object?> { ["meter"] = "EM100001", ["id"] = 5L },
            Pg);
        Assert.Equal("SELECT * FROM mdm.device WHERE meter_no = @meter AND (serial_no = @meter OR id = @id)", r.Sql);
        Assert.Equal(["meter", "id"], r.Parameters.Select(p => p.Key));
    }

    [Fact]
    public void Literals_quoted_identifiers_comments_and_casts_are_not_parameters()
    {
        const string sql = "SELECT '@notparam', \"@col\", x::text -- @comment\n /* @block */ FROM t WHERE a = @a";
        var r = SqlParameterRewriter.Rewrite(sql, new Dictionary<string, object?> { ["a"] = 1 }, Pg);
        Assert.Equal(sql, r.Sql);
        Assert.Single(r.Parameters);
    }

    [Fact]
    public void Escaped_quote_inside_literal_does_not_end_it()
    {
        var r = SqlParameterRewriter.Rewrite("SELECT 'it''s @x' WHERE a = @a", new Dictionary<string, object?> { ["a"] = 1 }, Pg);
        Assert.Equal("SELECT 'it''s @x' WHERE a = @a", r.Sql);
    }

    [Fact]
    public void List_values_expand_for_in_clauses()
    {
        var r = SqlParameterRewriter.Rewrite("SELECT 1 WHERE id IN (@ids)", new Dictionary<string, object?> { ["ids"] = new[] { 1L, 2L, 3L } }, Pg);
        Assert.Equal("SELECT 1 WHERE id IN (@ids_0, @ids_1, @ids_2)", r.Sql);
        Assert.Equal([1L, 2L, 3L], r.Parameters.Select(p => (long)p.Value!));
    }

    [Fact]
    public void Empty_list_matches_nothing()
    {
        var r = SqlParameterRewriter.Rewrite("SELECT 1 WHERE id IN (@ids)", new Dictionary<string, object?> { ["ids"] = Array.Empty<long>() }, Pg);
        Assert.Equal("SELECT 1 WHERE id IN (NULL)", r.Sql);
        Assert.Empty(r.Parameters);
    }

    [Fact]
    public void Strings_are_scalars_not_lists()
    {
        var r = SqlParameterRewriter.Rewrite("SELECT @s", new Dictionary<string, object?> { ["s"] = "abc" }, Pg);
        Assert.Equal("SELECT @s", r.Sql);
    }

    [Fact]
    public void Missing_parameter_value_is_an_error()
    {
        var ex = Assert.Throws<ArgumentException>(() => SqlParameterRewriter.Rewrite("SELECT @missing", SqlParams.None, Pg));
        Assert.Contains("@missing", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Positional_dialect_binds_each_occurrence_in_order()
    {
        var r = SqlParameterRewriter.Rewrite("WHERE a = @a AND b = @b AND c = @a", new Dictionary<string, object?> { ["a"] = 1, ["b"] = 2 }, new PositionalDialect());
        Assert.Equal("WHERE a = ? AND b = ? AND c = ?", r.Sql);
        Assert.Equal([1, 2, 1], r.Parameters.Select(p => (int)p.Value!));
    }

    [Fact]
    public void Colon_prefix_dialect_rewrites_markers()
    {
        var r = SqlParameterRewriter.Rewrite("WHERE a = @a", new Dictionary<string, object?> { ["a"] = 1 }, new ColonDialect());
        Assert.Equal("WHERE a = :a", r.Sql);
    }

    [Fact]
    public void Sql_server_globals_are_not_parameters()
    {
        var r = SqlParameterRewriter.Rewrite("SELECT @@ROWCOUNT", SqlParams.None, Pg);
        Assert.Equal("SELECT @@ROWCOUNT", r.Sql);
    }

    [Fact]
    public void Anonymous_objects_supply_parameters()
    {
        var map = SqlParams.From(new { meter_no = "EM1", read_date = new DateOnly(2026, 12, 10) });
        Assert.Equal("EM1", map["meter_no"]);
        Assert.Equal(new DateOnly(2026, 12, 10), map["READ_DATE"]);
    }

    private sealed class PositionalDialect : ISqlDialect
    {
        public DbProviderKind Kind => DbProviderKind.Odbc;

        public char ParameterMarker => '?';

        public bool PositionalParameters => true;

        public string BoolLiteral(bool value) => value ? "1" : "0";

        public string ClaimRows(ClaimSpec spec) => throw new NotSupportedException();

        public string InsertReturningId(string insertSql, string idColumn) => throw new NotSupportedException();

        public string Page(string orderedSql, string offsetParameter, string limitParameter) => throw new NotSupportedException();
    }

    private sealed class ColonDialect : ISqlDialect
    {
        public DbProviderKind Kind => DbProviderKind.Oracle;

        public char ParameterMarker => ':';

        public bool PositionalParameters => false;

        public string BoolLiteral(bool value) => value ? "1" : "0";

        public string ClaimRows(ClaimSpec spec) => throw new NotSupportedException();

        public string InsertReturningId(string insertSql, string idColumn) => throw new NotSupportedException();

        public string Page(string orderedSql, string offsetParameter, string limitParameter) => throw new NotSupportedException();
    }
}
