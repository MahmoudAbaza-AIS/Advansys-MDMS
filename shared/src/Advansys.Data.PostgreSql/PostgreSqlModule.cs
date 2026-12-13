using System.Data.Common;
using Npgsql;
using NpgsqlTypes;

namespace Advansys.Data.PostgreSql;

/// <summary>PostgreSQL provider module (Npgsql): connections, binary COPY bulk loads, script splitting.</summary>
public sealed class PostgreSqlModule : IDbProviderModule
{
    /// <summary>Marker the SQL generator writes between batches. PostgreSQL can run a whole script, but
    /// splitting keeps error messages pointing at one batch.</summary>
    public const string BatchSeparator = "-- @@batch";

    /// <inheritdoc/>
    public DbProviderKind Kind => DbProviderKind.PostgreSql;

    /// <inheritdoc/>
    public ISqlDialect Dialect => PostgreSqlDialect.Instance;

    /// <inheritdoc/>
    public void PrepareParameter(System.Data.Common.DbParameter parameter, object? value)
    {
        if (value is SqlJson && parameter is NpgsqlParameter np)
        {
            np.NpgsqlDbType = NpgsqlDbType.Jsonb;
        }
    }

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString) => new NpgsqlConnection(connectionString);

    /// <inheritdoc/>
    public async Task<long> BulkLoadAsync(
        DbConnection connection,
        DbTransaction? transaction,
        BulkTable table,
        IEnumerable<object?[]> rows,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(rows);
        var npg = connection as NpgsqlConnection ?? throw new ArgumentException("Npgsql connection required.", nameof(connection));

        // Binary COPY joins the ambient transaction of the connection automatically.
        string columns = string.Join(", ", table.Columns.Select(c => c.Name));
        long count = 0;
        await using (var importer = await npg.BeginBinaryImportAsync($"COPY {table.Table} ({columns}) FROM STDIN (FORMAT BINARY)", cancellationToken).ConfigureAwait(false))
        {
            foreach (var row in rows)
            {
                if (row.Length != table.Columns.Count)
                {
                    throw new ArgumentException($"Row has {row.Length} values; {table.Table} load expects {table.Columns.Count}.", nameof(rows));
                }

                await importer.StartRowAsync(cancellationToken).ConfigureAwait(false);
                for (int i = 0; i < row.Length; i++)
                {
                    var value = row[i];
                    if (value is null or DBNull)
                    {
                        await importer.WriteNullAsync(cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        await importer.WriteAsync(Normalise(value, table.Columns[i].Type), ToNpgsql(table.Columns[i].Type), cancellationToken).ConfigureAwait(false);
                    }
                }

                count++;
            }

            await importer.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }

        return count;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> SplitScript(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        return script
            .Split(BatchSeparator, StringSplitOptions.None)
            .Select(b => b.Trim())
            .Where(b => b.Length > 0 && b.Split('\n').Any(l => !l.TrimStart().StartsWith("--", StringComparison.Ordinal) && l.Trim().Length > 0))
            .ToList();
    }

    private static object Normalise(object value, BulkColumnType type) => (type, value) switch
    {
        (BulkColumnType.TimestampUtc, DateTime { Kind: DateTimeKind.Unspecified } d) => DateTime.SpecifyKind(d, DateTimeKind.Utc),
        (BulkColumnType.TimestampUtc, DateTime { Kind: DateTimeKind.Local } d) => d.ToUniversalTime(),
        (BulkColumnType.TimestampUtc, DateTimeOffset o) => o.UtcDateTime,
        (BulkColumnType.Date, DateTime d) => DateOnly.FromDateTime(d),
        _ => value,
    };

    private static NpgsqlDbType ToNpgsql(BulkColumnType type) => type switch
    {
        BulkColumnType.Int64 => NpgsqlDbType.Bigint,
        BulkColumnType.Int32 => NpgsqlDbType.Integer,
        BulkColumnType.Int16 => NpgsqlDbType.Smallint,
        BulkColumnType.Decimal => NpgsqlDbType.Numeric,
        BulkColumnType.Text => NpgsqlDbType.Varchar,
        BulkColumnType.Date => NpgsqlDbType.Date,
        BulkColumnType.TimestampUtc => NpgsqlDbType.TimestampTz,
        BulkColumnType.Boolean => NpgsqlDbType.Boolean,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}
