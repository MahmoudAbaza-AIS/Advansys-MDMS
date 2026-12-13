using System.Globalization;
using System.Text;

namespace Advansys.Mdms.DbModel.Generation;

/// <summary>A generated file: relative path and content.</summary>
/// <param name="Path">Path relative to the output root, with forward slashes.</param>
/// <param name="Content">File content (LF line endings).</param>
public sealed record GeneratedFile(string Path, string Content);

/// <summary>
/// Base of the provider DDL generators. Output is deterministic: it depends only on the model, never on
/// the clock, machine or culture, so regenerating produces no diff unless the model changed.
/// </summary>
public abstract class DdlGenerator
{
    /// <summary>The three database roles (least privilege). Login users are created at install time, not here.</summary>
    public static readonly IReadOnlyList<(string Role, string Purpose)> DbRoles =
    [
        ("mdm_app", "MDMS API and worker: read/write mdm, read and status-update hes, insert hes uploads."),
        ("hes_writer", "HES or simulator: write the hes landing schema only."),
        ("mdm_reader", "Reporting: read mdm without personal data (masked views)."),
    ];

    /// <summary>Gets the folder name under database/generated.</summary>
    public abstract string Folder { get; }

    /// <summary>Gets the provider display name for file headers.</summary>
    public abstract string ProviderName { get; }

    /// <summary>Gets the batch separator line written between batches.</summary>
    protected abstract string Separator { get; }

    /// <summary>Generates every script for the model.</summary>
    public virtual IReadOnlyList<GeneratedFile> Generate(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return
        [
            this.File(model, "01_schemas_and_roles.sql", "Schemas and database roles", this.SchemasAndRoles(model)),
            this.File(model, "02_tables.sql", "Tables, keys, constraints, indexes and comments", this.Tables(model)),
            this.File(model, "03_partitions.sql", "Partition maintenance", this.Partitions(model)),
            this.File(model, "04_security.sql", "Grants and masked reporting views", this.Security(model)),
            this.File(model, "05_seed_reference.sql", "Reference and seed data (idempotent)", this.Seed(model)),
        ];
    }

    /// <summary>Maps a column to its provider type.</summary>
    public abstract string ColumnType(Column column);

    /// <summary>Renders a boolean literal.</summary>
    protected abstract string Bool(bool value);

    /// <summary>Renders a string literal.</summary>
    protected virtual string Str(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    /// <summary>Renders the "now in UTC" default.</summary>
    protected abstract string NowUtc { get; }

    /// <summary>Schemas and roles script body.</summary>
    protected abstract IEnumerable<string> SchemasAndRoles(Model model);

    /// <summary>Partition script body.</summary>
    protected abstract IEnumerable<string> Partitions(Model model);

    /// <summary>Security script body.</summary>
    protected abstract IEnumerable<string> Security(Model model);

    /// <summary>Clause appended to CREATE TABLE for partitioned tables.</summary>
    protected abstract string PartitionClause(Table table);

    /// <summary>Comment statements for a table and its columns.</summary>
    protected abstract IEnumerable<string> Comments(Table table);

    /// <summary>Wraps a SELECT list without FROM for providers that need it (Oracle: FROM dual).</summary>
    protected virtual string SelectNoFrom(string selectList) => $"SELECT {selectList}";

    /// <summary>Terminates a plain SQL statement.</summary>
    protected virtual string Terminate(string statement) => statement + ";";

    /// <summary>Tables script body.</summary>
    protected virtual IEnumerable<string> Tables(Model model)
    {
        foreach (var t in model.Tables)
        {
            yield return this.CreateTable(t);
            foreach (var ix in t.Indexes)
            {
                yield return this.Terminate($"CREATE INDEX {ModelValidator.ShortName(ix.Name)} ON {t.QualifiedName} ({string.Join(", ", ix.Columns)})");
            }

            foreach (var c in this.Comments(t))
            {
                yield return c;
            }
        }
    }

    /// <summary>Builds CREATE TABLE.</summary>
    protected virtual string CreateTable(Table t)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"CREATE TABLE {t.QualifiedName} (\n");
        var lines = new List<string>();
        foreach (var c in t.Columns)
        {
            var line = $"    {c.Name} {this.ColumnType(c)}";
            if (c.Default is { } d)
            {
                line += " DEFAULT " + this.DefaultSql(d);
            }

            if (!c.Nullable)
            {
                line += " NOT NULL";
            }

            lines.Add(line);
        }

