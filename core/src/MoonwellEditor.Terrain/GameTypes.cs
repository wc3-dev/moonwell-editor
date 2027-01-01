using Moonwell.GameData;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>A tile the ground can have.</summary>
/// <param name="Id">Its id, <c>Ldrt</c>.</param>
/// <param name="Name">Its name, <c>Dirt</c>.</param>
/// <param name="Texture">Its texture's path, for a picture of it.</param>
/// <param name="InMap">Whether the map lists it; one that it does not joins its list when it is painted.</param>
/// <param name="Modes">The graphics modes that have its texture.</param>
/// <param name="Buildable">Whether a building can stand on it.</param>
public sealed record GroundTile(
    string Id, string Name, string Texture, bool InMap, IReadOnlyList<GraphicsMode> Modes, bool Buildable = true);

/// <summary>A type of cliff.</summary>
/// <param name="Id">Its id, <c>CLdi</c>.</param>
/// <param name="Name">Its name, from World Editor's strings.</param>
/// <param name="Texture">Its texture's path, for a picture of it.</param>
/// <param name="GroundTile">The tile that the ground beside it shows, which a map with it lists too.</param>
/// <param name="Modes">The graphics modes that have its texture.</param>
public sealed record CliffKind(string Id, string Name, string Texture, string GroundTile, IReadOnlyList<GraphicsMode> Modes);

/// <summary>What the tools for the ground offer.</summary>
/// <param name="Tiles">The tiles of the map's tileset, then the map's others.</param>
/// <param name="Cliffs">The map's cliff types, in its order: a tool names one by its place here, from 0.</param>
public sealed record Palette(IReadOnlyList<GroundTile> Tiles, IReadOnlyList<CliffKind> Cliffs);

/// <summary>A weather a region can have.</summary>
/// <param name="Id">Its id, <c>RAhr</c>.</param>
/// <param name="Name">Its name, from World Editor's strings.</param>
public sealed record WeatherKind(string Id, string Name);

/// <summary>The tiles, cliff types and weathers the game has, from its tables.</summary>
internal sealed class GameTypes(IGameFiles game)
{
    private readonly Lazy<Dictionary<string, MetaRow>> _tiles = new(() => Rows(game, "TerrainArt/Terrain.slk"));
    private readonly Lazy<Dictionary<string, MetaRow>> _cliffs = new(() => Rows(game, "TerrainArt/CliffTypes.slk"));
    private readonly Lazy<Dictionary<string, MetaRow>> _weathers = new(() => Rows(game, "TerrainArt/Weather.slk"));
    private readonly Lazy<Dictionary<string, string>> _strings =
        new(() => GameText.Strings(game.File(@"UI\WorldEditStrings.txt", GraphicsMode.Sd)));

    /// <summary>The id of a tile's or cliff type's number in a terrain file, or of the other way round.</summary>
    public static string IdOf(TerrainType type) => ((int)type).ToRawcode();

    /// <inheritdoc cref="IdOf(TerrainType)"/>
    public static string IdOf(CliffType type) => ((int)type).ToRawcode();

    /// <summary>The number of a tile of the game in a terrain file.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>.</exception>
    public TerrainType Tile(string id) => _tiles.Value.ContainsKey(id)
        ? (TerrainType)id.FromRawcode()
        : throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noTile", ("tile", id)));

    /// <summary>The number of a cliff type of the game in a terrain file.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>.</exception>
    public CliffType Cliff(string id) => _cliffs.Value.ContainsKey(id)
        ? (CliffType)id.FromRawcode()
        : throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noTile", ("tile", id)));

    /// <summary>Whether the game has a cliff type: some of its own maps list one that it has not, <c>CLno</c>.</summary>
    public bool HasCliff(string id) => _cliffs.Value.ContainsKey(id);

    /// <summary>What a column says of a tile; empty for nothing.</summary>
    public string OfTile(string id, string column) => _tiles.Value.GetValueOrDefault(id)?.Columns.GetValueOrDefault(column) ?? "";

    /// <summary>
    /// The place in a map's list of the tile World Editor lays under blight: the one that <c>blightPri</c> puts first, rough dirt
    /// (seen in 3.0.1 on Lordaeron Summer, 2026-12-26); -1 when none says.
    /// </summary>
    public int BlightTileOf(MapEnvironment terrain) => terrain.TerrainTypes
        .Select((type, at) => (At: at, First: int.TryParse(OfTile(IdOf(type), "blightPri"), out var first) ? first : int.MaxValue))
        .Where(tile => tile.First < int.MaxValue).DefaultIfEmpty((At: -1, First: 0)).MinBy(tile => tile.First).At;

    /// <summary>What a column says of a cliff type; empty for nothing.</summary>
    public string OfCliff(string id, string column) => _cliffs.Value.GetValueOrDefault(id)?.Columns.GetValueOrDefault(column) ?? "";

    /// <summary>The number of a weather in a region file; an empty id is none.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="TerrainError.NoType"/>: there is none, or War3Net could not read a file with it again.
    /// </exception>
    public WeatherType Weather(string id)
    {
        var weather = (WeatherType)Chances.IdOf(id);
        return id.Length == 0 || Enum.IsDefined(weather)
            ? weather
            : throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noType", ("id", id)));
    }

