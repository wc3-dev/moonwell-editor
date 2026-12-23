using System.Text.RegularExpressions;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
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

/// <summary>Which tiles a cliff or ramp model covers, and which corners take a cliff type's ground texture.</summary>
public sealed class CliffTiles
{
    private readonly int _columns;
    private readonly int _rows;
    private readonly bool[] _cliff;
    private readonly bool[] _side;
    private readonly bool[] _covered;
    private readonly bool[] _blocked;
    private readonly bool[] _ramp;
    private readonly int?[] _types;
    private readonly int[] _levels;

    internal CliffTiles(
        int columns, int rows, bool[] cliff, bool[] side, bool[] covered, bool[] blocked, bool[] ramp, int?[] types, int[] levels)
    {
        _columns = columns;
        _rows = rows;
        _cliff = cliff;
        _side = side;
        _covered = covered;
        _blocked = blocked;
        _ramp = ramp;
        _types = types;
        _levels = levels;
    }

    /// <summary>
    /// The cliff type whose ground texture the corner takes: that of the ramp side, else of the cliff, on one of the four
    /// tiles around it, the upper tiles before the lower and of two in a row the right one (seen in the game, 3.0.1).
    /// Null when it keeps its own texture: away from cliffs, by a ramp side whose upper corner names no type, and as a
    /// corner of a ramp's own ground by a cliff that is no ramp's side.
    /// </summary>
    public int? GroundType(int column, int row) => GroundTile(column, row) is { } tile ? _types[tile] : null;

    /// <summary>
    /// Whether a corner that takes a cliff type's ground texture stands above the foot of the cliff it has it from: it
    /// takes the type's upper texture then, where the type has one (seen in 3.0.1, Outland's).
    /// </summary>
    public bool Upper(int column, int row) => GroundTile(column, row) is { } tile
        && _levels[(row * _columns) + column] > Math.Min(
            Math.Min(_levels[tile], _levels[tile + 1]), Math.Min(_levels[tile + _columns], _levels[tile + _columns + 1]));

    // The cliff's or ramp side's tile a corner has its ground texture from.
    private int? GroundTile(int column, int row) => Around(_side, column, row)
        ?? (Around(_ramp, column, row) == null ? Around(_cliff, column, row) : null);

    /// <summary>
    /// Whether the tile is a ramp's own ground: all its corners are ramp-flagged and it is no cliff. The game lights the
    /// ground there by its slope and once more by its relief (seen in 3.0.1).
    /// </summary>
    public bool Ramp(int column, int row) => _ramp[(row * _columns) + column];

    // The first of the four tiles around a corner that `tiles` marks.
    private int? Around(bool[] tiles, int column, int row)
    {
        for (var y = Math.Min(row, _rows - 2); y >= Math.Max(row - 1, 0); y--)
        {
            for (var x = Math.Min(column, _columns - 2); x >= Math.Max(column - 1, 0); x--)
            {
                if (tiles[(y * _columns) + x])
                {
                    return (y * _columns) + x;
                }
            }
        }

        return null;
    }

    /// <summary>Whether a cliff or ramp model takes the ground's place on the tile, so the ground is not drawn there.</summary>
    public bool Covered(int column, int row) => _covered[(row * _columns) + column];

