using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// Which destructables a map's script makes. The game makes a destructable from <c>war3map.doo</c>, unless its state there
/// says that it is neither visible nor solid: World Editor marks so each one its script makes, one that drops items or that a
/// trigger names (every one in the install's maps). One that is not marked and is in the script too would stand there twice.
/// </summary>
public static class ScriptMade
{
    private const DoodadState Standing = DoodadState.Normal | DoodadState.NonSolidVisible;

    /// <summary>Whether a destructable is marked as the script's to make.</summary>
    public static bool Is(DoodadData destructable) => (destructable.State & Standing) == 0;

    /// <summary>Marks a destructable as the script's to make, or as the game's.</summary>
    public static void Set(DoodadData destructable, bool made)
    {
        if (made != Is(destructable))
        {
            destructable.State = made ? destructable.State & ~Standing : destructable.State | DoodadState.Normal;
        }
    }

    /// <summary>
    /// Marks each destructable that drops items or that a trigger names, and takes the mark from any other. Only one that was
    /// marked in the file before, for neither reason, keeps it.
    /// </summary>
    /// <param name="now">The placed doodads and destructables as they are saved, with the marks they were edited with.</param>
    /// <param name="before">The same as they were last saved; null for none.</param>
    /// <param name="named">The names of the placed things the script needs a variable for.</param>
    /// <param name="namedBefore">Those it had one for when it was last saved.</param>
    /// <param name="isDestructable">Whether a type is a destructable's: the game always makes a doodad itself.</param>
    /// <returns>True when a mark changed.</returns>
    internal static bool Mark(
        MapDoodads now,
        MapDoodads? before,
        IReadOnlySet<string> named,
        IReadOnlySet<string> namedBefore,
        Func<string, bool> isDestructable)
    {
        // Two of a type can have one number in a damaged map; either stands for both then.
        var was = new Dictionary<string, DoodadData>(StringComparer.Ordinal);
        foreach (var each in before?.Doodads ?? [])
        {
            was[NameOf(each)] = each;
        }

        var changed = false;
        foreach (var each in now.Doodads)
        {
            var name = NameOf(each);
            var made = ItemDrops.Any(each) || named.Contains(name);
            if (made != Is(each) && (made || !ForItself(name)) && isDestructable(each.TypeId.ToRawcode()))
            {
                Set(each, made);
                changed = true;
            }
        }

        return changed;

        bool ForItself(string name) =>
            was.TryGetValue(name, out var old) && Is(old) && !ItemDrops.Any(old) && !namedBefore.Contains(name);
    }

    /// <summary>A destructable's name in the script.</summary>
    internal static string NameOf(DoodadData destructable) =>
        TriggerNames.Destructable(destructable.TypeId.ToRawcode(), destructable.CreationNumber);
}
