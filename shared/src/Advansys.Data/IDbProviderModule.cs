using System.Data.Common;

namespace Advansys.Data;

/// <summary>A provider module: connection factory, dialect and bulk loader for one database provider.</summary>
public interface IDbProviderModule
{
    /// <summary>Gets the provider this module serves.</summary>
    DbProviderKind Kind { get; }

    /// <summary>Gets the dialect for this provider.</summary>
    ISqlDialect Dialect { get; }

    /// <summary>Creates an unopened connection.</summary>
    DbConnection CreateConnection(string connectionString);

    /// <summary>Loads rows in bulk into one table using the provider's fastest path.</summary>
    Task<long> BulkLoadAsync(
        DbConnection connection,
        DbTransaction? transaction,
        BulkTable table,
        IEnumerable<object?[]> rows,
        CancellationToken cancellationToken);

    /// <summary>Splits a script produced by the SQL generator into batches the provider can execute.</summary>
    IReadOnlyList<string> SplitScript(string script);

    /// <summary>Lets the provider adjust a command parameter for special values (for example <see cref="SqlJson"/>). Default: nothing.</summary>
    void PrepareParameter(DbParameter parameter, object? value)
    {
    }

    /// <summary>Lets the provider adjust a command after its text and parameters are set (for example Oracle
    /// <c>BindByName</c>). Default: nothing.</summary>
    void PrepareCommand(DbCommand command)
    {
    }
}

/// <summary>Portable column types for bulk loading.</summary>
public enum BulkColumnType
{
    /// <summary>64-bit integer.</summary>
    Int64,

    /// <summary>32-bit integer.</summary>
    Int32,

    /// <summary>16-bit integer.</summary>
    Int16,

    /// <summary>Exact decimal.</summary>
    Decimal,

    /// <summary>Unicode text.</summary>
    Text,

    /// <summary>Calendar date without time.</summary>
    Date,

    /// <summary>UTC timestamp.</summary>
    TimestampUtc,

    /// <summary>Boolean.</summary>
    Boolean,
}

/// <summary>A column of a bulk load.</summary>
/// <param name="Name">Column name.</param>
/// <param name="Type">Portable column type.</param>
public sealed record BulkColumn(string Name, BulkColumnType Type);

/// <summary>Target of a bulk load.</summary>
/// <param name="Table">Qualified table name.</param>
/// <param name="Columns">Columns in the order values are supplied.</param>
public sealed record BulkTable(string Table, IReadOnlyList<BulkColumn> Columns);
