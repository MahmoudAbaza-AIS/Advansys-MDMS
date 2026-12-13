using System.Security.Cryptography;
using Advansys.Data;
using Advansys.Data.PostgreSql;
using Advansys.Mdms.DbTool;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Advansys.HesSim.Tests;

/// <summary>
/// A disposable PostgreSQL 16 container with the generated scripts installed by the real installer (same pattern
/// as database/tests). The simulator connects as login mdms_hes (role hes_writer); commands are written as mdms_app.
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:16-alpine").Build();

    /// <summary>Gets the setup (owner) connection string.</summary>
    public string SetupConnection { get; private set; } = string.Empty;

    /// <summary>Gets the MDMS app login connection string.</summary>
    public string AppConnection { get; private set; } = string.Empty;

    /// <summary>Gets the HES login connection string (role hes_writer).</summary>
    public string HesConnection { get; private set; } = string.Empty;

    /// <summary>Opens a session.</summary>
    public static Task<DbSession> OpenAsync(string connectionString) => new SqlDb(new PostgreSqlModule(), connectionString).OpenAsync();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await this.container.StartAsync();
        this.SetupConnection = this.container.GetConnectionString();
        var passwords = new LoginPasswords(Secret(), Secret(), Secret());
        var scripts = ScriptSet.Load(Path.Combine(RepoRoot.Path, "database", "generated", "postgresql"));
        await new PostgreSqlInstaller(this.SetupConnection).InstallAsync(scripts, passwords, new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 15));
        this.AppConnection = this.As("mdms_app", passwords.AppPassword!);
        this.HesConnection = this.As("mdms_hes", passwords.HesPassword!);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await this.container.DisposeAsync();

    private static string Secret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('/', 'x').Replace('+', 'y');

    private string As(string user, string password)
        => new NpgsqlConnectionStringBuilder(this.SetupConnection) { Username = user, Password = password, Pooling = false }.ConnectionString;
}

/// <summary>Collection sharing one container across the integration tests.</summary>
[CollectionDefinition(Name)]
public sealed class PostgreSqlGroup : ICollectionFixture<PostgreSqlFixture>
{
    /// <summary>Collection name.</summary>
    public const string Name = "postgresql";
}
