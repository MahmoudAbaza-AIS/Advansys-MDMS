using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Advansys.Data.Oracle;

/// <summary>
/// Oracle provider module that ships no Oracle binary. Connections come from an ADO.NET provider factory the deploying
/// site registers at start-up, for example
/// <c>DbProviderFactories.RegisterFactory("Oracle.ManagedDataAccess.Client", OracleClientFactory.Instance)</c>.
/// Bulk loads use multi-row <c>INSERT ALL</c>; array binding (the fast path) needs provider-specific types of the
/// proprietary driver and is intentionally not used.
/// Runtime status: BLOCKED (no open-source Oracle driver or database is available to this repository).
/// </summary>
public sealed partial class OracleModule : IDbProviderModule
{
    /// <summary>Invariant name under which the site registers the Oracle ADO.NET provider factory.</summary>
    public const string DefaultProviderInvariantName = "Oracle.ManagedDataAccess.Client";

    /// <summary>Oracle refuses an INSERT ALL with more than 999 target columns in total.</summary>
    public const int MaxInsertAllColumns = 999;

    private static readonly ConcurrentDictionary<Type, PropertyInfo?> BindByNameProperties = new();

    /// <summary>Initializes a new instance of the <see cref="OracleModule"/> class.</summary>
    /// <param name="providerInvariantName">Invariant name of the registered provider factory.</param>
    public OracleModule(string providerInvariantName = DefaultProviderInvariantName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerInvariantName);
        this.ProviderInvariantName = providerInvariantName;
    }

    /// <summary>Gets the provider factory invariant name used to create connections.</summary>
    public string ProviderInvariantName { get; }

    /// <inheritdoc/>
    public DbProviderKind Kind => DbProviderKind.Oracle;

    /// <inheritdoc/>
    public ISqlDialect Dialect => OracleDialect.Instance;

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString)
    {
        if (!DbProviderFactories.TryGetFactory(this.ProviderInvariantName, out var factory))
        {
            throw new InvalidOperationException(
                $"No ADO.NET provider factory is registered as '{this.ProviderInvariantName}'. This repository ships no Oracle driver; " +
                "the deploying site must register its licensed Oracle provider with DbProviderFactories.RegisterFactory at start-up.");
        }

        var connection = factory.CreateConnection() ?? throw new InvalidOperationException($"{this.ProviderInvariantName} returned no connection.");
        connection.ConnectionString = connectionString;
        return connection;
    }

    /// <inheritdoc/>
    /// <remarks>Oracle providers bind by position unless told otherwise; SQL written with repeated <c>@name</c>
    /// parameters needs bind-by-name. Set through reflection because no provider type is referenced.</remarks>
    public void PrepareCommand(DbCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var property = BindByNameProperties.GetOrAdd(command.GetType(), t =>
        {
            var p = t.GetProperty("BindByName", BindingFlags.Public | BindingFlags.Instance);
            return p is { CanWrite: true } && p.PropertyType == typeof(bool) ? p : null;
        });
        property?.SetValue(command, true);
    }

    /// <inheritdoc/>
    public void PrepareParameter(DbParameter parameter, object? value)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        Bind(parameter, value);
    }

    /// <summary>Builds <c>INSERT ALL INTO t (…) VALUES (@b0, …) … SELECT 1 FROM DUAL</c> for <paramref name="rowCount"/> rows.
    /// Parameters are named <c>b0</c>, <c>b1</c>, … in row-major order (written with <c>@</c>, the portable marker).</summary>
    public static string BuildInsertAll(BulkTable table, int rowCount)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentOutOfRangeException.ThrowIfLessThan(rowCount, 1);
        string columns = string.Join(", ", table.Columns.Select(c => c.Name));
        var sb = new StringBuilder("INSERT ALL");
        int n = 0;
        for (int r = 0; r < rowCount; r++)
        {
            sb.Append("\n  INTO ").Append(table.Table).Append(" (").Append(columns).Append(") VALUES (");
            for (int c = 0; c < table.Columns.Count; c++)
            {
                sb.Append(c == 0 ? string.Empty : ", ").Append("@b").Append(n++);
            }

            sb.Append(')');
        }

        return sb.Append("\nSELECT 1 FROM DUAL").ToString();
    }

    /// <summary>Rows per INSERT ALL statement for a table (bounded by Oracle's 999-column limit).</summary>
    public static int RowsPerStatement(BulkTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return Math.Max(1, MaxInsertAllColumns / Math.Max(1, table.Columns.Count));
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
                await this.InsertChunkAsync(connection, transaction, table, chunk, cancellationToken).ConfigureAwait(false);
                count += chunk.Count;
                chunk.Clear();
            }
        }

        if (chunk.Count > 0)
        {
            await this.InsertChunkAsync(connection, transaction, table, chunk, cancellationToken).ConfigureAwait(false);
            count += chunk.Count;
        }

        return count;
    }

    /// <inheritdoc/>
    /// <remarks>Splits on lines holding only <c>/</c> (SQL*Plus convention). A trailing <c>;</c> is removed from plain
    /// SQL statements, which drivers reject, and kept on PL/SQL blocks, where it is part of the syntax.</remarks>
    public IReadOnlyList<string> SplitScript(string script)
        => ScriptSplitter.SplitOnSeparatorLines(script, "/").Select(b => IsPlSql(b) ? b : b.TrimEnd().TrimEnd(';').TrimEnd()).ToList();

    /// <summary>Returns whether a batch is a PL/SQL block or stored-code definition.</summary>
    public static bool IsPlSql(string batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var code = string.Join('\n', batch.Split('\n').Where(l => !l.TrimStart().StartsWith("--", StringComparison.Ordinal)));
        return PlSqlHead().IsMatch(code);
    }

    private async Task InsertChunkAsync(DbConnection connection, DbTransaction? transaction, BulkTable table, List<object?[]> chunk, CancellationToken ct)
    {
        var sql = SqlParameterRewriter.Rewrite(BuildInsertAll(table, chunk.Count), NamedValues(chunk), OracleDialect.Instance);
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandTimeout = 0;
#pragma warning disable CA2100 // Text is built from the BulkTable definition (code), never from values; values are bound.
        cmd.CommandText = sql.Sql;
#pragma warning restore CA2100
        foreach (var (name, value) in sql.Parameters)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value ?? DBNull.Value;
            Bind(p, value);
            cmd.Parameters.Add(p);
        }

        this.PrepareCommand(cmd);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static Dictionary<string, object?> NamedValues(List<object?[]> chunk)
    {
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        int n = 0;
        foreach (var row in chunk)
        {
            foreach (var v in row)
            {
                values["b" + n++.ToString(System.Globalization.CultureInfo.InvariantCulture)] = v;
            }
        }

        return values;
    }

    // Provider-neutral type hints: DbType.Date for dates, DbType.DateTime2 (TIMESTAMP) for timestamps so fractional
    // seconds survive, NUMBER(1) for booleans.
    private static void Bind(DbParameter p, object? value)
    {
        switch (value)
        {
            case DateOnly d:
                p.DbType = DbType.Date;
                p.Value = d.ToDateTime(TimeOnly.MinValue);
                break;
            case DateTime dt:
                p.DbType = DbType.DateTime2;
                p.Value = dt.Kind == DateTimeKind.Local ? dt.ToUniversalTime() : dt;
                break;
            case DateTimeOffset o:
                p.DbType = DbType.DateTime2;
                p.Value = o.UtcDateTime;
                break;
            case bool b:
                p.DbType = DbType.Int16;
                p.Value = (short)(b ? 1 : 0);
                break;
            case SqlJson j:
                p.DbType = DbType.String;
                p.Value = j.Json;
                break;
        }
    }

    [GeneratedRegex(@"^\s*(DECLARE|BEGIN|CREATE\s+(OR\s+REPLACE\s+)?(EDITIONABLE\s+|NONEDITIONABLE\s+)?(PROCEDURE|FUNCTION|PACKAGE|TRIGGER|TYPE))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlSqlHead();
}
