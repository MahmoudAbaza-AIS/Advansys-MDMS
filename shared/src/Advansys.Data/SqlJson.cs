namespace Advansys.Data;

/// <summary>
/// A JSON document passed as a command parameter. Sent as text; provider modules may bind it with a native JSON
/// type (PostgreSQL <c>jsonb</c>) through <see cref="IDbProviderModule.PrepareParameter"/>.
/// </summary>
/// <param name="Json">The JSON text.</param>
public sealed record SqlJson(string Json)
{
    /// <inheritdoc/>
    public override string ToString() => this.Json;
}
