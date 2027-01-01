using Moonwell.GameData;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.Files;

/// <summary>
/// The map's game data option, World Editor's Data Set and Data Version, and the tables the game reads under it (seen in the
/// game, 2026-10-18).
/// </summary>
/// <param name="DataSet">World Editor's name for the data set: Default, Custom or Melee.</param>
/// <param name="DataVersion">World Editor's name for the data version: Reign of Chaos, Frozen Throne or Forsaken Kingdom.</param>
/// <param name="Values">The tables the game takes the standard values from: <c>base</c>, <c>custom_v0</c>, <c>custom_v1</c> or <c>melee_v0</c>.</param>
/// <param name="Objects">The tables that decide which standard objects exist, named the same way.</param>
public sealed record MapOptions(string DataSet, string DataVersion, string Values, string Objects)
{
    private const string InfoFile = "war3map.w3i";

    // The first format of the info file that has the data version.
    private const MapInfoFormatVersion WithDataVersion = MapInfoFormatVersion.v31;

    /// <summary>
    /// The map's option from its <c>war3map.w3i</c>; null when the map has none or it cannot be read. One from before patch 1.32 does
    /// not say its data version: that is Frozen Throne for an expansion map, and Reign of Chaos for any other.
    /// </summary>
    public static MapOptions? Read(IMapStore store) => Info(store) is { } info ? Of(store, info, IsMelee(info)) : null;

    /// <summary>The option of a map that has another info than on disk.</summary>
    /// <param name="store">The map.</param>
    /// <param name="info">The info.</param>
    /// <param name="melee">Whether the map is marked as a melee map, whatever this info says.</param>
    public static MapOptions Of(IMapStore store, MapInfo info, bool melee) => Of(info.GameDataSet, VersionOf(store, info), melee);

    /// <summary>Whether the map is marked as a melee map; false when its info is missing or cannot be read.</summary>
    public static bool IsMelee(IMapStore store) => Info(store) is { } info && IsMelee(info);

    /// <summary>The data version of a map, also where its info does not say it.</summary>
    public static GameDataVersion VersionOf(IMapStore store, MapInfo info) =>
        info.FormatVersion >= WithDataVersion ? info.GameDataVersion
        : IsExpansion(store, info) ? GameDataVersion.TFT
        : GameDataVersion.RoC;

    /// <summary>
    /// The map's name as its info file writes it (a <c>TRIGSTR_n</c> for most maps) and whether it is an expansion
    /// (Frozen Throne) map: an archive by its extension (<c>.w3x</c>, <c>.w3m</c>), a folder by its info file's format
    /// (Reign of Chaos maps have a format below 25). Null when the info file is missing or cannot be read.
    /// </summary>
    public static (string Name, bool Expansion)? Header(IMapStore store) =>
        Info(store) is { } info ? (info.MapName ?? "", IsExpansion(store, info)) : null;

    /// <summary>
    /// The extension with which an archive of the map keeps the map's data version: <c>.w3m</c> for a Reign of Chaos map whose info
    /// file does not say that it is one, and <c>.w3x</c> for any other.
    /// </summary>
    public static string ExtensionOf(IMapStore store) =>
        Info(store) is { FormatVersion: < WithDataVersion } info && !IsExpansion(store, info) ? ".w3m" : ".w3x";

    private static bool IsMelee(MapInfo info) => info.MapFlags.HasFlag(MapFlags.MeleeMap);

    private static bool IsExpansion(IMapStore store, MapInfo info) => store.IsArchive
        ? !string.Equals(System.IO.Path.GetExtension(store.Path), ".w3m", StringComparison.OrdinalIgnoreCase)
        : info.FormatVersion >= MapInfoFormatVersion.v25;

    private static MapInfo? Info(IMapStore store)
    {
        try
        {
            return store.Read(InfoFile) is { } bytes ? Parsed(bytes) : null;
        }
        catch (MapArchiveException exception) when (exception.OfFile)
        {
            return null;
        }
    }

    private static MapInfo? Parsed(byte[] bytes)
    {
        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            return reader.ReadMapInfo();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or NotSupportedException
                                              or ArgumentException or EndOfStreamException)
        {
            return null;
        }
    }

    /// <summary>
    /// The option for a data set and version, with the tables the game reads under it as Moonwell's reader gives them
    /// (<see cref="DataOptions.TablesOf"/>).
    /// </summary>
    /// <param name="set">The data set.</param>
    /// <param name="version">The data version.</param>
    /// <param name="melee">Whether the map is marked as a melee map: the game reads Default as Melee then (seen, 2026-11-08).</param>
    public static MapOptions Of(GameDataSet set, GameDataVersion version, bool melee = false)
    {
        var (setOption, setName) = set switch
        {
            GameDataSet.Custom => (DataSetOption.Custom, Texts.Get("options.custom")),
            GameDataSet.Melee => (DataSetOption.Melee, Texts.Get("options.melee")),
            _ => (DataSetOption.Default, Texts.Get("options.default")),
        };
        var (versionOption, versionName) = version switch
        {
            GameDataVersion.RoC => (DataVersionOption.ReignOfChaos, Texts.Get("options.reignOfChaos")),
            GameDataVersion.TFT => (DataVersionOption.FrozenThrone, Texts.Get("options.frozenThrone")),
            _ => (DataVersionOption.ForsakenKingdom, Texts.Get("options.forsakenKingdom")),
        };

        var read = melee && setOption == DataSetOption.Default ? DataSetOption.Melee : setOption;
        var tables = DataOptions.TablesOf(read, versionOption);
        return new MapOptions(setName, versionName, tables.Values, tables.Objects);
    }
}
