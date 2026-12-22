using Advansys.Data;
using Advansys.HesSim.Data;
using Advansys.HesSim.Options;

namespace Advansys.HesSim.Tests;

/// <summary><c>Simulator:Database:Provider</c> selects the same Advansys.Data modules as the backend (ADR-0009 item c).</summary>
public sealed class ProviderSelectionTests
{
    [Theory]
    [InlineData("PostgreSql", DbProviderKind.PostgreSql)]
    [InlineData("postgresql", DbProviderKind.PostgreSql)]
    [InlineData("SqlServer", DbProviderKind.SqlServer)]
    [InlineData(" SQLSERVER ", DbProviderKind.SqlServer)]
    public void Provider_name_selects_the_matching_module(string name, DbProviderKind kind)
        => Assert.Equal(kind, HesDatabase.Module(name).Dialect.Kind);

    [Theory]
    [InlineData("Oracle")]
    [InlineData("Odbc")]
    [InlineData("MySql")]
    [InlineData("")]
    public void Unsupported_provider_is_refused_with_the_supported_list(string name)
    {
        var ex = Assert.Throws<NotSupportedException>(() => HesDatabase.Module(name));
        Assert.Contains("PostgreSql, SqlServer", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_uses_the_configured_provider_and_command_timeout()
    {
        var db = HesDatabase.Create(new DatabaseOptions { Provider = "SqlServer", ConnectionString = "Server=localhost;Database=x;User ID=u;Password=p", CommandTimeoutSeconds = 77 });
        Assert.Equal(DbProviderKind.SqlServer, db.Module.Dialect.Kind);
        Assert.Equal(77, db.CommandTimeoutSeconds);
    }
}
