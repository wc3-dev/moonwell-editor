namespace MoonwellEditor.Triggers;

/// <summary>What the triggers need of the map they are in: how its objects are called, its texts, and what is on it.</summary>
public interface IMapNames
{
    /// <summary>What is on the map and has a name of the user's: its regions, cameras and sounds.</summary>
    IReadOnlyList<MapThing> Things { get; }

    /// <summary>The name of an object, with World Editor's suffix; null when the kind has no such object.</summary>
    string? ObjectName(ObjectKind kind, string id);

    /// <summary>A text as the map shows it: a <c>TRIGSTR_n</c> as its strings file has it, any other as it is.</summary>
    string Text(string text);

    /// <summary>The paths of the map's files with an extension, for a value that is one (<c>.ai</c>).</summary>
    IReadOnlyList<string> Files(string extension) => [];

    /// <summary>The objects of a kind that the map can use, by their ids, each with its name.</summary>
    IReadOnlyList<Choice> Objects(ObjectKind kind) => [];
}

/// <summary>A thing on the map that a trigger can name.</summary>
/// <param name="Type">The type of the parameters that take it (<c>rect</c>): a sound that is music is a <see cref="Music"/>.</param>
/// <param name="ScriptName">Its name in the script, which a parameter holds (<c>gg_rct_Spawn_Point</c>).</param>
/// <param name="Name">Its name (Spawn Point).</param>
public sealed record MapThing(string Type, string ScriptName, string Name)
{
    /// <summary>The type of music. World Editor's Sound Editor has it with the sounds, and the script as a text.</summary>
    public const string Music = "musicfile";
}

/// <summary>The names the script gives what is on a map, and the triggers themselves.</summary>
internal static class MapNames
{
    // How each begins, the type of what it names, and for placed things the kind of the object whose id follows.
    private static readonly (string Prefix, string Type, ObjectKind? Kind)[] All =
    [
        ("gg_unit_", "unit", ObjectKind.Unit),
        ("gg_item_", "item", ObjectKind.Item),
        ("gg_dest_", "destructable", ObjectKind.Destructable),
        ("gg_rct_", "rect", null),
        ("gg_cam_", "camerasetup", null),
        ("gg_snd_", "sound", null),
        ("gg_trg_", "trigger", null),
    ];

    /// <summary>Whether a name is one that the script gives a thing on the map, or a trigger.</summary>
    public static bool IsThing(string scriptName) => scriptName.StartsWith("gg_", StringComparison.Ordinal);

    /// <summary>The type of what a name stands for; null for a name of another form.</summary>
    public static string? TypeOf(string scriptName) => Match(scriptName)?.Type;

    /// <summary>Whether a parameter of a type takes the thing a name stands for. A sound's does not tell whether it is music.</summary>
    public static bool Takes(string type, string scriptName) =>
        TypeOf(scriptName) is { } thing && (thing == type || (thing, type) == ("sound", MapThing.Music));

    /// <summary>A thing's name as World Editor shows it: Spawn Point &lt;gen&gt;.</summary>
    public static string Shown(string name) => name + " <gen>";

    /// <summary>
    /// What a name stands for as World Editor shows it: <c>gg_unit_hfoo_0001</c> is Footman 0001 &lt;gen&gt;. Null for a name of
    /// another form.
    /// </summary>
    public static string? Shown(string scriptName, TriggerState state, IMapNames names)
    {
        if (Match(scriptName) is not { } match)
        {
            return null;
        }

        var name = scriptName[match.Prefix.Length..];
        if (match.Kind is { } kind && name.LastIndexOf('_') is > 0 and var end)
        {
            return Shown($"{NameOfType(kind, name[..end], names)} {name[(end + 1)..]}");
        }

        var thing = match.Type == "trigger"
            ? state.Live.OfType<War3Net.Build.Script.TriggerDefinition>()
                .FirstOrDefault(each => MapScript.TriggerNames.Trigger(each.Name) == scriptName)?.Name
            : names.Things.FirstOrDefault(each => each.ScriptName == scriptName)?.Name;
        return Shown(thing ?? name.Replace('_', ' '));
    }

    // A type's name by its id, which can have a sign where the name in the script has a _.
    private static string NameOfType(ObjectKind kind, string id, IMapNames names) =>
        names.ObjectName(kind, id)
        ?? (id.Contains('_') ? names.Objects(kind).FirstOrDefault(each => MapScript.TriggerNames.Type(each.Value) == id)?.Text.TrimEnd() : null)
        ?? id;

    private static (string Prefix, string Type, ObjectKind? Kind)? Match(string scriptName)
    {
        foreach (var each in All)
        {
            if (scriptName.StartsWith(each.Prefix, StringComparison.Ordinal))
            {
                return each;
            }
        }

        return null;
    }
}