    /// <summary>
    /// The weathers a region can have, by name. One that War3Net does not know would keep it from reading the regions again; it knows
    /// all of the game's (3.0.1).
    /// </summary>
    public IReadOnlyList<WeatherKind> Weathers() =>
    [
        .. _weathers.Value.Where(row => Enum.IsDefined((WeatherType)Chances.IdOf(row.Key)))
            .Select(row => (row.Key, Name: row.Value.Columns.GetValueOrDefault("name", "")))
            .Select(row => new WeatherKind(row.Key, _strings.Value.GetValueOrDefault(row.Name, row.Key)))
            .OrderBy(weather => weather.Name, StringComparer.OrdinalIgnoreCase),
    ];

    /// <summary>Every tile of the game, with a graphics mode's textures.</summary>
    public IReadOnlyList<GroundTile> Tiles(MapEnvironment terrain, GraphicsMode mode)
    {
        var listed = terrain.TerrainTypes.Select(IdOf).ToHashSet();
        return [.. _tiles.Value.Keys.Select(id => Tile(id, mode, listed.Contains(id)))];
    }

    /// <summary>Some tiles by their ids, those of them that the game has, with a graphics mode's textures. No map lists them.</summary>
    public IReadOnlyList<GroundTile> Tiles(IEnumerable<string> ids, GraphicsMode mode) =>
        [.. ids.Where(_tiles.Value.ContainsKey).Select(id => Tile(id, mode, false))];

    /// <summary>A tile's texture in Classic, else in another graphics mode that has one; null where none has.</summary>
    public byte[]? AnyTexture(string tile)
    {
        var (texture, mode) = PictureOf(StemOf(tile), GraphicsMode.Sd);
        return game.File(texture, mode);
    }

    /// <summary>The graphics modes that have the textures of all of some tiles.</summary>
    public IReadOnlyList<GraphicsMode> ModesOf(IEnumerable<string> ids) =>
        ModesWith([.. ids.Where(_tiles.Value.ContainsKey).Select(StemOf)]);

    /// <summary>Every cliff type of the game.</summary>
    public IReadOnlyList<CliffKind> Cliffs() => [.. _cliffs.Value.Keys.Select(CliffOf)];

    /// <summary>What the tools offer for a terrain, with a graphics mode's textures.</summary>
    public Palette For(MapEnvironment terrain, GraphicsMode mode)
    {
        var listed = terrain.TerrainTypes.Select(IdOf).ToList();
        var tiles = Tilesets.Tiles(terrain.Tileset).Concat(listed).Distinct().Where(_tiles.Value.ContainsKey);
        return new Palette(
            [.. tiles.Select(id => Tile(id, mode, listed.Contains(id)))], [.. terrain.CliffTypes.Select(type => CliffOf(IdOf(type)))]);
    }

    private GroundTile Tile(string id, GraphicsMode mode, bool listed)
    {
        var stem = StemOf(id);
        var name = OfTile(id, "comment") is { Length: > 0 } comment ? comment : id;
        return new GroundTile(id, name, PictureOf(stem, mode).Texture, listed, ModesWith([stem]), OfTile(id, "buildable") != "0");
    }

    private string StemOf(string tile) => OfTile(tile, "dir") + "\\" + OfTile(tile, "file");

    private IReadOnlyList<GraphicsMode> ModesWith(List<string> stems) =>
    [
        .. Enum.GetValues<GraphicsMode>()
            .Where(mode => stems.TrueForAll(stem => game.Has(TerrainTextures.HdOrClassic(game, stem, mode), mode))),
    ];

    // A texture to show a type by, and the mode that has it: the one asked for, else another. Four tilesets have none in Classic (3.0.1).
    private (string Texture, GraphicsMode Mode) PictureOf(string stem, GraphicsMode mode)
    {
        foreach (var each in Enum.GetValues<GraphicsMode>().Prepend(mode))
        {
            if (TerrainTextures.HdOrClassic(game, stem, each) is var texture && game.Has(texture, each))
            {
                return (texture, each);
            }
        }

        return (TerrainTextures.HdOrClassic(game, stem, mode), mode);
    }

    private CliffKind CliffOf(string id)
    {
        var stem = OfCliff(id, "texDir") + "\\" + OfCliff(id, "texFile");
        var known = _cliffs.Value.ContainsKey(id);
        return new CliffKind(
            id,
            _strings.Value.GetValueOrDefault(OfCliff(id, "name"), id),
            known ? PictureOf(stem, GraphicsMode.Sd).Texture : "",
            OfCliff(id, "groundTile"),
            known ? ModesWith([stem]) : []);
    }

    // The tables have rows with no id of a type too.
    private static Dictionary<string, MetaRow> Rows(IGameFiles game, string table) => (game.Table(table) ?? [])
        .Where(row => row.Id.Length == 4).DistinctBy(row => row.Id).ToDictionary(row => row.Id, StringComparer.Ordinal);
}
