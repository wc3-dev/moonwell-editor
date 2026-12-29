using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>World Editor's parts of a map's script, in the order it writes them.</summary>
internal enum Section
{
    CustomScript,
    RandomGroups,
    MapItemTables,
    UnitItemTables,
    DestructableItemTables,
    Sounds,
    Destructables,
    Items,
    Units,
    Regions,
    Cameras,
    Triggers,
    Upgrades,
    TechTree,
    Players,
    Main,
    Configuration,
}

/// <summary>
/// How each part is told in a script. World Editor's JASS has a banner with a title before a part; its Lua has none, only
/// the part's functions. This is the one list of both: in Lua, what is not named here is taken for the map's own code and
/// the triggers, which a save of the triggers writes again, so a function missing here can be lost.
/// </summary>
internal static class Sections
{
    private static readonly Dictionary<Section, (string Title, Regex? Functions)> All = new()
    {
        [Section.CustomScript] = ("Custom Script Code", null),
        [Section.RandomGroups] = ("Random Groups", Names("InitRandomGroups")),
        [Section.MapItemTables] = ("Map Item Tables", Names(@"ItemTable\d+_DropItems")),
        [Section.UnitItemTables] = ("Unit Item Tables", Names(@"Unit\d+_DropItems")),
        [Section.DestructableItemTables] = ("Destructible Item Tables", Names(@"(Doodad|Destructable)\d+_DropItems")),
        [Section.Sounds] = ("Sound Assets", Names("InitSounds")),
        [Section.Destructables] = ("Destructable Objects", Names("CreateAllDestructables")),
        [Section.Items] = ("Items", Names("CreateAllItems")),
        [Section.Units] = ("Unit Creation", Names(
            @"Create((Buildings|Units)ForPlayer\d+|Player(Buildings|Units)|Neutral((Hostile|Passive)(Buildings)?|Units)|AllUnits)")),
        [Section.Regions] = ("Regions", Names("CreateRegions")),
        [Section.Cameras] = ("Cameras", Names("CreateCameras")),
        [Section.Triggers] = ("Triggers", Names("InitCustomTriggers|RunInitializationTriggers")),
        [Section.Upgrades] = ("Upgrades", Names(@"InitUpgrades(_Player\d+)?")),
        [Section.TechTree] = ("TechTree", Names(@"InitTechTree(_Player\d+)?")),
        [Section.Players] = ("Players", Names("InitCustomPlayerSlots|InitCustomTeams|InitAllyPriorities")),
        [Section.Main] = ("Main Initialization", Names("main")),
        [Section.Configuration] = ("Map Configuration", Names("config")),
    };

    private static readonly Dictionary<string, Section> ByTitle = new(
        All.Select(each => KeyValuePair.Create(each.Value.Title, each.Key)), StringComparer.Ordinal)
    {
        // As the editor before this one wrote it.
        ["Destructable Item Tables"] = Section.DestructableItemTables,

        // As World Editor wrote it until 1.31 (seen in 16 maps, 2026-12-29).
        ["Sounds"] = Section.Sounds,
    };

    /// <summary>What a part's banner says in JASS.</summary>
    public static string Title(Section section) => All[section].Title;

    /// <summary>The part a banner's title starts; null when it is none of World Editor's.</summary>
    public static Section? OfTitle(string title) => ByTitle.TryGetValue(title, out var section) ? section : null;

    /// <summary>The part a function of World Editor's is in; null when it is none of its own.</summary>
    public static Section? OfFunction(string name)
    {
        foreach (var (section, (_, functions)) in All)
        {
            if (functions?.IsMatch(name) == true)
            {
                return section;
            }
        }

        return null;
    }

    /// <summary>Whether a part makes what the map has: those between the map's custom script and its triggers.</summary>
    public static bool MakesThings(Section section) => section is > Section.CustomScript and < Section.Triggers;

    private static Regex Names(string pattern) => new($"^({pattern})$", RegexOptions.CultureInvariant);
}