    /// <summary>
    /// Whether the tile is a cliff to walk against: one a model covers, or a ramp's side for which there is no model, whose
    /// ground is drawn (as World Editor's pathing has it in the install's maps).
    /// </summary>
    public bool Blocks(int column, int row) => _blocked[(row * _columns) + column];
}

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

    /// <summary>What a corner that names no cliff type holds.</summary>
    private const int NoType = 15;

    // How far around a corner a cliff that names no type looks for one.
    private const int TypeReach = 2;

    /// <summary>The cliff and ramp models of a terrain in a graphics mode, and the tiles they cover.</summary>
    public static (IReadOnlyList<CliffPiece> Pieces, CliffTiles Tiles) Of(MapEnvironment terrain, IGameFiles files, GraphicsMode mode)
    {
        var columns = (int)terrain.Width + 1;
        var rows = (int)terrain.Height + 1;
        var corners = terrain.TerrainTiles;
        var types = TypesOf(terrain, files);
        var variations = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        var ramps = new Ramps(terrain);
        int Level(int x, int y) => corners[(y * columns) + x].CliffLevel;
        bool Ramp(int x, int y) => corners[(y * columns) + x].IsRamp;

        var cliff = new bool[columns * rows];
        for (var y = 0; y < rows - 1; y++)
        {
            for (var x = 0; x < columns - 1; x++)
            {
                var level = Level(x, y);
                cliff[(y * columns) + x] = level != Level(x + 1, y) || level != Level(x, y + 1)
                    || level != Level(x + 1, y + 1);
            }
        }

        // A ramp corner's letter counts down from L by 4 a level; any other corner's counts up from A.
        char Letter(int x, int y, int foot) => Ramp(x, y)
            ? (char)('L' - (4 * (Level(x, y) - foot)))
            : (char)('A' + (Level(x, y) - foot));

        // The type a corner names, as one the map lists; null for none.
        int? Named(int x, int y) => corners[(y * columns) + x].CliffTexture is not NoType and var type
            ? Math.Clamp(type, 0, Math.Max(types.Count - 1, 0))
            : null;

        // The type and the variation of the cliff on the tile at column, row: both of the corner that names its type.
        (int Type, int Variation) LookOf(int column, int row)
        {
            foreach (var (x, y) in Asked(column, row, columns, rows))
            {
                if (Named(x, y) is { } type)
                {
                    return (type, CliffVariation(corners[(y * columns) + x]));
                }
            }

            return (0, 0);
        }

        (string Cliff, string Ramp) Folders(int type) => types.Count > 0 ? types[type] : ("Cliffs", "CliffTrans");

        var side = new bool[columns * rows];
        var modelled = new bool[columns * rows];
        var typed = new int?[columns * rows]; // whose ground a cliff or side gives its corners
        var pieces = new List<CliffPiece>();

        // A ramp's side, the two tiles from x, y along dx, dy, if one of the lines of corners at their sides is a ramp's
        // edge. Gives it its model, and says whether there is one; without one its ground is drawn, not a cliff.
        bool Side(int x, int y, int dx, int dy)
        {
            var (otherX, otherY) = (x + dy, y + dx);
            var (endX, endY) = (x + (2 * dx), y + (2 * dy));
            if (endX + dy >= columns || endY + dx >= rows)
            {
                return false;
            }

            var climbs = ramps.Edge(x + dx, y + dy, dx, dy, otherX + dx, otherY + dy);
            if (!climbs && !ramps.Edge(otherX + dx, otherY + dy, dx, dy, x + dx, y + dy))
            {
                return false;
            }

            var upAtEnd = Level(endX, endY) + Level(endX + dy, endY + dx) > Level(x, y) + Level(otherX, otherY);
            var named = upAtEnd ? Named(endX, endY) : Named(x, y);
            var type = named ?? 0;
            foreach (var index in new[] { (y * columns) + x, ((y + dy) * columns) + x + dx })
            {
                side[index] = true;
                typed[index] = named;
            }

            // The line no ramp climbs is a cliff or level beside the ramp; a model takes one without flags or bends.
            var (cliffX, cliffY) = climbs ? (otherX, otherY) : (x, y);
            var low = Math.Min(Level(x, y), Level(endX, endY));
            var otherLow = Math.Min(Level(otherX, otherY), Level(endX + dy, endY + dx));
            if (Ramp(cliffX, cliffY) || Ramp(cliffX + dx, cliffY + dy) || Ramp(cliffX + (2 * dx), cliffY + (2 * dy))
                || Level(x + dx, y + dy) != low || Level(otherX + dx, otherY + dy) != otherLow)
            {
                return false;
            }

            var folder = Folders(type).Ramp;
            var foot = Math.Min(low, otherLow);
            var (right, top) = (x + dy + (2 * dx), y + dx + (2 * dy));
            var name = string.Concat(Letter(x, top, foot), Letter(right, top, foot), Letter(right, y, foot), Letter(x, y, foot));
            if (!Variations(files, mode, folder, variations).ContainsKey(name))
            {
                return false;
            }

            pieces.Add(new CliffPiece(x, y, Path(folder, name, 0), type, (foot - 2) * 128f, 1 + dx, 1 + dy));
            modelled[(y * columns) + x] = modelled[((y + dy) * columns) + x + dx] = true;
            return true;
        }

        for (var x = 0; x < columns - 1; x++)
        {
            for (var y = 0; y < rows - 1; y++)
            {
                if (Side(x, y, 0, 1) || Side(x, y, 1, 0))
                {
                    continue;
                }

                if (!cliff[(y * columns) + x] || side[(y * columns) + x] || ramps.Tile(x, y))
                {
                    continue;
                }

                var (cliffType, raw) = LookOf(x, y);
                var cliffFolder = Folders(cliffType).Cliff;
                typed[(y * columns) + x] = cliffType;
                var lowest = Math.Min(Math.Min(Level(x, y), Level(x + 1, y)), Math.Min(Level(x, y + 1), Level(x + 1, y + 1)));
                var letters = string.Concat(
                    (char)('A' + Level(x, y + 1) - lowest),
                    (char)('A' + Level(x + 1, y + 1) - lowest),
                    (char)('A' + Level(x + 1, y) - lowest),
                    (char)('A' + Level(x, y) - lowest));
                var highest = Variations(files, mode, cliffFolder, variations).GetValueOrDefault(letters);
                var variation = raw % (highest + 1);
                pieces.Add(new CliffPiece(x, y, Path(cliffFolder, letters, variation), cliffType, (lowest - 2) * 128f));
            }
        }

        var covered = new bool[columns * rows];
        var blocked = new bool[columns * rows];
        var ground = new bool[columns * rows];
        for (var y = 0; y < rows - 1; y++)
        {
            for (var x = 0; x < columns - 1; x++)
            {
                var index = (y * columns) + x;
                var ramp = ramps.Tile(x, y);
                cliff[index] &= !side[index] && !ramp;
                covered[index] = cliff[index] || (modelled[index] && !ramp);
                blocked[index] = cliff[index] || (side[index] && !ramp);
                ground[index] = !cliff[index] && Ramp(x, y) && Ramp(x + 1, y) && Ramp(x, y + 1) && Ramp(x + 1, y + 1);
            }
        }

        return (pieces, new CliffTiles(columns, rows, cliff, side, covered, blocked, ground, typed, [.. corners.Select(corner => corner.CliffLevel)]));
    }

    // The corners a cliff on a tile has its type from, the first that names one.
    private static IEnumerable<(int X, int Y)> Asked(int column, int row, int columns, int rows)
    {
        yield return (column, row);
        yield return (column + 1, row);
        yield return (column, row + 1);
        yield return (column + 1, row + 1);
        for (var x = Math.Max(column - TypeReach, 0); x <= Math.Min(column + TypeReach, columns - 1); x++)
        {
            for (var y = Math.Max(row - TypeReach, 0); y <= Math.Min(row + TypeReach, rows - 1); y++)
            {
                yield return (x, y);
            }
        }
    }

    /// <summary>Each cliff type's texture, in the map's order: its <c>texDir</c> and <c>texFile</c>.</summary>
    public static IReadOnlyList<string> Textures(MapEnvironment terrain, IGameFiles files)
    {
        var rows = (files.Table(Table) ?? []).ToDictionary(row => row.Id, StringComparer.OrdinalIgnoreCase);
        return terrain.CliffTypes.Select(type => rows.TryGetValue(((int)type).ToRawcode(), out var row)
                ? row.Columns.GetValueOrDefault("texDir", "") + "\\" + row.Columns.GetValueOrDefault("texFile", "") + ".blp"
                : "")
            .ToList();
    }

    /// <summary>
    /// The corner's cliff variation: the top three bits of its variation byte, as HiveWE has it. War3Net splits the byte
    /// four and four, and gives the whole byte back as <c>(CliffVariation &lt;&lt; 4) | Variation</c>.
    /// </summary>
    internal static int CliffVariation(TerrainTile corner) => Raw(corner) >> 5;

    /// <summary>The corner's whole variation byte.</summary>
    internal static int Raw(TerrainTile corner) => (corner.CliffVariation << 4) | corner.Variation;

    // Each of the map's cliff types' model folders, Cliffs and CliffTrans or CityCliffs and CityCliffTrans.
    private static List<(string Cliff, string Ramp)> TypesOf(MapEnvironment terrain, IGameFiles files)
    {
        var rows = (files.Table(Table) ?? []).ToDictionary(row => row.Id, StringComparer.OrdinalIgnoreCase);
        return terrain.CliffTypes.Select(type => rows.TryGetValue(((int)type).ToRawcode(), out var row)
                ? (row.Columns.GetValueOrDefault("cliffModelDir", "Cliffs"), row.Columns.GetValueOrDefault("rampModelDir", "CliffTrans"))
                : ("Cliffs", "CliffTrans"))
            .ToList();
    }

    private static string Path(string folder, string letters, int variation) =>
        $@"Doodads\Terrain\{folder}\{folder}{letters}{variation}.mdx";

    // The models a folder has, by their letters, each with its highest variation number.
    private static Dictionary<string, int> Variations(
        IGameFiles files, GraphicsMode mode, string folder, Dictionary<string, Dictionary<string, int>> known)
    {
        if (known.TryGetValue(folder, out var found))
        {
            return found;
        }

        var name = new Regex("^" + Regex.Escape(folder) + "([A-Z]{4})([0-9]+)$", RegexOptions.IgnoreCase);
        found = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var path in files.List($"Doodads/Terrain/{folder}/", ".mdx", mode))
        {
            var match = name.Match(System.IO.Path.GetFileNameWithoutExtension(path));
            if (match.Success)
            {
                var letters = match.Groups[1].Value.ToUpperInvariant();
                found[letters] = Math.Max(found.GetValueOrDefault(letters), int.Parse(match.Groups[2].Value));
            }
        }

        return known[folder] = found;
    }
}
