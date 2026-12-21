using Advansys.Data;
using Advansys.Data.PostgreSql;

namespace Advansys.Mdms.DbTool;

/// <summary>
/// Idempotent PostgreSQL initialization used by the Compose service <c>db-init</c>.
/// It replaces the PostgreSQL client calls that the earlier shell script needed, so the initialization image
/// only needs the .NET runtime.
/// </summary>
public sealed class PostgreSqlComposeInit
{
    private readonly SqlDb db;

    /// <summary>Initializes a new instance of the <see cref="PostgreSqlComposeInit"/> class.</summary>
    /// <param name="setupConnectionString">Connection of the setup identity.</param>
    public PostgreSqlComposeInit(string setupConnectionString) => this.db = new SqlDb(new PostgreSqlModule(), setupConnectionString, commandTimeoutSeconds: 600);

    /// <summary>Builds a connection string from the standard PGHOST, PGPORT, PGDATABASE, PGUSER and PGPASSWORD variables.</summary>
    public static string ConnectionStringFromEnvironment()
    {
        static string Required(string name)
        {
            var value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(value) ? throw new ArgumentException($"{name} is not set.") : value;
        }

        var builder = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = Required("PGHOST"),
            Port = int.TryParse(Environment.GetEnvironmentVariable("PGPORT"), out var port) ? port : 5432,
            Database = Required("PGDATABASE"),
            Username = Required("PGUSER"),
            Password = Required("PGPASSWORD"),
        };
        return builder.ConnectionString;
    }

    /// <summary>Returns true when mdm.schema_version exists, and prints the installed model version.</summary>
    public async Task<bool> IsInstalledAsync(CancellationToken ct = default)
    {
        await using var s = await this.db.OpenAsync(ct).ConfigureAwait(false);
        var existing = await s.ScalarAsync<string>("SELECT CAST(to_regclass('mdm.schema_version') AS text)", null, ct).ConfigureAwait(false);
        if (existing is null)
        {
            return false;
        }

        var rows = await s.QueryAsync<VersionRow>(
            "SELECT model_version, script_hash FROM mdm.schema_version ORDER BY version_no DESC LIMIT 1", null, ct).ConfigureAwait(false);
        if (rows.Count > 0)
        {
            var hash = rows[0].ScriptHash;
            Console.WriteLine($"installed model {rows[0].ModelVersion}, script hash {(hash.Length > 12 ? hash[..12] : hash)}");
        }

        return true;
    }

    /// <summary>Creates the runtime logins or aligns their passwords, and grants each login its identity role.</summary>
    public async Task AlignLoginsAsync(LoginPasswords passwords, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(passwords);
        var supplied = new[] { passwords.AppPassword, passwords.HesPassword, passwords.ReportPassword };
        await using var s = await this.db.OpenAsync(ct).ConfigureAwait(false);
        for (int i = 0; i < PostgreSqlInstaller.Logins.Count; i++)
        {
            var (login, role) = PostgreSqlInstaller.Logins[i];
            var password = supplied[i];
            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException($"The password of runtime login {login} is not set.");
            }

            if (password.Contains('\0', StringComparison.Ordinal))
            {
                throw new ArgumentException("Password contains a NUL character.", nameof(passwords));
            }

            // DDL cannot take bind parameters; the password is quoted as a literal with quotes doubled.
            var literal = "'" + password.Replace("'", "''", StringComparison.Ordinal) + "'";
            var exists = await s.ScalarAsync<long>("SELECT count(*) FROM pg_roles WHERE rolname = @login", new { login }, ct).ConfigureAwait(false);
            await s.ExecuteRawAsync(exists == 0 ? $"CREATE ROLE {login} LOGIN PASSWORD {literal}" : $"ALTER ROLE {login} LOGIN PASSWORD {literal}", ct).ConfigureAwait(false);
            await s.ExecuteRawAsync($"GRANT {role} TO {login}", ct).ConfigureAwait(false);
            Console.WriteLine($"   {login} -> {role}");
        }
    }

    private sealed class VersionRow
    {
        public string ModelVersion { get; set; } = string.Empty;

        public string ScriptHash { get; set; } = string.Empty;
    }
}
