using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Providers;

namespace MoonwellEditor.Map;

/// <summary>A tileset a map can take, with the tiles and cliff types World Editor starts it with.</summary>
/// <param name="Letter">Its letter, <c>L</c>.</param>
/// <param name="Name">Its name, <c>Lordaeron Summer</c>.</param>
/// <param name="Tiles">Its own tiles' ids, in their order.</param>
/// <param name="Cliffs">Its own cliff types' ids, in their order.</param>
public sealed record TilesetKind(string Letter, string Name, IReadOnlyList<string> Tiles, IReadOnlyList<string> Cliffs);

/// <summary>The game's tilesets, from War3Net's list of them: the install's files name them but not their tiles.</summary>
public static class Tilesets
{
    /// <summary>Every tileset, by name.</summary>
    public static IReadOnlyList<TilesetKind> All() => Enum.GetValues<Tileset>()
        .Where(tileset => tileset != Tileset.Unspecified)
        .Select(tileset => new TilesetKind(
            ((char)tileset).ToString(),
            NameOf(tileset),
            Tiles(tileset).ToList(),
            Cliffs(tileset).ToList()))
        .OrderBy(kind => kind.Name, StringComparer.Ordinal)
        .ToList();

    /// <summary>The ids of a tileset's own tiles; none for a letter that is no tileset.</summary>
    public static IEnumerable<string> Tiles(Tileset tileset) => Known(tileset)
        ? TerrainTypeProvider.GetTerrainTypes(tileset).Select(type => FourCC.Text((int)type))
        : [];

    /// <summary>The ids of a tileset's own cliff types; none for a letter that is no tileset.</summary>
    public static IEnumerable<string> Cliffs(Tileset tileset) => Known(tileset)
        ? TerrainTypeProvider.GetCliffTypes(tileset).Select(type => FourCC.Text((int)type))
        : [];

    private static string NameOf(Tileset tileset) => tileset switch
    {
        Tileset.Ashenvale => Texts.Get("app.terrain.tileset.ashenvale"),
        Tileset.Barrens => Texts.Get("app.terrain.tileset.barrens"),
        Tileset.Felwood => Texts.Get("app.terrain.tileset.felwood"),
        Tileset.Dungeon => Texts.Get("app.terrain.tileset.dungeon"),
        Tileset.LordaeronFall => Texts.Get("app.terrain.tileset.lordaeronFall"),
        Tileset.Underground => Texts.Get("app.terrain.tileset.underground"),
        Tileset.IcecrownGlacier => Texts.Get("app.terrain.tileset.icecrownGlacier"),
        Tileset.DalaranRuins => Texts.Get("app.terrain.tileset.dalaranRuins"),
        Tileset.BlackCitadel => Texts.Get("app.terrain.tileset.blackCitadel"),
        Tileset.LordaeronSummer => Texts.Get("app.terrain.tileset.lordaeronSummer"),
        Tileset.Misc => Texts.Get("app.terrain.tileset.misc"),
        Tileset.Northrend => Texts.Get("app.terrain.tileset.northrend"),
        Tileset.Outland => Texts.Get("app.terrain.tileset.outland"),
        Tileset.CityscapeRuins => Texts.Get("app.terrain.tileset.cityscapeRuins"),
        Tileset.VillageFall => Texts.Get("app.terrain.tileset.villageFall"),
        Tileset.LordaeronCapitalRuins => Texts.Get("app.terrain.tileset.lordaeronCapitalRuins"),
        Tileset.Village => Texts.Get("app.terrain.tileset.village"),
        Tileset.LordaeronWinter => Texts.Get("app.terrain.tileset.lordaeronWinter"),
        Tileset.Dalaran => Texts.Get("app.terrain.tileset.dalaran"),
        Tileset.Cityscape => Texts.Get("app.terrain.tileset.cityscape"),
        Tileset.SunkenRuins => Texts.Get("app.terrain.tileset.sunkenRuins"),
        Tileset.LordaeronCapital => Texts.Get("app.terrain.tileset.lordaeronCapital"),
        Tileset.Undercity => Texts.Get("app.terrain.tileset.undercity"),
        _ => ((char)tileset).ToString(),
    };

    private static bool Known(Tileset tileset) => tileset != Tileset.Unspecified && Enum.IsDefined(tileset);
}
