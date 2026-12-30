using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;

namespace MoonwellEditor.Terrain;

/// <summary>
/// Copies of what War3Net reads the map's files into. Nothing of the open map is changed in place, as an undo gives back what
/// was there: a copy is changed, which then takes its place.
/// </summary>
internal static class Copies
{
    private static readonly Func<object, object> Shallow = typeof(object)
        .GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!
        .CreateDelegate<Func<object, object>>();

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Properties = new();
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Lists = new();

    /// <summary>
    /// A copy with lists of its own. What is in them is shared with the original: put a copy of it there instead of changing it.
    /// </summary>
    public static T Of<T>(T original)
        where T : class
    {
        var copy = Shallow(original);
        foreach (var list in Lists.GetOrAdd(original.GetType(), type => [.. type.GetProperties().Where(IsList)]))
        {
            if (list.GetValue(original) is { } items)
            {
                list.SetValue(copy, Activator.CreateInstance(list.PropertyType, items));
            }
        }

        return (T)copy;
    }

    /// <summary>Whether two hold the same, down to what is in their lists.</summary>
    public static bool Same(object? one, object? other)
    {
        if (ReferenceEquals(one, other) || Equals(one, other))
        {
            return true;
        }

        if (one == null || other == null || one.GetType() != other.GetType() || one is string || one.GetType().IsValueType)
        {
            return false;
        }

        if (one is IList first && other is IList second)
        {
            return first.Count == second.Count
                && Enumerable.Range(0, first.Count).All(index => Same(first[index], second[index]));
        }

        var properties = Properties.GetOrAdd(one.GetType(), type => [.. type.GetProperties().Where(each => each.CanWrite)]);
        return properties.Length > 0 && properties.All(property => Same(property.GetValue(one), property.GetValue(other)));
    }

    private static bool IsList(PropertyInfo property) =>
        property.CanWrite && property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(List<>);
}
