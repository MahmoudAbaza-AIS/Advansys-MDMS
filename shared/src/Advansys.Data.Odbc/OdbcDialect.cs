namespace Advansys.Data.Odbc;

/// <summary>
/// ODBC dialect: SQL fragments (paging, returning ids, claims, booleans) come from the dialect of the database behind
/// the driver; parameters are bound by position (<c>?</c>) through <see cref="SqlParameterRewriter"/>.
/// ODBC is verified only per documented driver/database pair; it is not proof of native-provider parity.
/// </summary>
public sealed class OdbcDialect : ISqlDialect
{
    /// <summary>Initializes a new instance of the <see cref="OdbcDialect"/> class.</summary>
    /// <param name="target">Dialect of the database the ODBC driver connects to.</param>
    public OdbcDialect(ISqlDialect target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.PositionalParameters || target.Kind == DbProviderKind.Odbc)
        {
            throw new ArgumentException("The target dialect must be a native (named-parameter) dialect.", nameof(target));
        }

        if (target.ReturnedIdParameter is not null)
        {
            throw new ArgumentException($"{target.Kind} returns generated ids through output binds, which this ODBC path does not support.", nameof(target));
        }

        this.Target = target;
    }

    /// <summary>Gets the dialect of the database behind the driver.</summary>
    public ISqlDialect Target { get; }

    /// <inheritdoc/>
    public DbProviderKind Kind => DbProviderKind.Odbc;

    /// <inheritdoc/>
    public char ParameterMarker => '?';

    /// <inheritdoc/>
    public bool PositionalParameters => true;

    /// <inheritdoc/>
    public string BoolLiteral(bool value) => this.Target.BoolLiteral(value);

    /// <inheritdoc/>
    public string Page(string orderedSql, string offsetParameter, string limitParameter) => this.Target.Page(orderedSql, offsetParameter, limitParameter);

    /// <inheritdoc/>
    public string InsertReturningId(string insertSql, string idColumn) => this.Target.InsertReturningId(insertSql, idColumn);

    /// <inheritdoc/>
    public string ClaimRows(ClaimSpec spec) => this.Target.ClaimRows(spec);
}
