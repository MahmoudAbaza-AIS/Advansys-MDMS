using System.Text.RegularExpressions;

namespace Advansys.Data.SqlServer;

/// <summary>
/// SQL Server dialect: native <c>@name</c> parameters, OFFSET/FETCH paging, <c>OUTPUT INSERTED</c> for generated ids,
/// claims through a <c>READPAST</c> candidate CTE plus an <c>UPDATE … WITH (ROWLOCK, READPAST)</c>, booleans as <c>1</c>/<c>0</c>.
/// </summary>
public sealed partial class SqlServerDialect : ISqlDialect
{
    /// <summary>Gets the shared instance.</summary>
    public static SqlServerDialect Instance { get; } = new();

    /// <inheritdoc/>
    public DbProviderKind Kind => DbProviderKind.SqlServer;

    /// <inheritdoc/>
    public char ParameterMarker => '@';

    /// <inheritdoc/>
    public bool PositionalParameters => false;

    /// <inheritdoc/>
    public string BoolLiteral(bool value) => value ? "1" : "0";

    /// <inheritdoc/>
    public string Page(string orderedSql, string offsetParameter, string limitParameter)
        => $"{orderedSql} OFFSET @{offsetParameter} ROWS FETCH NEXT @{limitParameter} ROWS ONLY";

    /// <inheritdoc/>
    /// <remarks>
    /// Places <c>OUTPUT INSERTED.id</c> after the column list. Plain <c>OUTPUT</c> (without <c>INTO</c>) is refused by
    /// SQL Server on tables with enabled triggers; the generated schema has none.
    /// </remarks>
    public string InsertReturningId(string insertSql, string idColumn)
    {
        ArgumentNullException.ThrowIfNull(insertSql);
        ArgumentException.ThrowIfNullOrWhiteSpace(idColumn);
        var head = InsertHead().Match(insertSql);
        if (!head.Success)
        {
            throw new ArgumentException("Expected a statement starting with INSERT INTO <table>.", nameof(insertSql));
        }

        int pos = head.Index + head.Length;
        if (pos < insertSql.Length && insertSql[pos] == '(')
        {
            pos = MatchingParen(insertSql, pos) + 1;
        }

        return $"{insertSql[..pos].TrimEnd()} OUTPUT INSERTED.{idColumn} {insertSql[pos..].TrimStart()}";
    }

    /// <inheritdoc/>
    public string ClaimRows(ClaimSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        // Two steps in one statement:
        // 1. candidate: TOP (n) keys in claim order, read WITH (READPAST) so rows another worker has claimed (X-locked,
        //    transaction still open) are skipped. Only short-lived shared locks are taken, so rows read for the sort
        //    but not chosen stay free. (A single "TOP (n) ... WITH (UPDLOCK, READPAST)" would keep update locks on
        //    every row the sort reads - on a partitioned table that is every candidate - and starve other workers.)
        // 2. the UPDATE re-reads the chosen rows WITH (ROWLOCK, READPAST) and re-checks the filter, so a row taken by
        //    another worker in between is skipped instead of claimed twice or waited for.
        // Under READ_COMMITTED_SNAPSHOT the candidate read is versioned: claims stay disjoint and non-blocking but may
        // return fewer than n rows while other claims are open.
        string output = string.Join(", ", spec.ReturnColumns.Select(c => $"inserted.{c}"));
        string keys = string.Join(", ", spec.KeyColumns);
        string join = string.Join(" AND ", spec.KeyColumns.Select(k => $"c.{k} = target.{k}"));
        return $"""
            WITH candidate AS (
                SELECT TOP (@claim_limit) {keys}
                  FROM {spec.Table} WITH (READPAST)
                 WHERE {spec.Filter}
                 ORDER BY {spec.OrderBy})
            UPDATE target
               SET status = N'{spec.ClaimedStatus.Replace("'", "''", StringComparison.Ordinal)}',
                   picked_by = @claim_worker,
                   picked_at_utc = @claim_now,
                   attempt_count = attempt_count + 1
            OUTPUT {output}
              FROM {spec.Table} AS target WITH (ROWLOCK, READPAST)
             WHERE {spec.Filter}
               AND EXISTS (SELECT 1 FROM candidate c WHERE {join});
            """;
    }

    private static int MatchingParen(string sql, int open)
    {
        int depth = 0;
        for (int i = open; i < sql.Length; i++)
        {
            switch (sql[i])
            {
                case '\'':
                case '"':
                case '[':
                    char close = sql[i] == '[' ? ']' : sql[i];
                    int end = sql.IndexOf(close, i + 1);
                    i = end < 0 ? sql.Length : end;
                    break;
                case '(':
                    depth++;
                    break;
                case ')':
                    if (--depth == 0)
                    {
                        return i;
                    }

                    break;
            }
        }

        throw new ArgumentException("Unbalanced parentheses in INSERT column list.", nameof(sql));
    }

    [GeneratedRegex(@"^\s*INSERT\s+INTO\s+[^\s(]+\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsertHead();
}
