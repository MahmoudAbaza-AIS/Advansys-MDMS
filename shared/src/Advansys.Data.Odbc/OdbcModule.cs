using System.Data.Common;
using System.Data.Odbc;
using System.Text;

namespace Advansys.Data.Odbc;

/// <summary>
/// Generic ODBC provider module (System.Data.Odbc). SQL fragments come from the target database's dialect; bulk loads
/// fall back to multi-row INSERT statements with positional parameters (ODBC has no portable bulk API).
/// Supported only for driver/database pairs that have been tested and documented (see docs/project/evidence/data-providers.md).
/// </summary>
public sealed class OdbcModule : IDbProviderModule
{
    /// <summary>Upper bound of parameters per statement (SQL Server allows 2100; most drivers allow more).</summary>
    public const int MaxParametersPerStatement = 400;

    /// <summary>Upper bound of rows per multi-row INSERT (SQL Server's table value constructor limit).</summary>
    public const int MaxRowsPerStatement = 1000;

    private readonly OdbcDialect dialect;

    /// <summary>Initializes a new instance of the <see cref="OdbcModule"/> class.</summary>
    /// <param name="target">Dialect of the database the ODBC driver connects to (for example PostgreSqlDialect.Instance).</param>
    public OdbcModule(ISqlDialect target) => this.dialect = new OdbcDialect(target);

    /// <inheritdoc/>
    public DbProviderKind Kind => DbProviderKind.Odbc;

    /// <inheritdoc/>
    public ISqlDialect Dialect => this.dialect;

    /// <summary>Gets the dialect of the database behind the driver.</summary>
    public ISqlDialect Target => this.dialect.Target;

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString) => new OdbcConnection(connectionString);

    /// <inheritdoc/>
    public void PrepareParameter(DbParameter parameter, object? value)
    {
        if (parameter is OdbcParameter p)
        {
            Bind(p, value);
        }
    }

    /// <summary>Builds <c>INSERT INTO t (c1, c2) VALUES (?, ?), (?, ?) …</c> for <paramref name="rowCount"/> rows.</summary>
    public static string BuildMultiRowInsert(BulkTable table, int rowCount)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentOutOfRangeException.ThrowIfLessThan(rowCount, 1);
        string tuple = "(" + string.Join(", ", Enumerable.Repeat("?", table.Columns.Count)) + ")";
        var sb = new StringBuilder();
        sb.Append("INSERT INTO ").Append(table.Table).Append(" (")
          .Append(string.Join(", ", table.Columns.Select(c => c.Name))).Append(") VALUES ");
        for (int r = 0; r < rowCount; r++)
        {
            sb.Append(r == 0 ? string.Empty : ", ").Append(tuple);
        }

        return sb.ToString();
    }

    /// <summary>Rows per statement for a table: bounded by the parameter and row limits.</summary>
    public static int RowsPerStatement(BulkTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return Math.Clamp(MaxParametersPerStatement / Math.Max(1, table.Columns.Count), 1, MaxRowsPerStatement);
    }

    /// <inheritdoc/>
    public async Task<long> BulkLoadAsync(
        DbConnection connection,
        DbTransaction? transaction,
        BulkTable table,
        IEnumerable<object?[]> rows,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(rows);
        int perStatement = RowsPerStatement(table);
        var chunk = new List<object?[]>(perStatement);
        long count = 0;
        foreach (var row in rows)
        {
            if (row.Length != table.Columns.Count)
            {
                throw new ArgumentException($"Row has {row.Length} values; {table.Table} load expects {table.Columns.Count}.", nameof(rows));
            }

            chunk.Add(row);
            if (chunk.Count == perStatement)
            {
                count += await InsertChunkAsync(connection, transaction, table, chunk, cancellationToken).ConfigureAwait(false);
                chunk.Clear();
            }
        }

        if (chunk.Count > 0)
        {
            count += await InsertChunkAsync(connection, transaction, table, chunk, cancellationToken).ConfigureAwait(false);
        }

        return count;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> SplitScript(string script) => this.Target.Kind switch
    {
        DbProviderKind.PostgreSql => ScriptSplitter.SplitOnMarker(script, "-- @@batch"),
        DbProviderKind.SqlServer => ScriptSplitter.SplitOnSeparatorLines(script, "GO"),
        DbProviderKind.Oracle => ScriptSplitter.SplitOnSeparatorLines(script, "/"),
        _ => throw new NotSupportedException($"No script convention for {this.Target.Kind}."),
    };

    private static async Task<int> InsertChunkAsync(DbConnection connection, DbTransaction? transaction, BulkTable table, List<object?[]> chunk, CancellationToken ct)
    {
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandTimeout = 0;
#pragma warning disable CA2100 // Text is built from the BulkTable definition (code), never from values; values are bound.
        cmd.CommandText = BuildMultiRowInsert(table, chunk.Count);
#pragma warning restore CA2100
        foreach (var row in chunk)
        {
            for (int i = 0; i < row.Length; i++)
            {
                var p = cmd.CreateParameter();
                p.Value = Normalise(row[i], table.Columns[i].Type);
                if (p is OdbcParameter op)
                {
                    Bind(op, row[i]);
                }

                cmd.Parameters.Add(p);
            }
        }

        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static object Normalise(object? value, BulkColumnType type) => (type, value) switch
    {
        (_, null) => DBNull.Value,
        (BulkColumnType.TimestampUtc, DateTime { Kind: DateTimeKind.Local } d) => d.ToUniversalTime(),
        (BulkColumnType.TimestampUtc, DateTimeOffset o) => o.UtcDateTime,
        (_, SqlJson j) => j.Json,
        _ => value,
    };

    // ODBC infers types from values but knows nothing of DateOnly and binds decimals with scale 0 unless told.
    private static void Bind(OdbcParameter p, object? value)
    {
        switch (value)
        {
            case DateOnly d:
                p.OdbcType = OdbcType.Date;
                p.Value = d.ToDateTime(TimeOnly.MinValue);
                break;
            case DateTime:
                p.OdbcType = OdbcType.DateTime;
                break;
            case decimal m:
                p.OdbcType = OdbcType.Decimal;
                p.Precision = 28;
                p.Scale = m.Scale;
                break;
        }
    }
}
