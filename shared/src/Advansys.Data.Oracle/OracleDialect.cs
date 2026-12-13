namespace Advansys.Data.Oracle;

/// <summary>
/// Oracle dialect (12c Release 2 or later): <c>:name</c> parameters (produced by <see cref="SqlParameterRewriter"/>),
/// OFFSET/FETCH paging, <c>RETURNING id INTO :returned_id</c>, claims via <c>SELECT … FOR UPDATE SKIP LOCKED</c> then
/// <c>UPDATE</c>, booleans as <c>1</c>/<c>0</c> (NUMBER(1)).
/// Runtime status: SQL text is unit-tested only. No Oracle database or driver is used by this repository
/// (open-source-only policy), so execution on Oracle is BLOCKED until a site provides both.
/// </summary>
public sealed class OracleDialect : ISqlDialect
{
    /// <summary>Name of the output bind that receives generated ids.</summary>
    public const string ReturnedIdBind = "returned_id";

    /// <summary>Gets the shared instance.</summary>
    public static OracleDialect Instance { get; } = new();

    /// <inheritdoc/>
    public DbProviderKind Kind => DbProviderKind.Oracle;

    /// <inheritdoc/>
    public char ParameterMarker => ':';

    /// <inheritdoc/>
    public bool PositionalParameters => false;

    /// <inheritdoc/>
    public string? ReturnedIdParameter => ReturnedIdBind;

    /// <inheritdoc/>
    public string BoolLiteral(bool value) => value ? "1" : "0";

    /// <inheritdoc/>
    public string Page(string orderedSql, string offsetParameter, string limitParameter)
        => $"{orderedSql} OFFSET @{offsetParameter} ROWS FETCH NEXT @{limitParameter} ROWS ONLY";

    /// <inheritdoc/>
    public string InsertReturningId(string insertSql, string idColumn)
    {
        ArgumentNullException.ThrowIfNull(insertSql);
        ArgumentException.ThrowIfNullOrWhiteSpace(idColumn);
        return $"{insertSql} RETURNING {idColumn} INTO @{ReturnedIdBind}";
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Oracle does not allow a row-limiting clause together with <c>FOR UPDATE</c>, so the block opens a
    /// <c>FOR UPDATE SKIP LOCKED</c> cursor and fetches at most <c>@claim_limit</c> ROWIDs (rows are locked as they
    /// are fetched; locks are held until the transaction ends), updates them with FORALL, and returns the claimed rows
    /// as an implicit result set (<c>DBMS_SQL.RETURN_RESULT</c>, Oracle 12c+), read with ExecuteReader.
    /// The claimed rows are identified by worker and claim time, both stamped by the UPDATE.
    /// </remarks>
    public string ClaimRows(ClaimSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        string status = spec.ClaimedStatus.Replace("'", "''", StringComparison.Ordinal);
        return $"""
            DECLARE
                TYPE t_rowids IS TABLE OF ROWID;
                v_rowids t_rowids;
                v_result SYS_REFCURSOR;
                CURSOR c_claim IS
                    SELECT ROWID
                      FROM {spec.Table}
                     WHERE {spec.Filter}
                     ORDER BY {spec.OrderBy}
                       FOR UPDATE SKIP LOCKED;
            BEGIN
                OPEN c_claim;
                FETCH c_claim BULK COLLECT INTO v_rowids LIMIT @claim_limit;
                CLOSE c_claim;
                FORALL i IN 1 .. v_rowids.COUNT
                    UPDATE {spec.Table}
                       SET status = '{status}',
                           picked_by = @claim_worker,
                           picked_at_utc = CAST(@claim_now AS TIMESTAMP(3)),
                           attempt_count = attempt_count + 1
                     WHERE ROWID = v_rowids(i);
                OPEN v_result FOR
                    SELECT {string.Join(", ", spec.ReturnColumns)}
                      FROM {spec.Table}
                     WHERE status = '{status}'
                       AND picked_by = @claim_worker
                       AND picked_at_utc = CAST(@claim_now AS TIMESTAMP(3))
                     ORDER BY {spec.OrderBy};
                DBMS_SQL.RETURN_RESULT(v_result);
            END;
            """;
    }
}
