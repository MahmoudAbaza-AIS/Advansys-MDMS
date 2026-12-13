using Advansys.Data;
using Advansys.Data.PostgreSql;

namespace Advansys.Mdms.DbTool;

/// <summary>Login passwords for the runtime identities. A login is created only when its password is supplied.</summary>
/// <param name="AppPassword">Password of the API/worker login (role mdm_app).</param>
/// <param name="HesPassword">Password of the HES/simulator login (role hes_writer).</param>
/// <param name="ReportPassword">Password of the reporting login (role mdm_reader).</param>
public sealed record LoginPasswords(string? AppPassword, string? HesPassword, string? ReportPassword);

/// <summary>Installs the generated PostgreSQL scripts into an empty database in one transaction.</summary>
public sealed class PostgreSqlInstaller
{
    /// <summary>Default login names, one per runtime identity.</summary>
    public static readonly IReadOnlyList<(string Login, string Role)> Logins =
    [
        ("mdms_app", "mdm_app"),
        ("mdms_hes", "hes_writer"),
        ("mdms_report", "mdm_reader"),
    ];

    private readonly SqlDb db;

    /// <summary>Initializes a new instance of the <see cref="PostgreSqlInstaller"/> class.</summary>
    /// <param name="setupConnectionString">Connection of the setup identity (owner of the schemas; needs CREATEROLE to create logins).</param>
    public PostgreSqlInstaller(string setupConnectionString) => this.db = new SqlDb(new PostgreSqlModule(), setupConnectionString, commandTimeoutSeconds: 600);

    /// <summary>Installs the scripts, records the version, creates logins and the first partitions.</summary>
    /// <returns>Number of partitions created.</returns>
    public async Task<int> InstallAsync(ScriptSet scripts, LoginPasswords passwords, DateOnly partitionsFrom, DateOnly partitionsTo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(passwords);
        var module = new PostgreSqlModule();
        await using var s = await this.db.OpenAsync(ct).ConfigureAwait(false);
        var existing = await s.ScalarAsync<string>("SELECT CAST(to_regclass('mdm.schema_version') AS text)", null, ct).ConfigureAwait(false);
        if (existing is not null)
        {
            throw new InvalidOperationException("The database already contains an MDMS installation (mdm.schema_version exists). Upgrades are not supported yet; use a fresh database.");
        }

        // PostgreSQL DDL is transactional: the installation is all or nothing.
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
                "INSERT INTO mdm.schema_version (version_no, model_version, provider, script_hash, applied_by) VALUES (1, @model_version, 'PostgreSql', @script_hash, current_user)",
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

    /// <summary>Creates partitions in both schemas for the given local-date range.</summary>
    public static async Task<int> EnsurePartitionsAsync(DbSession session, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        var p = new { p_from = from, p_to = to };
        int hes = await session.ScalarAsync<int>("SELECT hes.ensure_partitions(@p_from, @p_to)", p, ct).ConfigureAwait(false);
        int mdm = await session.ScalarAsync<int>("SELECT mdm.ensure_partitions(@p_from, @p_to)", p, ct).ConfigureAwait(false);
        return hes + mdm;
    }

    private static async Task CreateLoginAsync(DbSession s, string login, string role, string password, CancellationToken ct)
    {
        // DDL cannot take bind parameters; the password is quoted as a literal with quotes doubled.
        // standard_conforming_strings is on by default, so backslashes are literal.
        if (password.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException("Password contains a NUL character.", nameof(password));
        }

        var literal = "'" + password.Replace("'", "''", StringComparison.Ordinal) + "'";
        var exists = await s.ScalarAsync<long>("SELECT count(*) FROM pg_roles WHERE rolname = @login", new { login }, ct).ConfigureAwait(false);
        await s.ExecuteRawAsync(exists == 0 ? $"CREATE ROLE {login} LOGIN PASSWORD {literal}" : $"ALTER ROLE {login} LOGIN PASSWORD {literal}", ct).ConfigureAwait(false);
        await s.ExecuteRawAsync($"GRANT {role} TO {login}", ct).ConfigureAwait(false);
    }
}
