namespace Advansys.Data;

/// <summary>
/// Provider-specific SQL fragments. Application SQL is written once with <c>@name</c> parameters and
/// portable syntax; everything that differs between providers is requested from the dialect.
/// </summary>
public interface ISqlDialect
{
    /// <summary>Gets the provider this dialect belongs to.</summary>
    DbProviderKind Kind { get; }

    /// <summary>Gets the prefix the provider uses for named parameters (<c>@</c> or <c>:</c>), or <c>?</c> for positional.</summary>
    char ParameterMarker { get; }

    /// <summary>Gets a value indicating whether parameters are bound by position (ODBC) instead of by name.</summary>
    bool PositionalParameters { get; }

    /// <summary>Returns the literal for a boolean value (<c>true</c>, <c>1</c>).</summary>
    string BoolLiteral(bool value);

    /// <summary>Appends a paging clause to a statement that already ends with ORDER BY.</summary>
    string Page(string orderedSql, string offsetParameter, string limitParameter);

    /// <summary>Turns an INSERT statement into one that returns the generated value of <paramref name="idColumn"/>.</summary>
    string InsertReturningId(string insertSql, string idColumn);

    /// <summary>
    /// Gets the name of the output parameter that receives the generated id when the provider returns it through a
    /// bind variable (Oracle <c>RETURNING id INTO :p</c>) instead of a result set. Default: <c>null</c> (result set).
    /// </summary>
    string? ReturnedIdParameter => null;

    /// <summary>Builds a statement that atomically claims up to <c>@claim_limit</c> rows and returns them.</summary>
    string ClaimRows(ClaimSpec spec);
}

/// <summary>
/// Describes a status-column claim: rows matching <see cref="Filter"/> move to <see cref="ClaimedStatus"/>,
/// stamped with the worker and time, without blocking or double-claiming under concurrent workers.
/// Parameters available to the generated SQL: <c>@claim_limit</c>, <c>@claim_worker</c>, <c>@claim_now</c>, plus any used in <see cref="Filter"/>.
/// </summary>
/// <param name="Table">Qualified table name, for example <c>hes.read_batch</c>.</param>
/// <param name="KeyColumns">Columns that identify a row (partition key included where needed).</param>
/// <param name="Filter">Portable predicate that selects claimable rows.</param>
/// <param name="OrderBy">Portable ORDER BY expression for fair, deterministic claiming.</param>
/// <param name="ClaimedStatus">Status literal written on claim.</param>
/// <param name="ReturnColumns">Columns returned for the claimed rows.</param>
public sealed record ClaimSpec(
    string Table,
    IReadOnlyList<string> KeyColumns,
    string Filter,
    string OrderBy,
    string ClaimedStatus,
    IReadOnlyList<string> ReturnColumns);
