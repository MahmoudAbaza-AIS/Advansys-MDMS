using System.Security.Cryptography;
using Advansys.Data;
using Advansys.Data.SqlServer;
using Advansys.Mdms.DbTool;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Advansys.Mdms.Database.Tests;

/// <summary>
/// A disposable SQL Server 2022 container (Developer edition; image approved by the owner for local tests only, the
/// engine itself is proprietary) with the generated scripts installed by the real <see cref="SqlServerInstaller"/>.
/// Each identity gets its own SQL login with a random password, as in a deployment.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    /// <summary>Image used for SQL Server integration tests.</summary>
    public const string Image = "mcr.microsoft.com/mssql/server:2022-latest";

    /// <summary>Name of the database the tests install into.</summary>
    public const string DatabaseName = "mdms_it";

    private readonly MsSqlContainer container = new MsSqlBuilder(Image).Build();

    /// <summary>Gets the setup (owner) connection string to the test database.</summary>
    public string SetupConnection { get; private set; } = string.Empty;

    /// <summary>Gets the API/worker login connection string.</summary>
    public string AppConnection { get; private set; } = string.Empty;

    /// <summary>Gets the HES/simulator login connection string.</summary>
    public string HesConnection { get; private set; } = string.Empty;

    /// <summary>Gets the reporting login connection string.</summary>
    public string ReportConnection { get; private set; } = string.Empty;

    /// <summary>Gets the partition boundaries added at install.</summary>
    public int BoundariesCreated { get; private set; }

    /// <summary>Gets the engine version string (SELECT @@VERSION).</summary>
    public string EngineVersion { get; private set; } = string.Empty;

    /// <summary>Opens a session for a connection string.</summary>
    public static Task<DbSession> OpenAsync(string connectionString) => new SqlDb(new SqlServerModule(), connectionString).OpenAsync();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await this.container.StartAsync();
        var master = new SqlConnectionStringBuilder(this.container.GetConnectionString()) { Pooling = false };
        await using (var s = await OpenAsync(master.ConnectionString))
        {
            await s.ExecuteRawAsync($"CREATE DATABASE {DatabaseName}");
            this.EngineVersion = await s.ScalarAsync<string>("SELECT @@VERSION") ?? string.Empty;
        }

        this.SetupConnection = new SqlConnectionStringBuilder(master.ConnectionString) { InitialCatalog = DatabaseName }.ConnectionString;
        var passwords = new LoginPasswords(Secret(), Secret(), Secret());
        var scripts = ScriptSet.Load(Path.Combine(RepoRoot.Path, "database", "generated", "sqlserver"));
        this.BoundariesCreated = await new SqlServerInstaller(this.SetupConnection).InstallAsync(scripts, passwords, PostgreSqlFixture.InstallRange.From, PostgreSqlFixture.InstallRange.To);
        this.AppConnection = this.As("mdms_app", passwords.AppPassword!);
        this.HesConnection = this.As("mdms_hes", passwords.HesPassword!);
        this.ReportConnection = this.As("mdms_report", passwords.ReportPassword!);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await this.container.DisposeAsync();

    // SQL Server's password policy (CHECK_POLICY ON) needs three character classes; the prefix guarantees them.
    private static string Secret() => "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('/', 'x').Replace('+', 'y');

    private string As(string user, string password)
        => new SqlConnectionStringBuilder(this.SetupConnection) { UserID = user, Password = password, Pooling = false }.ConnectionString;
}

/// <summary>Collection sharing one SQL Server container across the integration tests.</summary>
[CollectionDefinition(Name)]
public sealed class SqlServerGroup : ICollectionFixture<SqlServerFixture>
{
    /// <summary>Collection name.</summary>
    public const string Name = "sqlserver";
}
