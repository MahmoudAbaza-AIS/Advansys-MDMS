using System.Security.Cryptography;
using Advansys.Data;
using Advansys.Data.PostgreSql;
using Advansys.Mdms.DbTool;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Advansys.Mdms.Database.Tests;

/// <summary>
/// A disposable PostgreSQL 16 container with the generated scripts installed by the real installer.
/// Each identity gets its own login with a random password, as in a deployment.
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    /// <summary>Image used for integration tests (minimum supported major version).</summary>
    public const string Image = "postgres:16-alpine";

    private readonly PostgreSqlContainer container = new PostgreSqlBuilder(Image).Build();

    /// <summary>Gets the setup (owner) connection string.</summary>
    public string SetupConnection { get; private set; } = string.Empty;

    /// <summary>Gets the API/worker login connection string.</summary>
    public string AppConnection { get; private set; } = string.Empty;

    /// <summary>Gets the HES/simulator login connection string.</summary>
    public string HesConnection { get; private set; } = string.Empty;

    /// <summary>Gets the reporting login connection string.</summary>
    public string ReportConnection { get; private set; } = string.Empty;

    /// <summary>Gets the partitions created at install.</summary>
    public int PartitionsCreated { get; private set; }

    /// <summary>Gets the local date range given partitions at install.</summary>
    public static (DateOnly From, DateOnly To) InstallRange { get; } = (new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 15));

    /// <summary>Opens a session for a connection string.</summary>
    public static Task<DbSession> OpenAsync(string connectionString) => new SqlDb(new PostgreSqlModule(), connectionString).OpenAsync();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await this.container.StartAsync();
        this.SetupConnection = this.container.GetConnectionString();
        var passwords = new LoginPasswords(Secret(), Secret(), Secret());
        var scripts = ScriptSet.Load(Path.Combine(RepoRoot.Path, "database", "generated", "postgresql"));
        this.PartitionsCreated = await new PostgreSqlInstaller(this.SetupConnection).InstallAsync(scripts, passwords, InstallRange.From, InstallRange.To);
        this.AppConnection = this.As("mdms_app", passwords.AppPassword!);
        this.HesConnection = this.As("mdms_hes", passwords.HesPassword!);
        this.ReportConnection = this.As("mdms_report", passwords.ReportPassword!);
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
