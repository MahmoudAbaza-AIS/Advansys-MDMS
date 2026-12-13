namespace Advansys.Data;

/// <summary>Splits generated SQL scripts into executable batches. Shared by provider modules (and ODBC, which
/// executes another provider's scripts).</summary>
public static class ScriptSplitter
{
    /// <summary>Splits on lines that consist only of <paramref name="separator"/> (for example <c>GO</c> or <c>/</c>),
    /// ignoring case and surrounding white space. Batches holding only comments or blank lines are dropped.</summary>
    public static IReadOnlyList<string> SplitOnSeparatorLines(string script, string separator)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentException.ThrowIfNullOrWhiteSpace(separator);
        var batches = new List<string>();
        var current = new List<string>();
        foreach (var line in script.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            if (string.Equals(line.Trim(), separator, StringComparison.OrdinalIgnoreCase))
            {
                Flush(current, batches);
                continue;
            }

            current.Add(line);
        }

        Flush(current, batches);
        return batches;
    }

    /// <summary>Splits on a marker string (for example the PostgreSQL generator's <c>-- @@batch</c> comment).
    /// Batches holding only comments or blank lines are dropped.</summary>
    public static IReadOnlyList<string> SplitOnMarker(string script, string marker)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentException.ThrowIfNullOrWhiteSpace(marker);
        return script
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split(marker, StringSplitOptions.None)
            .Select(b => b.Trim())
            .Where(HasStatement)
            .ToList();
    }

    /// <summary>Returns whether a batch contains anything other than line comments and white space.</summary>
    public static bool HasStatement(string batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return batch.Split('\n').Any(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith("--", StringComparison.Ordinal));
    }

    private static void Flush(List<string> lines, List<string> batches)
    {
        var batch = string.Join('\n', lines).Trim();
        if (HasStatement(batch))
        {
            batches.Add(batch);
        }

        lines.Clear();
    }
}
