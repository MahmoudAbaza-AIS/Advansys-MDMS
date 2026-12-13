using System.Data;

namespace Advansys.Data;

/// <summary>
/// A NULL parameter value that remembers its CLR type, so providers that need a parameter type for NULL
/// (PostgreSQL: <c>@x IS NULL OR col = @x</c>) receive one. Created automatically for null properties of
/// anonymous parameter objects; use <see cref="Of{T}"/> for dictionary parameters.
/// </summary>
/// <param name="Type">The declared CLR type.</param>
public sealed record TypedNull(Type Type)
{
    /// <summary>Returns the value, or a typed NULL when it is null.</summary>
    public static object Of<T>(T value) => value is null ? new TypedNull(typeof(T)) : value;

    /// <summary>Maps the CLR type to a <see cref="DbType"/>, or null when unknown.</summary>
    public DbType? DbType => (Nullable.GetUnderlyingType(this.Type) ?? this.Type) switch
    {
        var t when t == typeof(string) => System.Data.DbType.String,
        var t when t == typeof(long) => System.Data.DbType.Int64,
        var t when t == typeof(int) => System.Data.DbType.Int32,
        var t when t == typeof(short) => System.Data.DbType.Int16,
        var t when t == typeof(decimal) => System.Data.DbType.Decimal,
        var t when t == typeof(bool) => System.Data.DbType.Boolean,
        var t when t == typeof(DateOnly) => System.Data.DbType.Date,
        var t when t == typeof(DateTime) => System.Data.DbType.DateTime,
        var t when t == typeof(DateTimeOffset) => System.Data.DbType.DateTimeOffset,
        var t when t == typeof(Guid) => System.Data.DbType.Guid,
        _ => null,
    };
}
