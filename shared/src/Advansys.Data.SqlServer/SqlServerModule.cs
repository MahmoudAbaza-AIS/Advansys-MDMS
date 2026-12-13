using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace Advansys.Data.SqlServer;

/// <summary>SQL Server provider module (Microsoft.Data.SqlClient): connections, SqlBulkCopy loads, <c>GO</c> script splitting.</summary>
public sealed class SqlServerModule : IDbProviderModule
{
    /// <summary>Batch separator line written by the SQL generator (sqlcmd convention).</summary>
    public const string BatchSeparator = "GO";

    /// <summary>Rows buffered per SqlBulkCopy round.</summary>
    public const int BulkChunkRows = 50_000;

    /// <inheritdoc/>
    public DbProviderKind Kind => DbProviderKind.SqlServer;

    /// <inheritdoc/>
    public ISqlDialect Dialect => SqlServerDialect.Instance;

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString) => new SqlConnection(connectionString);

    /// <inheritdoc/>
    /// <remarks>Timestamps bind as <c>datetime2</c> (not the legacy <c>datetime</c> default) and dates as <c>date</c>,
    /// matching the generated column types so comparisons stay sargable and keep millisecond precision.</remarks>
    public void PrepareParameter(DbParameter parameter, object? value)
    {
        if (parameter is not SqlParameter sp)
        {
            return;
        }

        switch (value)
        {
            case DateTime:
                sp.SqlDbType = SqlDbType.DateTime2;
                break;
            case DateOnly:
                sp.SqlDbType = SqlDbType.Date;
                break;
            case SqlJson:
                sp.SqlDbType = SqlDbType.NVarChar;
                sp.Size = -1; // nvarchar(max); the generated schema stores JSON in nvarchar(max) with ISJSON checks
                break;
        }
    }

    /// <inheritdoc/>
    /// <remarks>Uses SqlBulkCopy with CHECK constraints enforced and explicit NULLs kept (same semantics as the
    /// PostgreSQL binary COPY path). Joins <paramref name="transaction"/> when given.</remarks>
    public async Task<long> BulkLoadAsync(
        DbConnection connection,
        DbTransaction? transaction,
        BulkTable table,
        IEnumerable<object?[]> rows,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(rows);
        var sql = connection as SqlConnection ?? throw new ArgumentException("SqlConnection required.", nameof(connection));
        var tx = transaction is null ? null : transaction as SqlTransaction ?? throw new ArgumentException("SqlTransaction required.", nameof(transaction));

        using var data = new DataTable { Locale = System.Globalization.CultureInfo.InvariantCulture };
        foreach (var c in table.Columns)
        {
            data.Columns.Add(c.Name, ClrType(c.Type));
        }

        using var copy = new SqlBulkCopy(sql, SqlBulkCopyOptions.CheckConstraints | SqlBulkCopyOptions.KeepNulls, tx)
        {
            DestinationTableName = table.Table,
            BulkCopyTimeout = 0,
        };
        foreach (var c in table.Columns)
        {
            copy.ColumnMappings.Add(c.Name, c.Name);
        }

        long count = 0;
        foreach (var row in rows)
        {
            if (row.Length != table.Columns.Count)
            {
                throw new ArgumentException($"Row has {row.Length} values; {table.Table} load expects {table.Columns.Count}.", nameof(rows));
            }

            var values = new object[row.Length];
            for (int i = 0; i < row.Length; i++)
            {
                values[i] = Normalise(row[i], table.Columns[i].Type);
            }

            data.Rows.Add(values);
            count++;
            if (data.Rows.Count >= BulkChunkRows)
            {
                await copy.WriteToServerAsync(data, cancellationToken).ConfigureAwait(false);
                data.Clear();
            }
        }

        if (data.Rows.Count > 0)
        {
            await copy.WriteToServerAsync(data, cancellationToken).ConfigureAwait(false);
        }

        return count;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> SplitScript(string script) => ScriptSplitter.SplitOnSeparatorLines(script, BatchSeparator);

    private static Type ClrType(BulkColumnType type) => type switch
    {
        BulkColumnType.Int64 => typeof(long),
        BulkColumnType.Int32 => typeof(int),
        BulkColumnType.Int16 => typeof(short),
        BulkColumnType.Decimal => typeof(decimal),
        BulkColumnType.Text => typeof(string),
        BulkColumnType.Date => typeof(DateTime),
        BulkColumnType.TimestampUtc => typeof(DateTime),
        BulkColumnType.Boolean => typeof(bool),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    private static object Normalise(object? value, BulkColumnType type) => (type, value) switch
    {
        (_, null) => DBNull.Value,
        (BulkColumnType.Date, DateOnly d) => d.ToDateTime(TimeOnly.MinValue),
        (BulkColumnType.Date, DateTime d) => d.Date,
        (BulkColumnType.TimestampUtc, DateTime { Kind: DateTimeKind.Local } d) => d.ToUniversalTime(),
        (BulkColumnType.TimestampUtc, DateTimeOffset o) => o.UtcDateTime,
        _ => value,
    };
}
