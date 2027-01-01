using Moonwell.MapFiles;
using MoonwellEditor.Files;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// The texts of the settings, each of which World Editor keeps in the map's strings, with only the number of its entry in the file that has
/// the setting. An entry stays the place of its text as long as nothing else has the same one; a text without an entry gets a new one,
/// and none is no entry.
/// </summary>
internal static class SettingStrings
{
    /// <summary>Changes a text, and gives what the file with the setting is to have for it.</summary>
    /// <param name="map">The open map.</param>
    /// <param name="edit">The edit, which takes the change of an entry.</param>
    /// <param name="had">What the file has; empty for nothing.</param>
    /// <param name="text">The text now.</param>
    public static string Put(OpenMap map, Edit edit, string had, string text)
    {
        if (WtsFile.TriggerString(had) is { } number && map.Strings.Get(number) is { } old
            && (old == text || (!map.Strings.ReadOnly && IsAlone(map, number) && map.Strings.Set(edit, number, text))))
        {
            return text.Length == 0 ? "" : had;
        }

        return text.Length == 0 ? text : map.Strings.Add(edit, text) ?? text;
    }

    // Whether one place names an entry. The script does not count where it has the name of a player again.
    private static bool IsAlone(OpenMap map, int number)
    {
        var objects = map.Part<ObjectsPart>();
        return objects.UsesOf(number) + objects.UsesElsewhere(number, copies: false) == 1;
    }
}
