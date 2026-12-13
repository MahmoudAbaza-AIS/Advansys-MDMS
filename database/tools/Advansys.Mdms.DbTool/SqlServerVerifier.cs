using Advansys.Data;
using Advansys.Data.SqlServer;
using Advansys.Mdms.DbModel;

namespace Advansys.Mdms.DbTool;

/// <summary>
/// Verifies an installed SQL Server database against the model with the same checks as <see cref="PostgreSqlVerifier"/>:
/// schemas, tables, seed data, schema version, time-zone default, disabled retention, PROPOSED grants, role privileges
/// (HAS_PERMS_BY_NAME under EXECUTE AS USER) and partitions. Role privileges are evaluated through temporary users
/// WITHOUT LOGIN, one per role, created in a transaction that is rolled back, so verification leaves nothing behind.
/// </summary>
public sealed class SqlServerVerifier
{
    private readonly SqlDb db;

    /// <summary>Initializes a new instance of the <see cref="SqlServerVerifier"/> class.</summary>
    public SqlServerVerifier(string connectionString) => this.db = new SqlDb(new SqlServerModule(), connectionString);

    /// <summary>Runs every check.</summary>
    public async Task<IReadOnlyList<CheckResult>> VerifyAsync(Model model, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        var results = new List<CheckResult>();
        await using var s = await this.db.OpenAsync(ct).ConfigureAwait(false);

        var schemas = await s.QueryAsync<string>("SELECT name FROM sys.schemas WHERE name IN (N'hes', N'mdm') ORDER BY name", null, ct).ConfigureAwait(false);
        results.Add(new("schemas hes and mdm exist", schemas.SequenceEqual(["hes", "mdm"]), string.Join(", ", schemas)));

        foreach (var schema in new[] { "hes", "mdm" })
        {
            var expected = model.Tables.Where(t => t.Schema == schema).Select(t => t.Name).Order(StringComparer.Ordinal).ToList();
            var actual = await s.QueryAsync<string>(
                "SELECT t.name FROM sys.tables t WHERE SCHEMA_NAME(t.schema_id) = @schema ORDER BY t.name",
                new { schema },
                ct).ConfigureAwait(false);
            var missing = expected.Except(actual).ToList();
            var extra = actual.Except(expected).ToList();
            results.Add(new($"{schema}: tables match model ({expected.Count})", missing.Count == 0 && extra.Count == 0, $"missing [{string.Join(", ", missing)}] extra [{string.Join(", ", extra)}]"));
        }

        foreach (var t in model.Tables.Where(t => t.Seed.Count > 0))
        {
            var count = await s.ScalarAsync<long>($"SELECT COUNT_BIG(*) FROM {t.QualifiedName}", null, ct).ConfigureAwait(false);
            results.Add(new($"seed {t.QualifiedName}", count == t.Seed.Count, $"rows {count}, expected {t.Seed.Count}"));
        }

        var version = await s.ScalarAsync<string>("SELECT TOP (1) model_version FROM mdm.schema_version ORDER BY version_no DESC", null, ct).ConfigureAwait(false);
        results.Add(new("schema_version recorded", version is not null, version ?? "none"));

        var tz = await s.ScalarAsync<string>("SELECT setting_value FROM mdm.app_setting WHERE setting_key = N'display.time_zone'", null, ct).ConfigureAwait(false);
        results.Add(new("display time zone default Africa/Cairo", tz == "Africa/Cairo", tz ?? "none"));

        var enabledRetention = await s.ScalarAsync<long>("SELECT COUNT_BIG(*) FROM mdm.retention_policy WHERE is_enabled = 1", null, ct).ConfigureAwait(false);
        results.Add(new("destructive retention disabled by default", enabledRetention == 0, $"enabled policies: {enabledRetention}"));

        var unconfirmed = await s.ScalarAsync<long>("SELECT COUNT_BIG(*) FROM mdm.role_permission WHERE origin <> N'PROPOSED'", null, ct).ConfigureAwait(false);
        results.Add(new("seeded role grants are marked PROPOSED", unconfirmed == 0, $"non-proposed seeded grants: {unconfirmed}"));

        await s.BeginAsync(cancellationToken: ct).ConfigureAwait(false);
        try
        {
            var probes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var role in PostgreSqlVerifier.PrivilegeExpectations.Select(e => e.Role).Distinct())
            {
                var probe = $"mdms_verify_{role}";
                await s.ExecuteRawAsync($"CREATE USER [{probe}] WITHOUT LOGIN; ALTER ROLE [{role}] ADD MEMBER [{probe}];", ct).ConfigureAwait(false);
                probes[role] = probe;
            }

            foreach (var (role, obj, privilege, expected) in PostgreSqlVerifier.PrivilegeExpectations)
            {
                var has = await s.ScalarAsync<int?>(
                    "EXECUTE AS USER = @probe; SELECT HAS_PERMS_BY_NAME(@obj, N'OBJECT', @privilege); REVERT;",
                    new { probe = probes[role], obj, privilege },
                    ct).ConfigureAwait(false);
                var actual = has == 1;
                results.Add(new($"{role} {privilege} on {obj} = {expected}", has is not null && actual == expected, $"actual {(has is null ? "NULL (object missing)" : actual.ToString())}"));
            }

            // Every probe must have reverted to the setup identity.
            var current = await s.ScalarAsync<string>("SELECT USER_NAME()", null, ct).ConfigureAwait(false);
            results.Add(new("privilege probes reverted to the setup identity", current is not null && !current.StartsWith("mdms_verify_", StringComparison.Ordinal), current ?? "none"));
        }
        finally
        {
            await s.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
        }

        var partitioned = model.Tables.Where(t => t.Partition is not null).Select(t => t.QualifiedName).Order(StringComparer.Ordinal).ToList();
        var onScheme = await s.QueryAsync<string>(
            """
            SELECT CONCAT(SCHEMA_NAME(t.schema_id), N'.', t.name)
              FROM sys.tables t
              JOIN sys.indexes i ON i.object_id = t.object_id AND i.index_id IN (0, 1)
              JOIN sys.partition_schemes ps ON ps.data_space_id = i.data_space_id
             ORDER BY 1
            """,
            null,
            ct).ConfigureAwait(false);
        results.Add(new(
            $"partitioned tables match model ({partitioned.Count})",
            onScheme.SequenceEqual(partitioned, StringComparer.Ordinal),
            $"missing [{string.Join(", ", partitioned.Except(onScheme))}] extra [{string.Join(", ", onScheme.Except(partitioned))}]"));

        var withPartitions = await s.ScalarAsync<long>(
            """
            SELECT COUNT_BIG(*) FROM (
                SELECT p.object_id
                  FROM sys.partitions p
                  JOIN sys.indexes i ON i.object_id = p.object_id AND i.index_id = p.index_id AND i.index_id IN (0, 1)
                  JOIN sys.partition_schemes ps ON ps.data_space_id = i.data_space_id
                 GROUP BY p.object_id
                HAVING COUNT(*) > 1) x
            """,
            null,
            ct).ConfigureAwait(false);
        results.Add(new("every partitioned table has partitions", withPartitions == partitioned.Count, $"{withPartitions} of {partitioned.Count}"));
        return results;
    }
}
