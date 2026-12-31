using Moonwell.MapFiles;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// The texts of the settings, each of which World Editor keeps in the map's strings, with only the number of its entry in the file that has
/// the setting. An entry stays the place of its text as long as nothing else has the same one; a text without an entry gets a new one.
/// </summary>
internal static class SettingStrings
{
    // The files besides those of the objects that can name an entry.
    private static readonly string[] Files =
        ["war3map.w3i", "war3map.wtg", "war3map.wct", SettingFiles.Constants, SettingFiles.Interface];

    /// <summary>Changes a text, and gives what the file with the setting is to have for it.</summary>
    /// <param name="map">The open map.</param>
    /// <param name="edit">The edit, which takes the change of an entry.</param>
    /// <param name="had">What the file has; empty for nothing.</param>
    /// <param name="text">The text now.</param>
    /// <param name="own">Whether the text can stand in the file itself.</param>
    public static string Put(OpenMap map, Edit edit, string had, string text, bool own = false)
    {
        if (WtsFile.TriggerString(had) is { } number && map.Strings.Get(number) is { } old
            && (old == text || (!map.Strings.ReadOnly && UsesOf(map, number) == 1 && map.Strings.Set(edit, number, text))))
        {
            return had;
        }

        return own || text.Length == 0 ? text : map.Strings.Add(edit, text) ?? text;
    }

    // How many places name an entry. The script has each name of a player, and of a trigger's text, again, so it counts only where the map
    // has no triggers beside it.
    private static int UsesOf(OpenMap map, int number)
    {
        try
        {
            var ownScript = map.Now("war3map.wtg") == null ? ScriptFile.Names.Where(name => map.Store.IsArchive || !name.Contains('\\')) : [];
            var objects = map.Part<ObjectsPart>();
            return objects.UsesOf(number) + (objects.SoundNames(number) ? 1 : 0)
                + Files.Concat(ownScript).Select(map.Now).OfType<byte[]>().Sum(bytes => MapStrings.EntriesIn(bytes).Count(entry => entry == number));
        }
        catch (RefusedException)
        {
            // One that another program holds could have it too.
            return int.MaxValue;
        }
    }
}
