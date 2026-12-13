using System.Data;
using System.Data.Common;

namespace Advansys.Data;

/// <summary>Entry point of the data layer: one provider module plus one connection string (one database identity).</summary>
public sealed class SqlDb
{
    private readonly string connectionString;

    /// <summary>Initializes a new instance of the <see cref="SqlDb"/> class.</summary>
    public SqlDb(IDbProviderModule module, string connectionString, int commandTimeoutSeconds = 60)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        this.Module = module;
        this.connectionString = connectionString;
        this.CommandTimeoutSeconds = commandTimeoutSeconds;
    }

    /// <summary>Gets the provider module.</summary>
    public IDbProviderModule Module { get; }

    /// <summary>Gets the dialect of the provider.</summary>
    public ISqlDialect Dialect => this.Module.Dialect;

    /// <summary>Gets the command timeout applied to every command.</summary>
    public int CommandTimeoutSeconds { get; }

    /// <summary>Opens a session (one open connection).</summary>
    public async Task<DbSession> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = this.Module.CreateConnection(this.connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return new DbSession(this.Module, connection, this.CommandTimeoutSeconds);
    }
}

/// <summary>An open connection with an optional transaction. Not thread-safe.</summary>
public sealed class DbSession : IAsyncDisposable
{
    private readonly IDbProviderModule module;
    private readonly int commandTimeoutSeconds;

    internal DbSession(IDbProviderModule module, DbConnection connection, int commandTimeoutSeconds)
    {
        this.module = module;
        this.Connection = connection;
        this.commandTimeoutSeconds = commandTimeoutSeconds;
    }

    /// <summary>Gets the open connection.</summary>
    public DbConnection Connection { get; }

    /// <summary>Gets the open transaction, if any.</summary>
    public DbTransaction? Transaction { get; private set; }

    /// <summary>Gets the dialect.</summary>
    public ISqlDialect Dialect => this.module.Dialect;

