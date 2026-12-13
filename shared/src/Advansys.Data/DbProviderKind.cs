namespace Advansys.Data;

/// <summary>Database providers known to the data layer. Each has its own dialect and provider module.</summary>
public enum DbProviderKind
{
    /// <summary>PostgreSQL through Npgsql (native).</summary>
    PostgreSql,

    /// <summary>Microsoft SQL Server through Microsoft.Data.SqlClient (native). Module not yet implemented.</summary>
    SqlServer,

    /// <summary>Oracle Database through Oracle.ManagedDataAccess.Core (native). Module not yet implemented.</summary>
    Oracle,

    /// <summary>Generic ODBC. Verified only per documented driver/database pair; not proof of native parity.</summary>
    Odbc,
}
