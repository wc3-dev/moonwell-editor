using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.TestSupport;

/// <summary>
/// Blizzard's maps in the Warcraft III install on this computer, read from its storage and written once to a temporary file
/// that is kept between runs, so a test opens them as any map archive. Their names are constants, for a test's data.
/// </summary>
public static class InstallMaps
{
    /// <summary>161 by 161 corners, on Icecrown.</summary>
    public const string LostTemple = "Maps/FrozenThrone/(4)LostTemple.w3x";

    /// <summary>Bridges over water.</summary>
    public const string Stromguarde = "Maps/(6)Stromguarde.w3m";

    /// <summary>Many destructables.</summary>
    public const string EkrezemsMaze = "Maps/FrozenThrone/Community/2023Season2/(8)EkrezemsMaze_S2_v1.1.w3x";

    /// <summary>A JASS script that names units, destructables, regions and cameras.</summary>
    public const string WarChasers = "Maps/Scenario/(4)WarChasers.w3m";

    /// <summary>A Lua script that names units, destructables, items, regions and cameras.</summary>
    public const string ForgottenHollow = "Maps/ForsakenKingdom/Scenario/(1)ForgottenHollow.w3x";

    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "install-maps");

    private static readonly Lazy<IReadOnlyList<string>> AllMaps = new(() => In("Maps/"));

    private static readonly Lazy<IReadOnlyList<string>> CampaignMaps = new(() => [.. In("Campaign/").AsParallel().AsOrdered().Where(HasInfo)]);

    /// <summary>Every map of the install that is played for itself, by its path in the game's storage: some hundreds.</summary>
    public static IReadOnlyList<string> All => AllMaps.Value;

    /// <summary>
    /// The maps of the install's campaigns, in JASS and with many triggers, whose <c>war3map.w3i</c> War3Net can read. It
    /// cannot read those of World Editor 2.0.4: its format 39 for them has a value for each player that came later.
    /// </summary>
    public static IReadOnlyList<string> Campaigns => CampaignMaps.Value;

    /// <summary>The path of a file that holds a map of the install.</summary>
    public static string PathOf(string map)
    {
        // Two folders of the storage may have a map of one name.
        var target = Path.Combine(Folder, map.Replace('/', '_'));
        if (!File.Exists(target))
        {
            var bytes = TestGame.Files.File(map, GraphicsMode.Sd)
                ?? throw new FileNotFoundException("Not in the install: " + map);

            // Other test programs may be writing it too: each its own file, then the last one in its place.
            Directory.CreateDirectory(Folder);
            var part = $"{target}.{Guid.NewGuid():N}";
            File.WriteAllBytes(part, bytes);
            File.Move(part, target, true);
        }

        return target;
    }

    /// <summary>A map of the install, opened.</summary>
    public static IMapStore Open(string map) => MapStore.Open(PathOf(map));

    /// <summary>The terrain of a map of the install.</summary>
    public static MapEnvironment Terrain(string map)
    {
        using var reader = new BinaryReader(new MemoryStream(Open(map).Read(MapEnvironment.FileName)!));
        return reader.ReadMapEnvironment();
    }

    private static IReadOnlyList<string> In(string folder) =>
        [.. new[] { ".w3x", ".w3m" }.SelectMany(extension => TestGame.Files.List(folder, extension, GraphicsMode.Sd))];

    private static bool HasInfo(string map)
    {
        using var reader = new BinaryReader(new MemoryStream(Open(map).Read(MapInfo.FileName)!));
        try
        {
            reader.ReadMapInfo();
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or EndOfStreamException)
        {
            return false;
        }
    }
}
