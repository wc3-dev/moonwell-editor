using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Common;
using War3Net.Build.Providers;
using War3Net.Common.Extensions;

namespace MoonwellEditor.TerrainRules;

/// <summary>A tileset a map can take, with the tiles and cliff types World Editor starts it with.</summary>
/// <param name="Letter">Its letter, <c>L</c>.</param>
/// <param name="Name">Its name, <c>Lordaeron Summer</c>.</param>
/// <param name="Tiles">Its own tiles' ids, in their order.</param>
/// <param name="Cliffs">Its own cliff types' ids, in their order.</param>
/// <param name="Modes">The graphics modes that have its tiles' textures: four tilesets have none in Classic (3.0.1).</param>
public sealed record TilesetKind(
    string Letter, string Name, IReadOnlyList<string> Tiles, IReadOnlyList<string> Cliffs, IReadOnlyList<GraphicsMode> Modes);

/// <summary>The game's tilesets, from War3Net's list of them: the game's files name them but not their tiles.</summary>
public static class Tilesets
{
    /// <summary>Every tileset, by name.</summary>
    /// <param name="modesOf">Gives the graphics modes that have the textures of all of some tiles.</param>
    public static IReadOnlyList<TilesetKind> All(Func<IEnumerable<string>, IReadOnlyList<GraphicsMode>> modesOf) => Enum.GetValues<Tileset>()
        .Where(tileset => tileset != Tileset.Unspecified)
        .Select(tileset => new TilesetKind(
            ((char)tileset).ToString(),
            NameOf(tileset),
            Tiles(tileset).ToList(),
            Cliffs(tileset).ToList(),
            modesOf(Tiles(tileset))))
        .OrderBy(kind => kind.Name, StringComparer.Ordinal)
        .ToList();

    /// <summary>The ids of a tileset's own tiles; none for a letter that is no tileset.</summary>
    public static IEnumerable<string> Tiles(Tileset tileset) => Known(tileset)
        ? TerrainTypeProvider.GetTerrainTypes(tileset).Select(type => ((int)type).ToRawcode())
        : [];

    /// <summary>The ids of a tileset's own cliff types; none for a letter that is no tileset.</summary>
    public static IEnumerable<string> Cliffs(Tileset tileset) => Known(tileset)
        ? TerrainTypeProvider.GetCliffTypes(tileset).Select(type => ((int)type).ToRawcode())
        : [];

    /// <summary>A tileset's name, <c>Lordaeron Summer</c>.</summary>
    public static string NameOf(Tileset tileset) => tileset switch
    {
        Tileset.Ashenvale => Texts.Get("terrain.tileset.ashenvale"),
        Tileset.Barrens => Texts.Get("terrain.tileset.barrens"),
        Tileset.Felwood => Texts.Get("terrain.tileset.felwood"),
        Tileset.Dungeon => Texts.Get("terrain.tileset.dungeon"),
        Tileset.LordaeronFall => Texts.Get("terrain.tileset.lordaeronFall"),
        Tileset.Underground => Texts.Get("terrain.tileset.underground"),
        Tileset.IcecrownGlacier => Texts.Get("terrain.tileset.icecrownGlacier"),
        Tileset.DalaranRuins => Texts.Get("terrain.tileset.dalaranRuins"),
        Tileset.BlackCitadel => Texts.Get("terrain.tileset.blackCitadel"),
        Tileset.LordaeronSummer => Texts.Get("terrain.tileset.lordaeronSummer"),
        Tileset.Misc => Texts.Get("terrain.tileset.misc"),
        Tileset.Northrend => Texts.Get("terrain.tileset.northrend"),
        Tileset.Outland => Texts.Get("terrain.tileset.outland"),
        Tileset.CityscapeRuins => Texts.Get("terrain.tileset.cityscapeRuins"),
        Tileset.VillageFall => Texts.Get("terrain.tileset.villageFall"),
        Tileset.LordaeronCapitalRuins => Texts.Get("terrain.tileset.lordaeronCapitalRuins"),
        Tileset.Village => Texts.Get("terrain.tileset.village"),
        Tileset.LordaeronWinter => Texts.Get("terrain.tileset.lordaeronWinter"),
        Tileset.Dalaran => Texts.Get("terrain.tileset.dalaran"),
        Tileset.Cityscape => Texts.Get("terrain.tileset.cityscape"),
        Tileset.SunkenRuins => Texts.Get("terrain.tileset.sunkenRuins"),
        Tileset.LordaeronCapital => Texts.Get("terrain.tileset.lordaeronCapital"),
        Tileset.Undercity => Texts.Get("terrain.tileset.undercity"),
        _ => ((char)tileset).ToString(),
    };

    private static bool Known(Tileset tileset) => tileset != Tileset.Unspecified && Enum.IsDefined(tileset);
}