        lines.Add($"    CONSTRAINT {ModelValidator.ShortName("pk_" + t.Name)} PRIMARY KEY ({string.Join(", ", t.PrimaryKey)})");
        foreach (var u in t.Uniques)
        {
            lines.Add($"    CONSTRAINT {ModelValidator.ShortName(u.Name)} UNIQUE ({string.Join(", ", u.Columns)})");
        }

        foreach (var c in t.Columns.Where(c => c.Values is { Count: > 0 }))
        {
            var list = string.Join(", ", c.Values!.Select(this.Str));
            lines.Add($"    CONSTRAINT {ModelValidator.ShortName($"ck_{t.Name}_{c.Name}")} CHECK ({c.Name} IN ({list}))");
        }

        foreach (var c in t.Columns.Where(c => c.Type == ColType.Bool))
        {
            var extra = this.BoolColumnCheck(c);
            if (extra is not null)
            {
                lines.Add($"    CONSTRAINT {ModelValidator.ShortName($"ck_{t.Name}_{c.Name}")} CHECK ({extra})");
            }
        }

        foreach (var c in t.Columns.Where(c => c.Type == ColType.Json))
        {
            var extra = this.JsonColumnCheck(c);
            if (extra is not null)
            {
                lines.Add($"    CONSTRAINT {ModelValidator.ShortName($"ck_{t.Name}_{c.Name}")} CHECK ({extra})");
            }
        }

        foreach (var r in t.Checks)
        {
            lines.Add($"    CONSTRAINT {ModelValidator.ShortName(r.Name)} CHECK ({this.Portable(r.Expression)})");
        }

        foreach (var fk in t.ForeignKeys)
        {
            lines.Add($"    CONSTRAINT {ModelValidator.ShortName(fk.Name)} FOREIGN KEY ({string.Join(", ", fk.Columns)}) REFERENCES {fk.RefTable} ({string.Join(", ", fk.RefColumns)})");
        }

        sb.Append(string.Join(",\n", lines));
        sb.Append("\n)");
        if (t.Partition is not null)
        {
            sb.Append(this.PartitionClause(t));
        }