    /// <summary>Begins a transaction.</summary>
    public async Task BeginAsync(IsolationLevel isolation = IsolationLevel.ReadCommitted, CancellationToken cancellationToken = default)
    {
        if (this.Transaction is not null)
        {
            throw new InvalidOperationException("A transaction is already open in this session.");
        }

        this.Transaction = await this.Connection.BeginTransactionAsync(isolation, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Commits the open transaction.</summary>
    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        var tx = this.Transaction ?? throw new InvalidOperationException("No open transaction.");
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        await tx.DisposeAsync().ConfigureAwait(false);
        this.Transaction = null;
    }

    /// <summary>Rolls back the open transaction, if any.</summary>
    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        if (this.Transaction is { } tx)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            await tx.DisposeAsync().ConfigureAwait(false);
            this.Transaction = null;
        }
    }

    /// <summary>Executes a statement and returns the affected row count.</summary>
    public async Task<int> ExecuteAsync(string sql, object? parameters = null, CancellationToken cancellationToken = default)
    {
        await using var cmd = this.CreateCommand(sql, parameters);
        return await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Executes a raw provider script batch without parameter rewriting (used by schema installation).</summary>
    public async Task ExecuteRawAsync(string sql, CancellationToken cancellationToken = default)
    {
        await using var cmd = this.Connection.CreateCommand();
        cmd.Transaction = this.Transaction;
        cmd.CommandTimeout = this.commandTimeoutSeconds;
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs a query and maps each row.</summary>
    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? parameters = null, CancellationToken cancellationToken = default)
    {
        await using var cmd = this.CreateCommand(sql, parameters);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var list = new List<T>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(RowMapper.Map<T>(reader));
        }

        return list;
    }

    /// <summary>Runs a query and returns the first row or default.</summary>
    public async Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object? parameters = null, CancellationToken cancellationToken = default)
    {
        var rows = await this.QueryAsync<T>(sql, parameters, cancellationToken).ConfigureAwait(false);
        return rows.Count switch
        {
            0 => default,
            1 => rows[0],
            _ => throw new InvalidOperationException("Query returned more than one row."),
        };
    }

    /// <summary>Runs a query that returns one scalar value.</summary>
    public async Task<T?> ScalarAsync<T>(string sql, object? parameters = null, CancellationToken cancellationToken = default)
    {
        await using var cmd = this.CreateCommand(sql, parameters);
        var value = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (value is null or DBNull)
        {
            return default;
        }

        return (T?)RowMapper.Convert(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
    }

    /// <summary>Executes an INSERT and returns the database-generated id.</summary>
    public async Task<long> InsertReturningIdAsync(string insertSql, string idColumn, object? parameters = null, CancellationToken cancellationToken = default)
    {
        var sql = this.Dialect.InsertReturningId(insertSql, idColumn);
        if (this.Dialect.ReturnedIdParameter is not { } outName)
        {
            await using var cmd = this.CreateCommand(sql, parameters);
            var value = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return System.Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        // The id comes back through an output bind variable (Oracle RETURNING ... INTO).
        var values = new Dictionary<string, object?>(SqlParams.From(parameters), StringComparer.OrdinalIgnoreCase) { [outName] = null };
        await using var outCmd = this.CreateCommand(sql, values);
        var output = outCmd.Parameters.Cast<DbParameter>().Single(p => string.Equals(p.ParameterName, outName, StringComparison.OrdinalIgnoreCase));
        output.Direction = ParameterDirection.Output;
        output.DbType = DbType.Int64;
        await outCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return System.Convert.ToInt64(output.Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Atomically claims rows for this worker. See <see cref="ClaimSpec"/>.</summary>
    public Task<IReadOnlyList<T>> ClaimAsync<T>(ClaimSpec spec, string worker, DateTime nowUtc, int limit, object? filterParameters = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var values = new Dictionary<string, object?>(SqlParams.From(filterParameters), StringComparer.OrdinalIgnoreCase)
        {
            ["claim_limit"] = limit,
            ["claim_worker"] = worker,
            ["claim_now"] = nowUtc,
        };
        return this.QueryAsync<T>(this.Dialect.ClaimRows(spec), values, cancellationToken);
    }

    /// <summary>Loads rows in bulk through the provider module.</summary>
    public Task<long> BulkLoadAsync(BulkTable table, IEnumerable<object?[]> rows, CancellationToken cancellationToken = default)
        => this.module.BulkLoadAsync(this.Connection, this.Transaction, table, rows, cancellationToken);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (this.Transaction is not null)
        {
            await this.Transaction.DisposeAsync().ConfigureAwait(false);
            this.Transaction = null;
        }

        await this.Connection.DisposeAsync().ConfigureAwait(false);
    }

    private DbCommand CreateCommand(string sql, object? parameters)
    {
        var rewritten = SqlParameterRewriter.Rewrite(sql, SqlParams.From(parameters), this.Dialect);
        var cmd = this.Connection.CreateCommand();
        cmd.Transaction = this.Transaction;
        cmd.CommandTimeout = this.commandTimeoutSeconds;
        cmd.CommandText = rewritten.Sql;
        foreach (var (name, value) in rewritten.Parameters)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = this.Dialect.PositionalParameters ? string.Empty : name;
            p.Value = ToDbValue(value);
            if (value is TypedNull { DbType: { } dbType })
            {
                p.DbType = dbType;
            }

            this.module.PrepareParameter(p, value);
            cmd.Parameters.Add(p);
        }

        this.module.PrepareCommand(cmd);
        return cmd;
    }

    private static object ToDbValue(object? value) => value switch
    {
        null => DBNull.Value,
        TypedNull => DBNull.Value,
        DateTime { Kind: DateTimeKind.Local } dt => dt.ToUniversalTime(),
        DateTime { Kind: DateTimeKind.Unspecified } dt => DateTime.SpecifyKind(dt, DateTimeKind.Utc),
        Enum e => e.ToString(),
        SqlJson j => j.Json,
        _ => value,
    };
}
