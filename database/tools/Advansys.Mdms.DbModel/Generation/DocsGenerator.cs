using System.Globalization;
using System.Text;

namespace Advansys.Mdms.DbModel.Generation;

/// <summary>Generates the data dictionary and the ERD (Mermaid) from the model.</summary>
public static class DocsGenerator
{
    private const string Header = "<!-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand. -->\n";

    /// <summary>Generates docs/database files.</summary>
    public static IReadOnlyList<GeneratedFile> Generate(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return [new("data-dictionary.md", DataDictionary(model)), new("erd.md", Erd(model))];
    }

    private static string DataDictionary(Model model)
    {
        var sb = new StringBuilder(Header);
        sb.Append(CultureInfo.InvariantCulture, $"# Data dictionary\n\nModel version `{model.Version}` — **PARTIAL (M1 increment A)**. {model.Tables.Count} tables in schemas `hes` and `mdm`.\n");
        sb.Append("PK primary key, FK enforced foreign key, ref logical reference (not enforced, high-volume or partitioned), PII personal data (masked for reporting), SECRET never exposed to reporting.\n");
        foreach (var area in model.Tables.Select(t => t.Area).Distinct())
        {
            sb.Append(CultureInfo.InvariantCulture, $"\n## {area}\n");
            foreach (var t in model.Tables.Where(t => t.Area == area))
            {
                sb.Append(CultureInfo.InvariantCulture, $"\n### {t.QualifiedName}\n\n{t.Description}\n\n");
                if (t.Partition is { } p)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"Partitioned by `{p.Column}`, one partition per {(p.Grain == PartitionGrain.Day ? "day" : "month")}.\n\n");
                }

                sb.Append(CultureInfo.InvariantCulture, $"Reporting access: {t.Reader}{(t.Reader == ReaderAccess.Masked ? $" (view `{DdlGenerator.MaskedViewName(t)}`)" : string.Empty)}.\n\n");
                sb.Append("| Column | Type | Null | Default | Keys | Description |\n|---|---|---|---|---|---|\n");
                foreach (var c in t.Columns)
                {
                    var keys = new List<string>();
                    if (t.PrimaryKey.Contains(c.Name))
                    {
                        keys.Add("PK");
                    }

                    keys.AddRange(t.ForeignKeys.Where(f => f.Columns.Contains(c.Name)).Select(f => $"FK {f.RefTable}"));
                    if (c.LogicalRef is not null)
                    {
                        keys.Add($"ref {c.LogicalRef}");
                    }

                    if (c.Sensitivity != Sensitivity.None)
                    {
                        keys.Add(c.Sensitivity == Sensitivity.Pii ? "PII" : "SECRET");
                    }

                    var desc = c.Description ?? string.Empty;
                    if (c.Values is { Count: > 0 })
                    {
                        desc = (desc + " Values: " + string.Join(", ", c.Values) + ".").Trim();
                    }

                    sb.Append(CultureInfo.InvariantCulture, $"| {c.Name} | {TypeName(c)} | {(c.Nullable ? "yes" : "no")} | {DefaultName(c.Default)} | {string.Join(", ", keys)} | {desc.Replace("|", "\\|", StringComparison.Ordinal)} |\n");
                }

                foreach (var u in t.Uniques)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"\nUnique: ({string.Join(", ", u.Columns)})\n");
                }

                foreach (var r in t.Checks)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"\nRule `{r.Name}`: `{r.Expression}`\n");
                }

                if (t.Seed.Count > 0)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"\nSeed rows: {t.Seed.Count}.\n");
                }
            }
        }

        return sb.ToString();
    }

    private static string Erd(Model model)
    {
        var sb = new StringBuilder(Header);
        sb.Append(CultureInfo.InvariantCulture, $"# Entity-relationship diagrams\n\nModel version `{model.Version}` — **PARTIAL (M1 increment A)**. Solid lines: enforced foreign keys. Dotted lines: logical references.\n");
        foreach (var area in model.Tables.Select(t => t.Area).Distinct())
        {
            var tables = model.Tables.Where(t => t.Area == area).ToList();
            sb.Append(CultureInfo.InvariantCulture, $"\n## {area}\n\n```mermaid\nerDiagram\n");
            foreach (var t in tables)
            {
                sb.Append(CultureInfo.InvariantCulture, $"    {Ent(t.QualifiedName)} {{\n");
                foreach (var c in t.Columns)
                {
                    var key = t.PrimaryKey.Contains(c.Name) ? " PK" : t.ForeignKeys.Any(f => f.Columns.Contains(c.Name)) ? " FK" : string.Empty;
                    sb.Append(CultureInfo.InvariantCulture, $"        {c.Type.ToString().ToLowerInvariant()} {c.Name}{key}\n");
                }

                sb.Append("    }\n");
            }

            foreach (var t in tables)
            {
                foreach (var fk in t.ForeignKeys)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"    {Ent(fk.RefTable)} ||--o{{ {Ent(t.QualifiedName)} : \"{string.Join(",", fk.Columns)}\"\n");
                }

                foreach (var c in t.Columns.Where(c => c.LogicalRef is not null))
                {
                    sb.Append(CultureInfo.InvariantCulture, $"    {Ent(c.LogicalRef!)} ||..o{{ {Ent(t.QualifiedName)} : \"{c.Name}\"\n");
                }
            }

            sb.Append("```\n");
        }

        return sb.ToString();
    }

    private static string Ent(string qualified) => qualified.Replace('.', '_');

    private static string TypeName(Column c) => c.Type switch
    {
        ColType.Text or ColType.Code => $"{c.Type.ToString().ToLowerInvariant()}({c.Length})",
        ColType.Decimal => $"decimal({c.Precision},{c.Scale})",
        ColType.TimestampUtc => "timestamp UTC",
        _ => c.Type.ToString().ToLowerInvariant(),
    };

    private static string DefaultName(DefaultValue? d) => d switch
    {
        null => string.Empty,
        NowUtcDefault => "now (UTC)",
        LiteralDefault { Value: bool b } => b ? "true" : "false",
        LiteralDefault { Value: IFormattable f } => f.ToString(null, CultureInfo.InvariantCulture),
        LiteralDefault l => l.Value.ToString() ?? string.Empty,
        _ => string.Empty,
    };
}
