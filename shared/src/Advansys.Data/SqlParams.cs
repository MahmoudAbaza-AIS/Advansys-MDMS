using System.Collections.Concurrent;
using System.Reflection;

namespace Advansys.Data;

/// <summary>Turns a parameter object (dictionary or anonymous object) into a name/value map.</summary>
public static class SqlParams
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Cache = new();

    /// <summary>Gets an empty parameter set.</summary>
    public static IReadOnlyDictionary<string, object?> None { get; } = new Dictionary<string, object?>();

    /// <summary>Reads parameters from <paramref name="source"/>. Property names are used verbatim (use snake_case names).</summary>
    public static IReadOnlyDictionary<string, object?> From(object? source)
    {
        switch (source)
        {
            case null:
                return None;
            case IReadOnlyDictionary<string, object?> ro:
                return ro;
            case IDictionary<string, object?> rw:
                return new Dictionary<string, object?>(rw);
        }

        var props = Cache.GetOrAdd(
            source.GetType(),
            t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead && p.GetIndexParameters().Length == 0).ToArray());
        var map = new Dictionary<string, object?>(props.Length, StringComparer.OrdinalIgnoreCase);
        foreach (var p in props)
        {
            map[p.Name] = p.GetValue(source) ?? new TypedNull(p.PropertyType);
        }

        return map;
    }
}
