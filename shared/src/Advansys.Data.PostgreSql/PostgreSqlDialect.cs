namespace Advansys.Data.PostgreSql;

/// <summary>PostgreSQL dialect: named <c>@p</c> parameters (Npgsql), LIMIT/OFFSET, RETURNING, FOR UPDATE SKIP LOCKED.</summary>
public sealed class PostgreSqlDialect : ISqlDialect
{
    /// <summary>Gets the shared instance.</summary>
    public static PostgreSqlDialect Instance { get; } = new();

    /// <inheritdoc/>
    public DbProviderKind Kind => DbProviderKind.PostgreSql;

    /// <inheritdoc/>
    public char ParameterMarker => '@';

    /// <inheritdoc/>
    public bool PositionalParameters => false;

    /// <inheritdoc/>
    public string BoolLiteral(bool value) => value ? "true" : "false";

    /// <inheritdoc/>
    public string Page(string orderedSql, string offsetParameter, string limitParameter)
        => $"{orderedSql} LIMIT @{limitParameter} OFFSET @{offsetParameter}";

    /// <inheritdoc/>
    public string InsertReturningId(string insertSql, string idColumn) => $"{insertSql} RETURNING {idColumn}";

    /// <inheritdoc/>
    public string ClaimRows(ClaimSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        string keys = string.Join(", ", spec.KeyColumns);
        string keyTuple = spec.KeyColumns.Count == 1 ? keys : $"({keys})";

        // The inner SELECT locks candidate rows and skips rows another worker holds, so concurrent
        // claimers never block each other or take the same row. attempt_count supports poison-row limits.
        return $"""
            UPDATE {spec.Table}
               SET status = '{spec.ClaimedStatus}',
                   picked_by = @claim_worker,
                   picked_at_utc = @claim_now,
                   attempt_count = attempt_count + 1
             WHERE {keyTuple} IN (
                   SELECT {keys}
                     FROM {spec.Table}
                    WHERE {spec.Filter}
                    ORDER BY {spec.OrderBy}
                    LIMIT @claim_limit
                      FOR UPDATE SKIP LOCKED)
            RETURNING {string.Join(", ", spec.ReturnColumns)}
            """;
    }
}