        return this.Terminate(sb.ToString());
    }

    /// <summary>Extra CHECK for boolean columns (providers without a boolean type).</summary>
    protected virtual string? BoolColumnCheck(Column column) => null;

    /// <summary>Extra CHECK for JSON columns.</summary>
    protected virtual string? JsonColumnCheck(Column column) => null;

    /// <summary>Replaces {true}/{false} tokens in portable rule expressions.</summary>
    protected string Portable(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return expression.Replace("{true}", this.Bool(true), StringComparison.Ordinal).Replace("{false}", this.Bool(false), StringComparison.Ordinal);
    }

    /// <summary>Renders a default value.</summary>
    protected string DefaultSql(DefaultValue value) => value switch
    {
        NowUtcDefault => this.NowUtc,
        LiteralDefault { Value: bool b } => this.Bool(b),
        LiteralDefault { Value: string s } => this.Str(s),
        LiteralDefault { Value: IFormattable f } => f.ToString(null, CultureInfo.InvariantCulture),
        _ => throw new NotSupportedException(value.ToString()),
    };

    /// <summary>Renders a seed value.</summary>
    protected string SeedSql(SeedValue value) => value switch
    {
        SeedLiteral { Value: null } => "NULL",
        SeedLiteral { Value: bool b } => this.Bool(b),
        SeedLiteral { Value: string s } => this.Str(s),
        SeedLiteral { Value: IFormattable f } => f.ToString(null, CultureInfo.InvariantCulture),
        SeedLookup l => $"(SELECT {l.Column} FROM {l.Table} WHERE {l.KeyColumn} = {this.Str(l.KeyValue)})",
        _ => throw new NotSupportedException(value.ToString()),
    };

    /// <summary>Seed script body: INSERT ... SELECT ... WHERE NOT EXISTS, which is idempotent on every provider.</summary>
    protected virtual IEnumerable<string> Seed(Model model)
    {
        foreach (var t in model.Tables.Where(t => t.Seed.Count > 0))
        {
            foreach (var row in t.Seed)
            {
                var cols = string.Join(", ", row.Values.Select(v => v.Key));
                var vals = string.Join(", ", row.Values.Select(v => this.SeedSql(v.Value)));
                var key = string.Join(" AND ", row.KeyColumns.Select(k => $"{k} = {this.SeedSql(row.Values.First(v => v.Key == k).Value)}"));
                yield return this.Terminate($"INSERT INTO {t.QualifiedName} ({cols})\n{this.SelectNoFrom(vals)}\n WHERE NOT EXISTS (SELECT 1 FROM {t.QualifiedName} WHERE {key})");
            }
        }
    }

    /// <summary>Grants per table derived from the model.</summary>
    protected static IEnumerable<(string Privileges, string Object, string Role)> TableGrants(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        foreach (var t in model.Tables)
        {
            if (t.Schema == "hes")
            {
                yield return ("SELECT, INSERT, UPDATE", t.QualifiedName, "hes_writer");
                yield return ("SELECT, INSERT, UPDATE", t.QualifiedName, "mdm_app");
                continue;
            }

            var app = t.AppReadOnly ? "SELECT" : t.AppAppendOnly ? "SELECT, INSERT" : t.AppMayDelete ? "SELECT, INSERT, UPDATE, DELETE" : "SELECT, INSERT, UPDATE";
            yield return (app, t.QualifiedName, "mdm_app");
            switch (t.Reader)
            {
                case ReaderAccess.Full:
                    yield return ("SELECT", t.QualifiedName, "mdm_reader");
                    break;
                case ReaderAccess.Masked:
                    yield return ("SELECT", MaskedViewName(t), "mdm_reader");
                    yield return ("SELECT", MaskedViewName(t), "mdm_app");
                    break;
            }
        }
    }

    /// <summary>Name of the masked reporting view of a table.</summary>
    public static string MaskedViewName(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return $"{table.Schema}.{ModelValidator.ShortName("v_" + table.Name)}";
    }

    /// <summary>CREATE VIEW for a masked table: personal data as typed NULL, secrets omitted.</summary>
    protected string MaskedView(Table t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var cols = t.Columns
            .Where(c => c.Sensitivity != Sensitivity.Secret)
            .Select(c => c.Sensitivity == Sensitivity.Pii ? $"    CAST(NULL AS {this.ColumnType(c with { Type = c.Type == ColType.Id ? ColType.BigInt : c.Type })}) AS {c.Name}" : $"    {c.Name}");
        return this.Terminate($"CREATE VIEW {MaskedViewName(t)} AS\nSELECT\n{string.Join(",\n", cols)}\n  FROM {t.QualifiedName}");
    }

    private GeneratedFile File(Model model, string name, string title, IEnumerable<string> batches)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"-- Advansys MDMS - {name} ({this.ProviderName})\n");
        sb.Append(CultureInfo.InvariantCulture, $"-- {title}.\n");
        sb.Append("-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:\n");
        sb.Append("-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.\n");
        sb.Append(CultureInfo.InvariantCulture, $"-- Model version: {model.Version}\n");
        foreach (var batch in batches)
        {
            sb.Append('\n').Append(batch.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd()).Append('\n');
            sb.Append(this.Separator).Append('\n');
        }

        return new GeneratedFile($"{this.Folder}/{name}", sb.ToString());
    }
}
