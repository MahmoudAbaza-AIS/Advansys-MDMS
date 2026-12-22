using System.Security.Cryptography;
using Advansys.Data;
using Advansys.HesSim.Data;
using Advansys.Mdms.DbTool;
using DotNet.Testcontainers.Containers;
using Microsoft.Data.SqlClient;
using Npgsql;
using Testcontainers.MsSql;
using Testcontainers.PostgreSql;

namespace Advansys.HesSim.Tests;

/// <summary>
/// A disposable database with the generated scripts installed by the real installer (same pattern as
/// database/tests). PostgreSQL 16 by default; SQL Server 2022 with <c>MDMS_SIM_PROVIDER=SqlServer</c>, through the
/// same <see cref="HesDatabase"/> provider selection the simulator uses. The simulator connects as login mdms_hes
/// (role hes_writer); commands are written as mdms_app.
/// </summary>
public sealed class HesDbFixture : IAsyncLifetime
{
    private readonly IDatabaseContainer container = IsSqlServer
        ? new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build()
        : new PostgreSqlBuilder("postgres:16-alpine").Build();

    /// <summary>Gets the provider under test: PostgreSql (default) or SqlServer.</summary>
    public static string Provider { get; } = Environment.GetEnvironmentVariable("MDMS_SIM_PROVIDER") is { Length: > 0 } p ? p : "PostgreSql";

    /// <summary>Gets a value indicating whether the provider under test is SQL Server.</summary>
    public static bool IsSqlServer => Provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets the setup (owner) connection string.</summary>
    public string SetupConnection { get; private set; } = string.Empty;

    /// <summary>Gets the MDMS app login connection string.</summary>
    public string AppConnection { get; private set; } = string.Empty;

    /// <summary>Gets the HES login connection string (role hes_writer).</summary>
    public string HesConnection { get; private set; } = string.Empty;

    /// <summary>Opens a session with the provider under test.</summary>
    public static Task<DbSession> OpenAsync(string connectionString) => new SqlDb(HesDatabase.Module(Provider), connectionString).OpenAsync();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await this.container.StartAsync();
        var passwords = new LoginPasswords(Secret(), Secret(), Secret());
        if (IsSqlServer)
        {
            var master = new SqlConnectionStringBuilder(this.container.GetConnectionString()) { Pooling = false };
            await using (var m = await OpenAsync(master.ConnectionString))
            {
                await m.ExecuteRawAsync("CREATE DATABASE mdms_sim");
            }

            this.SetupConnection = new SqlConnectionStringBuilder(master.ConnectionString) { InitialCatalog = "mdms_sim" }.ConnectionString;
            var scripts = ScriptSet.Load(Path.Combine(RepoRoot.Path, "database", "generated", "sqlserver"));
            await new SqlServerInstaller(this.SetupConnection).InstallAsync(scripts, passwords, new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 15));
        }
        else
        {
            this.SetupConnection = this.container.GetConnectionString();
            var scripts = ScriptSet.Load(Path.Combine(RepoRoot.Path, "database", "generated", "postgresql"));
            await new PostgreSqlInstaller(this.SetupConnection).InstallAsync(scripts, passwords, new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 15));
        }

        this.AppConnection = this.As("mdms_app", passwords.AppPassword!);
        this.HesConnection = this.As("mdms_hes", passwords.HesPassword!);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await this.container.DisposeAsync();

    private static string Secret() => "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('/', 'x').Replace('+', 'y');

    private string As(string user, string password) => IsSqlServer
        ? new SqlConnectionStringBuilder(this.SetupConnection) { UserID = user, Password = password, Pooling = false }.ConnectionString
        : new NpgsqlConnectionStringBuilder(this.SetupConnection) { Username = user, Password = password, Pooling = false }.ConnectionString;
}

/// <summary>Collection sharing one database container across the integration tests.</summary>
[CollectionDefinition(Name)]
public sealed class HesDbGroup : ICollectionFixture<HesDbFixture>
{
    /// <summary>Collection name.</summary>
    public const string Name = "hes-database";
}
