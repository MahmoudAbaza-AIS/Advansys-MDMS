using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Advansys.Mdms.DbModel;

/// <summary>Checks the portability rules of the model; generation fails on any violation.</summary>
public static partial class ModelValidator
{
    /// <summary>Longest identifier allowed (Oracle compatibility).</summary>
    public const int MaxIdentifier = 30;

    /// <summary>Validates the model and throws with every problem found.</summary>
    public static void Validate(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var errors = new List<string>();
        var names = new HashSet<string>();
        foreach (var t in model.Tables)
        {
            if (!names.Add(t.QualifiedName))
            {
                errors.Add($"{t.QualifiedName}: duplicate table.");
            }

            if (t.Schema is not ("hes" or "mdm"))
            {
                errors.Add($"{t.QualifiedName}: schema must be hes or mdm.");
            }

            CheckName(errors, t.QualifiedName, t.Name);
            if (t.PrimaryKey.Count == 0)
            {
                errors.Add($"{t.QualifiedName}: no primary key.");
            }

            var cols = new HashSet<string>();
            foreach (var c in t.Columns)
            {
                if (!cols.Add(c.Name))
                {
                    errors.Add($"{t.QualifiedName}.{c.Name}: duplicate column.");
                }

                CheckName(errors, t.QualifiedName, c.Name);
                if (c.Type == ColType.TimestampUtc && !c.Name.EndsWith("_utc", StringComparison.Ordinal))
                {
                    errors.Add($"{t.QualifiedName}.{c.Name}: UTC timestamps must end in _utc.");
                }

                if (c.Type is ColType.Text or ColType.Code && c.Length <= 0)
                {
                    errors.Add($"{t.QualifiedName}.{c.Name}: text needs a length.");
                }

                if (c.Default is LiteralDefault { Value: string s } && s.Length == 0)
                {
                    errors.Add($"{t.QualifiedName}.{c.Name}: empty-string defaults are not portable (Oracle stores NULL).");
                }
            }

            foreach (var k in t.PrimaryKey.Concat(t.Uniques.SelectMany(u => u.Columns)).Concat(t.Indexes.SelectMany(i => i.Columns)).Concat(t.ForeignKeys.SelectMany(f => f.Columns)))
            {
                if (!cols.Contains(k))
                {
                    errors.Add($"{t.QualifiedName}: key or index column {k} does not exist.");
                }
            }

            if (t.Partition is { } p)
            {
                var pc = t.Columns.FirstOrDefault(c => c.Name == p.Column);
                if (pc is null || pc.Type is not (ColType.Date or ColType.TimestampUtc))
                {
                    errors.Add($"{t.QualifiedName}: partition column must be a date or UTC timestamp.");
                }

                if (!t.PrimaryKey.Contains(p.Column))
                {
                    errors.Add($"{t.QualifiedName}: primary key must include partition column {p.Column}.");
                }

                foreach (var u in t.Uniques.Where(u => !u.Columns.Contains(p.Column)))
                {
                    errors.Add($"{t.QualifiedName}: unique {u.Name} must include partition column {p.Column}.");
                }

                if (t.ForeignKeys.Count > 0 && t.Schema == "hes")
                {
                    errors.Add($"{t.QualifiedName}: landing tables keep logical references only.");
                }
            }

            foreach (var fk in t.ForeignKeys)
            {
                var target = model.Tables.FirstOrDefault(x => x.QualifiedName == fk.RefTable);
                if (target is null)
                {
                    errors.Add($"{t.QualifiedName}: foreign key to unknown table {fk.RefTable}.");
                }
                else if (model.Tables.IndexOf(target) > model.Tables.IndexOf(t))
                {
                    errors.Add($"{t.QualifiedName}: referenced table {fk.RefTable} must be defined first.");
                }
                else if (target.Partition is not null)
                {
                    errors.Add($"{t.QualifiedName}: enforced foreign keys to partitioned {fk.RefTable} are not portable; use a logical reference.");
                }
            }

            foreach (var row in t.Seed)
            {
                foreach (var kv in row.Values.Where(kv => !cols.Contains(kv.Key)))
                {
                    errors.Add($"{t.QualifiedName}: seed column {kv.Key} does not exist.");
                }

                foreach (var key in row.KeyColumns.Where(k => row.Values.All(v => v.Key != k)))
                {
                    errors.Add($"{t.QualifiedName}: seed key {key} has no value.");
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException("Model validation failed:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }
    }

    /// <summary>Returns a constraint or object name no longer than <see cref="MaxIdentifier"/>, shortened deterministically.</summary>
    public static string ShortName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length <= MaxIdentifier)
        {
            return name;
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(name)))[..8];
        return $"{name[..(MaxIdentifier - 9)]}_{hash}";
    }

    private static void CheckName(List<string> errors, string where, string name)
    {
        if (name.Length > MaxIdentifier)
        {
            errors.Add($"{where}: identifier {name} is longer than {MaxIdentifier} characters.");
        }

        if (!SnakeCase().IsMatch(name))
        {
            errors.Add($"{where}: identifier {name} must be lower-case snake_case.");
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex SnakeCase();
}
