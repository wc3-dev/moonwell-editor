using MoonwellEditor.Files.Game;
using War3Net.Build.Environment;
using War3Net.Common.Extensions;

namespace MoonwellEditor.TerrainRules;

/// <summary>A cliff or ramp model on a tile.</summary>
/// <param name="Column">The tile's column (its bottom-left corner's).</param>
/// <param name="Row">The tile's row.</param>
/// <param name="Model">The model's game path, <c>Doodads\Terrain\Cliffs\CliffsBAAA0.mdx</c>.</param>
/// <param name="CliffType">The cliff type's number in the map's list, which picks its texture.</param>
/// <param name="BaseZ">The height of the tile's lowest cliff level: <c>(level − 2) × 128</c>.</param>
/// <param name="Across">How many tiles it lies over to the right: 2 for a ramp's side that climbs that way.</param>
/// <param name="Up">How many tiles it lies over upward.</param>
public sealed record CliffPiece(int Column, int Row, string Model, int CliffType, float BaseZ, int Across = 1, int Up = 1);

/// <summary>
/// The cliff and ramp models of a terrain (as HiveWE has them, checked against the game's files): a tile whose corners'
/// cliff levels differ gets <c>Cliffs</c> + a letter a corner (<c>A</c> + its level above the lowest; top
/// left, top right, bottom right, bottom left) + its variation; a ramp's side, two tiles long, gets <c>CliffTrans</c> +
/// a letter a corner (a ramp-flagged corner <c>L</c> at the ramp's foot, <c>H</c> one up; any other <c>A</c> + its
/// level above the foot) + <c>0</c>. The folders and textures are the cliff type's, from <c>TerrainArt\CliffTypes.slk</c>.
/// <para>
/// Which type a model takes was seen in the game (3.0.1, a map with six types): a cliff its tile's bottom left corner's,
/// then the bottom right's, top left's and top right's when those before name none (15), then the first that names one in
/// the five by five corners around the bottom left one, column by column from the left and each from below; a ramp's side
/// that of the corner at its upper end, the left or lower of the two there. With none, the map's first.
/// </para>
/// <para>
/// A cliff has its variation from the corner that names its type, and 0 with none (seen in the game, 3.0.1, 2026-12-23, on 7443
/// of 7444 cliffs of 19 maps: what it had drawn on each was told from the pixels that show it).
/// </para>
/// </summary>
public static class Cliffs
{
    private const string Table = "TerrainArt/CliffTypes.slk";

    // The two textures that all cliffs had before each type got one of its own, whose name still ends in one of these.
    private static readonly string[] OldNames = ["Cliff0", "Cliff1"];

    /// <summary>The cliff and ramp models of a terrain in a graphics mode, and the tiles they cover.</summary>
    public static (IReadOnlyList<CliffPiece> Pieces, CliffTiles Tiles) Of(
        MapEnvironment terrain, IGameFiles files, GraphicsMode mode) => Of(terrain, new CliffModels(files, mode));

    /// <summary>The same with the models' list kept from one time to the next.</summary>
    public static (IReadOnlyList<CliffPiece> Pieces, CliffTiles Tiles) Of(MapEnvironment terrain, CliffModels models) =>
        new CliffBuilder(terrain, FoldersOf(terrain, models.Files), models).Build();

    /// <summary>
    /// The ramp-flagged corners, by their numbers, at which a ramp does not fit what is beside it: its ground is a slope and a cliff's side
    /// has steps, so there is a hole between the two unless a ramp's side is there, and not every one has a model.
    /// </summary>
    public static IReadOnlyList<int> LooseRamps(MapEnvironment terrain, CliffModels models)
    {
        var cliffs = new CliffBuilder(terrain, FoldersOf(terrain, models.Files), models);
        cliffs.Build();
        return cliffs.Loose();
    }

