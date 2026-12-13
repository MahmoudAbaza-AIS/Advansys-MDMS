using System.Collections;
using System.Text;

namespace Advansys.Data;

/// <summary>
/// Rewrites SQL written with <c>@name</c> parameters for a dialect. Skips string literals, quoted
/// identifiers and comments; expands list values (<c>IN (@ids)</c>); produces the ordered parameter
/// list for positional (ODBC) binding.
/// </summary>
public static class SqlParameterRewriter
{
    /// <summary>Result of a rewrite.</summary>
    /// <param name="Sql">SQL text for the provider.</param>
    /// <param name="Parameters">Parameters to bind, in binding order for positional dialects.</param>
    public sealed record Rewritten(string Sql, IReadOnlyList<KeyValuePair<string, object?>> Parameters);

    /// <summary>Rewrites <paramref name="sql"/> for <paramref name="dialect"/>.</summary>
    /// <exception cref="ArgumentException">A parameter referenced in the SQL has no value.</exception>
    public static Rewritten Rewrite(string sql, IReadOnlyDictionary<string, object?> values, ISqlDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(dialect);

        var lookup = new Dictionary<string, object?>(values, StringComparer.OrdinalIgnoreCase);
        var output = new StringBuilder(sql.Length + 16);
        var bound = new List<KeyValuePair<string, object?>>();
        var boundNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int i = 0;
        while (i < sql.Length)
        {
            char c = sql[i];
            if (c == '\'' || c == '"')
            {
                int end = SkipQuoted(sql, i, c);
                output.Append(sql, i, end - i);
                i = end;
                continue;
            }

            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-')
            {
                int end = sql.IndexOf('\n', i);
                end = end < 0 ? sql.Length : end;
                output.Append(sql, i, end - i);
                i = end;
                continue;
            }

            if (c == '/' && i + 1 < sql.Length && sql[i + 1] == '*')
            {
                int end = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
                end = end < 0 ? sql.Length : end + 2;
                output.Append(sql, i, end - i);
                i = end;
                continue;
            }

            // "@@" (SQL Server globals) and "::" (PostgreSQL casts) are not parameters.
            if (c == '@' && i + 1 < sql.Length && IsNameStart(sql[i + 1]) && (i == 0 || sql[i - 1] != '@'))
            {
                int start = i + 1;
                int end = start;
                while (end < sql.Length && IsNamePart(sql[end]))
                {
                    end++;
                }

                string name = sql[start..end];
                if (!lookup.TryGetValue(name, out object? value))
                {
                    throw new ArgumentException($"No value supplied for SQL parameter @{name}.", nameof(values));
                }

                if (value is IEnumerable list and not string and not byte[])
                {
                    var items = list.Cast<object?>().ToList();
                    if (items.Count == 0)
                    {
                        // An empty IN list must match nothing; NULL never equals anything.
                        output.Append("NULL");
                    }

                    for (int k = 0; k < items.Count; k++)
                    {
                        if (k > 0)
                        {
                            output.Append(", ");
                        }

                        Emit(output, bound, boundNames, dialect, $"{name}_{k}", items[k]);
                    }
                }
                else
                {
                    Emit(output, bound, boundNames, dialect, name, value);
                }

                i = end;
                continue;
            }

            output.Append(c);
            i++;
        }

        return new Rewritten(output.ToString(), bound);
    }

    private static void Emit(
        StringBuilder output,
        List<KeyValuePair<string, object?>> bound,
        HashSet<string> boundNames,
        ISqlDialect dialect,
        string name,
        object? value)
    {
        if (dialect.PositionalParameters)
        {
            output.Append('?');
            bound.Add(new(name, value));
            return;
        }

        output.Append(dialect.ParameterMarker).Append(name);
        if (boundNames.Add(name))
        {
            bound.Add(new(name, value));
        }
    }

    private static int SkipQuoted(string sql, int start, char quote)
    {
        int i = start + 1;
        while (i < sql.Length)
        {
            if (sql[i] == quote)
            {
                if (i + 1 < sql.Length && sql[i + 1] == quote)
                {
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            i++;
        }

        return sql.Length;
    }

    private static bool IsNameStart(char c) => char.IsAsciiLetter(c) || c == '_';

    private static bool IsNamePart(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';
}
