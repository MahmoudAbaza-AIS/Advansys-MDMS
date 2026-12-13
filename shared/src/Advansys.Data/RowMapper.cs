using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Reflection;

namespace Advansys.Data;

/// <summary>
/// Maps result rows to C# records by column name: <c>read_date</c> binds to a constructor parameter or
/// property named <c>ReadDate</c>/<c>readDate</c>. Converts provider types to the declared CLR type
/// (for example Oracle NUMBER to long, DateTime to DateOnly, UTC kind on timestamps).
/// </summary>
public static class RowMapper
{
    private static readonly ConcurrentDictionary<Type, ConstructorInfo> Ctors = new();

    /// <summary>Normalises a column or member name for matching: lower case without underscores.</summary>
    public static string Normalise(string name) => name.Replace("_", string.Empty, StringComparison.Ordinal).ToLowerInvariant();

    /// <summary>Maps the current row of <paramref name="reader"/> to <typeparamref name="T"/>.</summary>
    public static T Map<T>(DbDataReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var type = typeof(T);
        if (IsScalar(type))
        {
            return (T)Convert(reader.IsDBNull(0) ? null : reader.GetValue(0), type)!;
        }

        var ctor = Ctors.GetOrAdd(type, t => t.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First());
        var columns = new Dictionary<string, int>(reader.FieldCount);
        for (int i = 0; i < reader.FieldCount; i++)
        {
            columns[Normalise(reader.GetName(i))] = i;
        }

        var parameters = ctor.GetParameters();
        var args = new object?[parameters.Length];
        for (int p = 0; p < parameters.Length; p++)
        {
            var param = parameters[p];
            if (columns.TryGetValue(Normalise(param.Name!), out int ordinal))
            {
                args[p] = Convert(reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal), param.ParameterType);
            }
            else if (param.HasDefaultValue)
            {
                args[p] = param.DefaultValue;
            }
            else
            {
                throw new InvalidOperationException($"Column for '{param.Name}' of {type.Name} is missing from the result.");
            }
        }

        var instance = ctor.Invoke(args);
        if (parameters.Length == 0)
        {
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(x => x.CanWrite))
            {
                if (columns.TryGetValue(Normalise(prop.Name), out int ordinal))
                {
                    prop.SetValue(instance, Convert(reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal), prop.PropertyType));
                }
            }
        }

        return (T)instance;
    }

    /// <summary>Converts a provider value to <paramref name="target"/>.</summary>
    public static object? Convert(object? value, Type target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var underlying = Nullable.GetUnderlyingType(target);
        if (value is null or DBNull)
        {
            if (target.IsValueType && underlying is null)
            {
                throw new InvalidCastException($"NULL cannot be assigned to non-nullable {target.Name}.");
            }

            return null;
        }

        var t = underlying ?? target;
        if (t.IsInstanceOfType(value))
        {
            return value is DateTime dt && t == typeof(DateTime) ? DateTime.SpecifyKind(dt, dt.Kind == DateTimeKind.Unspecified ? DateTimeKind.Utc : dt.Kind) : value;
        }

        if (t == typeof(DateOnly))
        {
            return value switch
            {
                DateTime d => DateOnly.FromDateTime(d),
                DateTimeOffset o => DateOnly.FromDateTime(o.UtcDateTime),
                _ => DateOnly.Parse(value.ToString()!, CultureInfo.InvariantCulture),
            };
        }

        if (t == typeof(DateTime) && value is DateTimeOffset dto)
        {
            return dto.UtcDateTime;
        }

        if (t == typeof(DateTimeOffset) && value is DateTime dt2)
        {
            return new DateTimeOffset(DateTime.SpecifyKind(dt2, DateTimeKind.Utc));
        }

        if (t == typeof(bool))
        {
            return value switch
            {
                bool b => b,
                string s => s is "1" or "Y" or "y" || bool.Parse(s),
                _ => System.Convert.ToInt64(value, CultureInfo.InvariantCulture) != 0,
            };
        }

        if (t.IsEnum)
        {
            return value is string es ? Enum.Parse(t, es, ignoreCase: true) : Enum.ToObject(t, value);
        }

        return System.Convert.ChangeType(value, t, CultureInfo.InvariantCulture);
    }

    private static bool IsScalar(Type type)
    {
        var t = Nullable.GetUnderlyingType(type) ?? type;
        return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime)
            || t == typeof(DateOnly) || t == typeof(DateTimeOffset) || t == typeof(Guid);
    }
}