    /// <summary>
    /// Each cliff type's texture in a graphics mode, in the map's order: its <c>texDir</c> and <c>texFile</c>. But a map can still have
    /// <c>ReplaceableTextures\Cliff\Cliff0</c> or <c>Cliff1</c> of its own, and in HD and Definitive Edition <c>Cliff0_diffuse</c> before
    /// it: each type whose texture's name ends in that then has this one, also where the map has the type's own too (seen on 12 types
    /// in World Editor 3.0.1, 2026-12-31).
    /// </summary>
    public static IReadOnlyList<string> Textures(MapEnvironment terrain, IGameFiles files, GraphicsMode mode)
    {
        string[] kinds = mode == GraphicsMode.Sd ? [""] : ["_diffuse", ""];
        var old = OldNames.ToDictionary(name => name, name => kinds
            .Select(kind => $"{OldStem(name)}{kind}.blp").FirstOrDefault(path => files.IsMaps(path, mode)));
        return [.. RowsOf(terrain, files).Select(row => row == null ? "" : TextureOf(row))];

        string TextureOf(IReadOnlyDictionary<string, string> row)
        {
            var file = row.GetValueOrDefault("texFile", "");
            return OldNames.Where(name => file.EndsWith(name, StringComparison.OrdinalIgnoreCase)).Select(name => old[name]).FirstOrDefault()
                ?? row.GetValueOrDefault("texDir", "") + "\\" + file + ".blp";
        }
    }

    /// <summary>
    /// What the names of the files begin with that a map can have of its own for its cliffs' textures: those of each type, and the old one.
    /// </summary>
    public static IEnumerable<string> TextureStems(MapEnvironment terrain, IGameFiles files) =>
        from row in RowsOf(terrain, files).OfType<IReadOnlyDictionary<string, string>>()
        let file = row.GetValueOrDefault("texFile", "")
        where file.Length > 0
        from stem in OldNames.Where(name => file.EndsWith(name, StringComparison.OrdinalIgnoreCase)).Select(OldStem)
            .Append(row.GetValueOrDefault("texDir", "") + "\\" + file)
        select stem;

    /// <summary>
    /// The corner's cliff variation: the top three bits of its variation byte, as HiveWE has it. War3Net splits the byte
    /// four and four, and gives the whole byte back as <c>(CliffVariation &lt;&lt; 4) | Variation</c>.
    /// </summary>
    internal static int CliffVariation(TerrainTile corner) => Raw(corner) >> 5;

    /// <summary>The corner's whole variation byte.</summary>
    internal static int Raw(TerrainTile corner) => (corner.CliffVariation << 4) | corner.Variation;

    private static string OldStem(string name) => $@"ReplaceableTextures\Cliff\{name}";

    // Each of the map's cliff types' folders.
    private static List<CliffFolders> FoldersOf(MapEnvironment terrain, IGameFiles files) =>
    [
        .. RowsOf(terrain, files).Select(row => row == null
            ? CliffFolders.Usual
            : new CliffFolders(
                row.GetValueOrDefault("cliffModelDir", CliffFolders.Usual.Cliff),
                row.GetValueOrDefault("rampModelDir", CliffFolders.Usual.Ramp))),
    ];

    // The row of each of the map's cliff types in the game's table, by its columns; null for one that is not in it.
    private static IEnumerable<IReadOnlyDictionary<string, string>?> RowsOf(MapEnvironment terrain, IGameFiles files)
    {
        var rows = (files.Table(Table) ?? []).ToDictionary(row => row.Id, StringComparer.OrdinalIgnoreCase);
        return terrain.CliffTypes.Select(type => rows.GetValueOrDefault(((int)type).ToRawcode())?.Columns);
    }
}

/// <summary>The folders of a cliff type's models.</summary>
/// <param name="Cliff"><c>Cliffs</c> or <c>CityCliffs</c>.</param>
/// <param name="Ramp"><c>CliffTrans</c> or <c>CityCliffTrans</c>.</param>
internal sealed record CliffFolders(string Cliff, string Ramp)
{
    /// <summary>Those of a type that names none.</summary>
    public static CliffFolders Usual { get; } = new("Cliffs", "CliffTrans");
}
