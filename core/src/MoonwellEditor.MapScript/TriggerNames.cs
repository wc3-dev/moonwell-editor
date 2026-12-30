using System.Text;
using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The names World Editor's script gives what a map has, as triggers use them: <c>gg_unit_hfoo_0001</c> (the type and the
/// creation number), <c>gg_rct_Spawn_Point</c> (the region's name). A type's id can have any sign, a name only letters, digits and
/// <c>_</c>.
/// </summary>
public static partial class TriggerNames
{
    /// <summary>A placed unit's name.</summary>
    public static string Unit(string typeId, int creationNumber) => $"gg_unit_{Type(typeId)}_{creationNumber:D4}";

    /// <summary>A placed item's name.</summary>
    public static string Item(string typeId, int creationNumber) => $"gg_item_{Type(typeId)}_{creationNumber:D4}";

    /// <summary>A placed destructable's name.</summary>
    public static string Destructable(string typeId, int creationNumber) => $"gg_dest_{Type(typeId)}_{creationNumber:D4}";

    /// <summary>The id of a type as the name of a placed one has it: with a <c>_</c> for each sign.</summary>
    public static string Type(string id) => Sign().Replace(id, "_");

    /// <summary>A region's name.</summary>
    public static string Region(string name) => "gg_rct_" + Identifier(name);

    /// <summary>A camera's name.</summary>
    public static string Camera(string name) => "gg_cam_" + Identifier(name);

    /// <summary>What a sound's name starts with. The map's file has the whole of it.</summary>
    public const string SoundPrefix = "gg_snd_";

    /// <summary>A sound's name, of which only the letters, the digits and <c>_</c> count, as in World Editor.</summary>
    public static string Sound(string name) => SoundPrefix + Other().Replace(name, "").TrimEnd('_');

    /// <summary>A trigger's name.</summary>
    public static string Trigger(string name) => "gg_trg_" + Identifier(name);

    /// <summary>
    /// A name as World Editor's script has it: without the spaces at its end, with a <c>_</c> for each byte, in UTF-8, of what
    /// is no letter, digit or <c>_</c>, and with a <c>u</c> behind it where it would end in a <c>_</c>, which JASS does not
    /// take. "Région" is <c>R__gion</c>, "Go!" is <c>Go_u</c>. Every trigger, region and camera of the install's maps, its
    /// campaigns among them, has the name this gives.
    /// </summary>
    public static string Identifier(string name)
    {
        var made = Other().Replace(name.TrimEnd(), match => new string('_', Encoding.UTF8.GetByteCount(match.Value)));
        return made is "" or [.., '_'] ? made + "u" : made;
    }

    /// <summary>The names of placed units, items and destructables in a text.</summary>
    public static IEnumerable<string> PlacedIn(string text) => Placed().Matches(text).Select(match => match.Value);

    [GeneratedRegex("[^A-Za-z0-9_]")]
    private static partial Regex Sign();

    [GeneratedRegex("[^A-Za-z0-9_]+")]
    private static partial Regex Other();

    [GeneratedRegex(@"(?<!\w)gg_(?:unit|item|dest)_.{4}_\d{4,}(?!\w)")]
    private static partial Regex Placed();
}
