using Advansys.Data;
using Advansys.Data.Odbc;
using Advansys.Data.Oracle;
using Advansys.Data.PostgreSql;
using Advansys.Data.SqlServer;
using Advansys.Mdms.Application.Common;
using Microsoft.Extensions.Configuration;

namespace Advansys.Mdms.Infrastructure.Data;

/// <summary>Database settings (section <c>Mdms:Database</c>).</summary>
public sealed class DatabaseOptions
{
    /// <summary>Gets or sets the provider: PostgreSql (default), SqlServer, Oracle or Odbc.</summary>
    public string Provider { get; set; } = "PostgreSql";

    /// <summary>Gets or sets the connection string of the runtime login (role mdm_app). Secret: supply via environment or secret store.</summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>Gets or sets the SQL dialect behind an ODBC connection (PostgreSql or SqlServer). Used only when Provider is Odbc.</summary>
    public string OdbcTarget { get; set; } = "PostgreSql";

    /// <summary>Gets or sets the ADO.NET provider invariant name registered by an Oracle site (the repository ships no Oracle driver).</summary>
    public string OracleProviderInvariantName { get; set; } = OracleModule.DefaultProviderInvariantName;

    /// <summary>Gets or sets the command timeout in seconds.</summary>
    public int CommandTimeoutSeconds { get; set; } = 60;
}

/// <summary>Creates the configured <see cref="SqlDb"/>.</summary>
public static class ProviderRegistry
{
    private static readonly Dictionary<string, Func<DatabaseOptions, IDbProviderModule>> Modules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PostgreSql"] = _ => new PostgreSqlModule(),
        ["SqlServer"] = _ => new SqlServerModule(),
        ["Oracle"] = o => new OracleModule(o.OracleProviderInvariantName),
        ["Odbc"] = o => new OdbcModule(o.OdbcTarget.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) ? SqlServerDialect.Instance : PostgreSqlDialect.Instance),
    };

    /// <summary>Registers an additional provider module (SQL Server, Oracle, ODBC) by name.</summary>
    public static void Register(string name, Func<DatabaseOptions, IDbProviderModule> factory) => Modules[name] = factory;

    /// <summary>Gets the registered provider names.</summary>
    public static IReadOnlyCollection<string> Names => Modules.Keys;

    /// <summary>Builds the database from options.</summary>
    public static SqlDb Create(DatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            throw new InvalidOperationException("Mdms:Database:ConnectionString is not set.");
        }

        if (!Modules.TryGetValue(options.Provider, out var factory))
        {
            throw new InvalidOperationException($"Unknown database provider '{options.Provider}'. Known: {string.Join(", ", Modules.Keys)}.");
        }

        return new SqlDb(factory(options), options.ConnectionString, options.CommandTimeoutSeconds);
    }

    /// <summary>Reads <see cref="DatabaseOptions"/> from configuration.</summary>
    public static DatabaseOptions Read(IConfiguration configuration)
    {
        var o = new DatabaseOptions();
        configuration.GetSection("Mdms:Database").Bind(o);
        return o;
    }
}

/// <summary>Scoped unit of work over one lazily opened session.</summary>
public sealed class UnitOfWork(SqlDb db) : IUnitOfWork, IAsyncDisposable
{
    private DbSession? session;
    private int depth;

    /// <inheritdoc/>
    public async ValueTask<DbSession> SessionAsync(CancellationToken cancellationToken = default)
        => this.session ??= await db.OpenAsync(cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<bool> BeginAsync(CancellationToken cancellationToken = default)
    {
        var s = await this.SessionAsync(cancellationToken).ConfigureAwait(false);
        this.depth++;
        if (s.Transaction is not null)
        {
            return false;
        }

        await s.BeginAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public Task CommitAsync(CancellationToken cancellationToken = default) => this.session!.CommitAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        if (this.session?.Transaction is not null)
        {
            await this.session.RollbackAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public void Leave(bool outermost) => this.depth--;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (this.session is not null)
        {
            await this.session.DisposeAsync().ConfigureAwait(false);
        }
    }
}

/// <summary>Settings read from mdm.app_setting with a short cache.</summary>
public sealed class DbSettings(SqlDb db, TimeProvider clock) : ISettings
{
    private readonly Lock gate = new();
    private Dictionary<string, string>? cache;
    private DateTimeOffset loadedAt;

    /// <inheritdoc/>
    public async Task<string> GetAsync(string key, string fallback, CancellationToken cancellationToken = default)
    {
        var map = this.cache;
        if (map is null || clock.GetUtcNow() - this.loadedAt > TimeSpan.FromSeconds(30))
        {
            await using var s = await db.OpenAsync(cancellationToken).ConfigureAwait(false);
            var rows = await s.QueryAsync<SettingRow>("SELECT setting_key, setting_value FROM mdm.app_setting", null, cancellationToken).ConfigureAwait(false);
            map = rows.ToDictionary(r => r.SettingKey, r => r.SettingValue, StringComparer.Ordinal);
            lock (this.gate)
            {
                this.cache = map;
                this.loadedAt = clock.GetUtcNow();
            }
        }

        return map.TryGetValue(key, out var v) ? v : fallback;
    }

    /// <inheritdoc/>
    public void Invalidate()
    {
        lock (this.gate)
        {
            this.cache = null;
        }
    }

    private sealed record SettingRow(string SettingKey, string SettingValue);
}
