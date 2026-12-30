using System.Text;

namespace MoonwellEditor.Ai.Tests;

/// <summary>
/// The AIs that Blizzard made with World Editor and left in the install on this computer, for an <see cref="InstallFactAttribute"/>:
/// seven beside the game's scripts, and those in two of its maps.
/// </summary>
internal static class InstallAis
{
    private const string Undead05 = "Campaign/Reforged/ROC/Undead05.w3x";

    private static readonly Lazy<TriggerCatalog> Functions = new(() => TriggerCatalog.ForAi(File));

    /// <summary>The functions an AI's conditions can have.</summary>
    public static TriggerCatalog Catalog => Functions.Value;

    /// <summary>Those beside the game's scripts, by their paths.</summary>
    public static IReadOnlyList<string> InGame { get; } =
    [
        "AI Scripts/GruntMaster.wai", "AI Scripts/WyrmMonger.wai", "Scripts/reforged_u05_navy.wai", "Scripts/reforged_u08_blue.wai",
        "Scripts/reforged_u08_red.wai", "Scripts/reforged_u08_teal.wai", "Scripts/u05_mint.wai",
    ];

    /// <summary>Those in maps, by the map and their names there.</summary>
    public static IReadOnlyList<(string Map, string Name)> InMaps { get; } =
    [
        .. new[] { "Beast", "Furbolg", "Lizard", "Murloc", "Satyr", "Spider", "Troll", "Wolf" }
            .Select(name => (InstallMaps.Monolith, name + "_AI")),
        .. new[] { "Green", "Orange", "Pink", "Teal" }.Select(name => (Undead05, "Silvermoon" + name)),
    ];

    /// <summary>All of them, each with its name.</summary>
    public static IEnumerable<(string Name, byte[] Bytes)> All =>
    [
        .. InGame.Select(path => (path, File(path)!)),
        .. InMaps.Select(each => (each.Name, InMap(each.Map, each.Name + AiFile.Extension))),
    ];

    /// <summary>The script that Blizzard exported for one of <see cref="All"/>, by its name; null for one without.</summary>
    public static string? ScriptOf(string name)
    {
        var script = InMaps.FirstOrDefault(each => each.Name == name) is { Map: { } map }
            ? InMap(map, name + ".ai")
            : File(Path.ChangeExtension(name, ".ai"));
        return script is null ? null : Encoding.UTF8.GetString(script);
    }

    /// <summary>A file of the game.</summary>
    public static byte[]? File(string path) => TestGame.Files.File(path, GraphicsMode.Sd);

    /// <summary>An imported file of one of the game's maps.</summary>
    public static byte[] InMap(string map, string name) => InstallMaps.Open(map).ReadImport(@"war3mapImported\" + name)
        ?? InstallMaps.Open(map).Read(@"war3mapImported\" + name)!;
}
