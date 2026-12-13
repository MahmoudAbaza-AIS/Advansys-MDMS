using Advansys.Data;
using Advansys.Data.PostgreSql;
using Advansys.Mdms.DbModel;

namespace Advansys.Mdms.DbTool;

/// <summary>One verification result.</summary>
/// <param name="Name">What was checked.</param>
/// <param name="Passed">Whether it passed.</param>
/// <param name="Detail">Observed versus expected.</param>
public sealed record CheckResult(string Name, bool Passed, string Detail);

/// <summary>Verifies an installed PostgreSQL database against the model: schemas, tables, seed data, role privileges, partitions.</summary>
public sealed class PostgreSqlVerifier
{
    private readonly SqlDb db;

    /// <summary>Initializes a new instance of the <see cref="PostgreSqlVerifier"/> class.</summary>
    public PostgreSqlVerifier(string connectionString) => this.db = new SqlDb(new PostgreSqlModule(), connectionString);

    /// <summary>Expected privileges: (role, object, privilege, expected). Derived from the security design, not from the generated grants.</summary>
    public static IReadOnlyList<(string Role, string Object, string Privilege, bool Expected)> PrivilegeExpectations { get; } =
    [
        ("hes_writer", "hes.read_batch", "INSERT", true),
        ("hes_writer", "hes.interval_read", "INSERT", true),
        ("hes_writer", "hes.read_batch", "DELETE", false),
        ("hes_writer", "mdm.device", "SELECT", false),
        ("hes_writer", "mdm.interval_value", "INSERT", false),
        ("mdm_app", "hes.read_batch", "UPDATE", true),
        ("mdm_app", "hes.read_batch", "DELETE", false),
        ("mdm_app", "mdm.interval_value", "INSERT", true),
        ("mdm_app", "mdm.interval_value", "DELETE", false),
        ("mdm_app", "mdm.device", "UPDATE", true),
        ("mdm_app", "mdm.schema_version", "SELECT", true),
        ("mdm_app", "mdm.schema_version", "INSERT", false),
        ("mdm_reader", "mdm.account", "SELECT", false),
        ("mdm_reader", "mdm.v_account", "SELECT", true),
        ("mdm_reader", "mdm.app_user", "SELECT", false),
        ("mdm_reader", "mdm.v_app_user", "SELECT", true),
        ("mdm_reader", "mdm.measurement_day", "SELECT", true),
        ("mdm_reader", "mdm.device", "INSERT", false),
        ("mdm_reader", "hes.read_batch", "SELECT", false),
    ];

    /// <summary>Runs every check.</summary>
    public async Task<IReadOnlyList<CheckResult>> VerifyAsync(Model model, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        var results = new List<CheckResult>();
        await using var s = await this.db.OpenAsync(ct).ConfigureAwait(false);

        var schemas = await s.QueryAsync<string>("SELECT nspname FROM pg_namespace WHERE nspname IN ('hes', 'mdm') ORDER BY nspname", null, ct).ConfigureAwait(false);
        results.Add(new("schemas hes and mdm exist", schemas.SequenceEqual(["hes", "mdm"]), string.Join(", ", schemas)));

        foreach (var schema in new[] { "hes", "mdm" })
        {
            var expected = model.Tables.Where(t => t.Schema == schema).Select(t => t.Name).Order(StringComparer.Ordinal).ToList();
            var actual = await s.QueryAsync<string>(
                "SELECT c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = @schema AND c.relkind IN ('r', 'p') AND NOT c.relispartition ORDER BY c.relname",
                new { schema },
                ct).ConfigureAwait(false);
            var missing = expected.Except(actual).ToList();
            var extra = actual.Except(expected).ToList();
            results.Add(new($"{schema}: tables match model ({expected.Count})", missing.Count == 0 && extra.Count == 0, $"missing [{string.Join(", ", missing)}] extra [{string.Join(", ", extra)}]"));
        }

        foreach (var t in model.Tables.Where(t => t.Seed.Count > 0))
        {
            var count = await s.ScalarAsync<long>($"SELECT count(*) FROM {t.QualifiedName}", null, ct).ConfigureAwait(false);
            results.Add(new($"seed {t.QualifiedName}", count == t.Seed.Count, $"rows {count}, expected {t.Seed.Count}"));
        }

        var version = await s.ScalarAsync<string>("SELECT model_version FROM mdm.schema_version ORDER BY version_no DESC LIMIT 1", null, ct).ConfigureAwait(false);
        results.Add(new("schema_version recorded", version is not null, version ?? "none"));

        var tz = await s.ScalarAsync<string>("SELECT setting_value FROM mdm.app_setting WHERE setting_key = 'display.time_zone'", null, ct).ConfigureAwait(false);
        results.Add(new("display time zone default Africa/Cairo", tz == "Africa/Cairo", tz ?? "none"));

        var enabledRetention = await s.ScalarAsync<long>("SELECT count(*) FROM mdm.retention_policy WHERE is_enabled", null, ct).ConfigureAwait(false);
        results.Add(new("destructive retention disabled by default", enabledRetention == 0, $"enabled policies: {enabledRetention}"));

        var unconfirmed = await s.ScalarAsync<long>("SELECT count(*) FROM mdm.role_permission WHERE origin <> 'PROPOSED'", null, ct).ConfigureAwait(false);
        results.Add(new("seeded role grants are marked PROPOSED", unconfirmed == 0, $"non-proposed seeded grants: {unconfirmed}"));

        foreach (var (role, obj, privilege, expected) in PrivilegeExpectations)
        {
            var actual = await s.ScalarAsync<bool>("SELECT has_table_privilege(@role, @obj, @privilege)", new { role, obj, privilege }, ct).ConfigureAwait(false);
            results.Add(new($"{role} {privilege} on {obj} = {expected}", actual == expected, $"actual {actual}"));
        }

        var partitioned = model.Tables.Count(t => t.Partition is not null);
        var withPartitions = await s.ScalarAsync<long>("SELECT count(DISTINCT schema_name || '.' || table_name) FROM mdm.v_partition", null, ct).ConfigureAwait(false);
        results.Add(new("every partitioned table has partitions", withPartitions == partitioned, $"{withPartitions} of {partitioned}"));
        return results;
    }
}
