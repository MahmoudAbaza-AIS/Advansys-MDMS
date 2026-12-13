using Advansys.Data;
using Advansys.Data.SqlServer;

namespace Advansys.Mdms.DbTool;

/// <summary>
/// Installs the generated SQL Server scripts into an existing, empty database.
/// Everything runs in ONE transaction: scripts 01..05 (schemas, roles, partition functions/schemes, tables,
/// procedures, grants, seed data), the schema_version row, the logins/users/role memberships and the first partition
/// boundaries. SQL Server allows all of these inside a user transaction (CREATE/ALTER PARTITION FUNCTION and SCHEME,
/// CREATE PROCEDURE/VIEW, CREATE LOGIN and CREATE USER included), so a failure leaves neither objects nor logins behind.
/// Statements SQL Server refuses inside a transaction (CREATE/ALTER DATABASE, full-text, backup) are not used.
/// </summary>
public sealed class SqlServerInstaller
{
    private readonly SqlDb db;

    /// <summary>Initializes a new instance of the <see cref="SqlServerInstaller"/> class.</summary>
    /// <param name="setupConnectionString">Connection of the setup identity to the target database (db_owner of the
    /// database; needs ALTER ANY LOGIN on the server to create logins).</param>
    public SqlServerInstaller(string setupConnectionString) => this.db = new SqlDb(new SqlServerModule(), setupConnectionString, commandTimeoutSeconds: 600);

    /// <summary>Default login names and roles (same as PostgreSQL).</summary>
    public static IReadOnlyList<(string Login, string Role)> Logins => PostgreSqlInstaller.Logins;

    /// <summary>Installs the scripts, records the version, creates logins and the first partition boundaries.</summary>
    /// <returns>Number of partition boundaries added across all partition functions.</returns>
    public async Task<int> InstallAsync(ScriptSet scripts, LoginPasswords passwords, DateOnly partitionsFrom, DateOnly partitionsTo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(passwords);
        var module = new SqlServerModule();
        await using var s = await this.db.OpenAsync(ct).ConfigureAwait(false);
        var existing = await s.ScalarAsync<int>("SELECT CASE WHEN OBJECT_ID(N'mdm.schema_version', N'U') IS NULL THEN 0 ELSE 1 END", null, ct).ConfigureAwait(false);
        if (existing == 1)
        {
            throw new InvalidOperationException("The database already contains an MDMS installation (mdm.schema_version exists). Upgrades are not supported yet; use a fresh database.");
        }

        await s.ExecuteRawAsync("SET XACT_ABORT ON", ct).ConfigureAwait(false);
        await s.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
        try
        {
            foreach (var (name, content) in scripts.Scripts)
            {
                foreach (var batch in module.SplitScript(content))
                {
                    try
                    {
                        await s.ExecuteRawAsync(batch, ct).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        throw new InvalidOperationException($"{name}: {ex.Message}\n--- batch ---\n{batch}", ex);
                    }
                }
            }

            await s.ExecuteAsync(
                "INSERT INTO mdm.schema_version (version_no, model_version, provider, script_hash, applied_by) VALUES (1, @model_version, N'SqlServer', @script_hash, SUSER_SNAME())",
                new { model_version = scripts.ModelVersion, script_hash = scripts.Hash },
                ct).ConfigureAwait(false);

            var supplied = new[] { passwords.AppPassword, passwords.HesPassword, passwords.ReportPassword };
            for (int i = 0; i < Logins.Count; i++)
            {
                if (!string.IsNullOrEmpty(supplied[i]))
                {
                    await CreateLoginAsync(s, Logins[i].Login, Logins[i].Role, supplied[i]!, ct).ConfigureAwait(false);
                }
            }

            int created = await EnsurePartitionsAsync(s, partitionsFrom, partitionsTo, ct).ConfigureAwait(false);
            await s.CommitAsync(ct).ConfigureAwait(false);
            return created;
        }
        catch
        {
            await s.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Adds partition boundaries for the local-date range; returns the number of boundaries added.</summary>
    public static async Task<int> EnsurePartitionsAsync(DbSession session, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        const string count = "SELECT COUNT(*) FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id WHERE f.name LIKE N'pf[_]mdms[_]%'";
        int before = await session.ScalarAsync<int>(count, null, ct).ConfigureAwait(false);
        await session.ExecuteAsync("EXEC mdm.usp_ensure_partitions @p_from, @p_to", new { p_from = from, p_to = to }, ct).ConfigureAwait(false);
        return await session.ScalarAsync<int>(count, null, ct).ConfigureAwait(false) - before;
    }

    private static async Task CreateLoginAsync(DbSession s, string login, string role, string password, CancellationToken ct)
    {
        // DDL cannot take bind parameters; the password is an N'' literal with quotes doubled. Names are constants.
        if (password.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException("Password contains a NUL character.", nameof(password));
        }

        var literal = "N'" + password.Replace("'", "''", StringComparison.Ordinal) + "'";
        var exists = await s.ScalarAsync<int>("SELECT COUNT(*) FROM sys.server_principals WHERE name = @login AND type = 'S'", new { login }, ct).ConfigureAwait(false);

        // Logins are server-scoped: an existing login (for example from another MDMS database on the same server)
        // gets the new password. CHECK_POLICY stays on, so the server's password policy applies.
        var database = await s.ScalarAsync<string>("SELECT DB_NAME()", null, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("No current database.");
        var databaseId = "[" + database.Replace("]", "]]", StringComparison.Ordinal) + "]";
        await s.ExecuteRawAsync(
            exists == 0
                ? $"CREATE LOGIN [{login}] WITH PASSWORD = {literal}, CHECK_EXPIRATION = OFF, DEFAULT_DATABASE = {databaseId}"
                : $"ALTER LOGIN [{login}] WITH PASSWORD = {literal}",
            ct).ConfigureAwait(false);
        await s.ExecuteRawAsync($"IF DATABASE_PRINCIPAL_ID(N'{login}') IS NULL CREATE USER [{login}] FOR LOGIN [{login}] WITH DEFAULT_SCHEMA = mdm", ct).ConfigureAwait(false);
        await s.ExecuteRawAsync($"IF IS_ROLEMEMBER(N'{role}', N'{login}') = 0 ALTER ROLE [{role}] ADD MEMBER [{login}]", ct).ConfigureAwait(false);
    }
}
