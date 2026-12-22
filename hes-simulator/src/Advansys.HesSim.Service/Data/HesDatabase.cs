using Advansys.Data;
using Advansys.Data.PostgreSql;
using Advansys.Data.SqlServer;
using Advansys.HesSim.Options;

namespace Advansys.HesSim.Data;

/// <summary>
/// Selects the simulator's data provider from <c>Simulator:Database:Provider</c>, using the same
/// <c>Advansys.Data</c> provider modules as the MDMS backend (decision 16; ADR-0009 item c).
/// </summary>
public static class HesDatabase
{
    /// <summary>Provider names accepted in <c>Simulator:Database:Provider</c>.</summary>
    public static IReadOnlyList<string> Supported { get; } = ["PostgreSql", "SqlServer"];

    /// <summary>Creates the provider module for a provider name.</summary>
    /// <exception cref="NotSupportedException">The provider is not one of <see cref="Supported"/>.</exception>
    public static IDbProviderModule Module(string provider) => provider?.Trim().ToUpperInvariant() switch
    {
        "POSTGRESQL" => new PostgreSqlModule(),
        "SQLSERVER" => new SqlServerModule(),
        _ => throw new NotSupportedException(
            $"Simulator:Database:Provider '{provider}' is not supported by the HES simulator. Use one of: {string.Join(", ", Supported)}. " +
            "Oracle and ODBC are not offered for the simulator (Oracle: Q-09)."),
    };

    /// <summary>Creates the database access object from the simulator database options.</summary>
    public static SqlDb Create(DatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new SqlDb(Module(options.Provider), options.ConnectionString!, options.CommandTimeoutSeconds);
    }
}
