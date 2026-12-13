using System.Text.RegularExpressions;
using Advansys.Mdms.DbModel;
using Advansys.Mdms.DbModel.Generation;
using Advansys.Mdms.DbTool;

namespace Advansys.Mdms.Database.Tests;

public sealed partial class GenerationTests
{
    [Fact]
    public void Generation_is_deterministic()
    {
        var a = GenerationRunner.BuildAll(MdmsModel.Build());
        var b = GenerationRunner.BuildAll(MdmsModel.Build());
        Assert.Equal(a.Select(f => (f.Path, f.Content)), b.Select(f => (f.Path, f.Content)));
    }

    [Fact]
    public void Committed_generated_files_match_the_model()
    {
        // CI gate: fails when someone changes the model without regenerating, or edits generated SQL by hand.
        var diffs = GenerationRunner.Diff(RepoRoot.Path, GenerationRunner.BuildAll(MdmsModel.Build()));
        Assert.True(diffs.Count == 0, "Generated files differ from the model:\n" + string.Join("\n", diffs));
    }

    [Fact]
    public void All_four_provider_variants_are_generated()
    {
        var folders = GenerationRunner.BuildAll(MdmsModel.Build())
            .Where(f => f.Path.StartsWith("database/generated/", StringComparison.Ordinal))
            .Select(f => f.Path.Split('/')[2]).Distinct().Order();
        Assert.Equal(["oracle", "oracle-nopartitioning", "postgresql", "sqlserver"], folders);
    }

    [Fact]
    public void No_generated_identifier_exceeds_30_characters()
    {
        foreach (var f in GenerationRunner.BuildAll(MdmsModel.Build()).Where(f => f.Path.EndsWith(".sql", StringComparison.Ordinal)))
        {
            foreach (Match m in ConstraintName().Matches(f.Content))
            {
                Assert.True(m.Groups[1].Value.Length <= 30, $"{f.Path}: {m.Groups[1].Value}");
            }
        }
    }

    [Fact]
    public void Oracle_nonpartitioned_variant_has_no_partition_clause_and_partitioned_variant_does()
    {
        var files = GenerationRunner.BuildAll(MdmsModel.Build());
        var plain = files.Single(f => f.Path == "database/generated/oracle-nopartitioning/02_tables.sql").Content;
        var part = files.Single(f => f.Path == "database/generated/oracle/02_tables.sql").Content;
        Assert.DoesNotContain("PARTITION BY", plain, StringComparison.Ordinal);
        Assert.Contains("INTERVAL (NUMTODSINTERVAL(1, 'DAY'))", part, StringComparison.Ordinal);
    }

    [Fact]
    public void Masked_views_never_expose_secrets_or_personal_data()
    {
        var security = GenerationRunner.BuildAll(MdmsModel.Build()).Single(f => f.Path == "database/generated/postgresql/04_security.sql").Content;
        var view = security[security.IndexOf("CREATE VIEW mdm.v_app_user", StringComparison.Ordinal)..];
        view = view[..view.IndexOf(';', StringComparison.Ordinal)];
        Assert.DoesNotContain("password_hash", view, StringComparison.Ordinal);
        Assert.DoesNotContain("external_subject", view, StringComparison.Ordinal);
        Assert.Contains("CAST(NULL AS varchar(200)) AS email", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Retention_is_seeded_disabled_without_a_period_for_every_partitioned_table()
    {
        var model = MdmsModel.Build();
        var rows = model.Get("mdm.retention_policy").Seed;
        Assert.Equal(model.Tables.Count(t => t.Partition is not null), rows.Count);
        Assert.All(rows, r =>
        {
            Assert.Equal(new SeedLiteral(false), r.Values.Single(v => v.Key == "is_enabled").Value);
            Assert.DoesNotContain(r.Values, v => v.Key == "keep_days");
        });
    }

    [Fact]
    public void Validator_rejects_long_identifiers_and_missing_partition_key()
    {
        var m = new Model("test");
        m.Table("mdm", "a_table_name_that_is_far_too_long_for_oracle", "x", "x").Id();
        m.Table("mdm", "p", "x", "x").Id().Date("read_date").PartitionBy("read_date", PartitionGrain.Day);
        var ex = Assert.Throws<InvalidOperationException>(() => ModelValidator.Validate(m));
        Assert.Contains("longer than 30", ex.Message, StringComparison.Ordinal);
        Assert.Contains("must include partition column read_date", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Short_names_are_deterministic_and_bounded()
    {
        var name = "fk_measuring_component_config_channel_id";
        Assert.Equal(ModelValidator.ShortName(name), ModelValidator.ShortName(name));
        Assert.Equal(30, ModelValidator.ShortName(name).Length);
        Assert.Equal("pk_meter", ModelValidator.ShortName("pk_meter"));
    }

    [Fact]
    public void Script_set_rejects_hand_edited_scripts()
    {
        var temp = Directory.CreateTempSubdirectory("mdms-scripts-");
        try
        {
            foreach (var file in Directory.GetFiles(Path.Combine(RepoRoot.Path, "database", "generated", "postgresql")))
            {
                File.Copy(file, Path.Combine(temp.FullName, Path.GetFileName(file)));
            }

            Assert.NotNull(ScriptSet.Load(temp.FullName));
            File.AppendAllText(Path.Combine(temp.FullName, "05_seed_reference.sql"), "\n-- local tweak\n");
            var ex = Assert.Throws<InvalidOperationException>(() => ScriptSet.Load(temp.FullName));
            Assert.Contains("does not match SHA256SUMS", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    [GeneratedRegex(@"CONSTRAINT (\w+)|CREATE INDEX (\w+)|CREATE VIEW \w+\.(\w+)")]
    private static partial Regex ConstraintName();
}
