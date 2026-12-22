using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map;

/// <summary>A tile or cliff type the map lists, and how many corners hold it.</summary>
/// <param name="Id">Its id, <c>Ldrt</c> or <c>CLdi</c>.</param>
/// <param name="Corners">How many of the map's corners hold it.</param>
public sealed record TypeUse(string Id, int Corners);

/// <summary>A cliff type a map can list.</summary>
/// <param name="Id">Its id, <c>CLdi</c>.</param>
/// <param name="Name">Its name, from World Editor's strings.</param>
/// <param name="Texture">Its texture's game path, for a picture of it.</param>
/// <param name="GroundTile">The tile the corners by such a cliff show, which the map must list too.</param>
public sealed record CliffChoice(string Id, string Name, string Texture, string GroundTile);

/// <summary>What a map's tileset can be made of, and what it is made of now.</summary>
/// <param name="Tileset">The map's tileset's letter.</param>
/// <param name="Tiles">The tiles the map lists, in its order.</param>
/// <param name="Cliffs">The cliff types the map lists, in its order.</param>
/// <param name="Tilesets">The game's tilesets.</param>
/// <param name="AllTiles">Every tile the game has.</param>
/// <param name="AllCliffs">Every cliff type the game has.</param>
/// <param name="MostTiles">The most tiles a map can list.</param>
/// <param name="MostCliffs">The most cliff types a map can list.</param>
public sealed record TilesetView(
    string Tileset,
    IReadOnlyList<TypeUse> Tiles,
    IReadOnlyList<TypeUse> Cliffs,
    IReadOnlyList<TilesetKind> Tilesets,
    IReadOnlyList<GroundTile> AllTiles,
    IReadOnlyList<CliffChoice> AllCliffs,
    int MostTiles,
    int MostCliffs);

/// <summary>A new tileset for the map.</summary>
/// <param name="Tileset">Its letter: the water, the light and the blight are that tileset's.</param>
/// <param name="Tiles">The tiles' ids, in their new order.</param>
/// <param name="Cliffs">The cliff types' ids, in their new order.</param>
/// <param name="ReplaceTiles">What the corners holding a tile get in its place, by its id; the others keep theirs.</param>
/// <param name="ReplaceCliffs">What the corners holding a cliff type get in its place, by its id.</param>
public sealed record TilesetEdit(
    string Tileset,
    IReadOnlyList<string> Tiles,
    IReadOnlyList<string> Cliffs,
    IReadOnlyDictionary<string, string> ReplaceTiles,
    IReadOnlyDictionary<string, string> ReplaceCliffs);

/// <summary>A rectangle of corners, both ends included.</summary>
/// <param name="Left">The first corner's column.</param>
/// <param name="Bottom">The first corner's row.</param>
/// <param name="Right">The last corner's column.</param>
/// <param name="Top">The last corner's row.</param>
public sealed record CornerArea(int Left, int Bottom, int Right, int Top);

/// <summary>
/// What World Editor's Advanced menu does to the whole terrain: its tileset, tiles and cliff types replaced, its cliff
/// levels moved, its heights and ground variations set anew. Each is one undo step, and only the pathing cells near what
/// changed are worked out again.
/// </summary>
public sealed partial class TerrainEditor
{
    /// <summary>The most cliff types a map lists: a corner's four bits, whose 15 means none (*claim*, HiveWE).</summary>
    public const int MostCliffs = 15;

    /// <summary>What the map's tileset is made of, and everything it can be made of, in a graphics mode.</summary>
    public TilesetView TilesetOf(string mode)
    {
        var tiles = new int[Math.Max(_terrain.TerrainTypes.Count, 1)];
        var cliffs = new int[Math.Max(_terrain.CliffTypes.Count, 1)];
        foreach (var corner in _terrain.TerrainTiles)
        {
            tiles[Math.Min(corner.Texture, tiles.Length - 1)]++;
            if (corner.CliffTexture < cliffs.Length)
            {
                cliffs[corner.CliffTexture]++;
            }
        }

        var listed = _terrain.TerrainTypes.Select(type => FourCC.Text((int)type)).ToList();
        var strings = GameText.Strings(_files.File(@"UI\WorldEditStrings.txt", "sd"));
        return new TilesetView(
            ((char)_terrain.Tileset).ToString(),
            listed.Select((id, at) => new TypeUse(id, tiles[at])).ToList(),
            _terrain.CliffTypes.Select((type, at) => new TypeUse(FourCC.Text((int)type), cliffs[at])).ToList(),
            Tilesets.All(),
            (_files.Table("TerrainArt/Terrain.slk") ?? []).Where(row => row.Id.Length == 4)
                .Select(row => TileOf(row.Id, row.Columns, mode, listed.Contains(row.Id))).ToList(),
            (_files.Table("TerrainArt/CliffTypes.slk") ?? []).Where(row => row.Id.Length == 4).Select(row => new CliffChoice(
                row.Id,
                strings.GetValueOrDefault(row.Columns.GetValueOrDefault("name", ""), row.Id),
                row.Columns.GetValueOrDefault("texDir", "") + "\\" + row.Columns.GetValueOrDefault("texFile", "") + ".blp",
                row.Columns.GetValueOrDefault("groundTile", ""))).ToList(),
            MostTiles,
            MostCliffs);
    }

    /// <summary>
    /// The edit that makes the map <paramref name="letter"/>'s tileset with that tileset's own tiles and cliff types: each
    /// of the map's tiles becomes the one <c>Terrain.slk</c>'s <c>convertTo</c> names there, each cliff type the one of
    /// its class.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such tileset.</exception>
    public TilesetEdit Converted(string letter)
    {
        var tileset = TilesetNamed(letter);
        var tiles = Tilesets.Tiles(tileset).ToList();
        var cliffs = Tilesets.Cliffs(tileset).ToList();
        var rows = (_files.Table("TerrainArt/Terrain.slk") ?? []).ToDictionary(row => row.Id, StringComparer.Ordinal);
        var classes = (_files.Table("TerrainArt/CliffTypes.slk") ?? [])
            .ToDictionary(row => row.Id, row => row.Columns.GetValueOrDefault("cliffClass", ""), StringComparer.Ordinal);
        string Tile(string id) => tiles.Contains(id)
            ? id
            : (rows.TryGetValue(id, out var row) ? row.Columns.GetValueOrDefault("convertTo", "").Split(',') : [])
                .Select(each => each.Trim()).FirstOrDefault(tiles.Contains) ?? tiles[0];
        string Cliff(string id) => cliffs.Contains(id)
            ? id
            : cliffs.FirstOrDefault(each => classes.GetValueOrDefault(each) == classes.GetValueOrDefault(id)) ?? cliffs[0];
        return new TilesetEdit(
            letter,
            tiles,
            cliffs,
            _terrain.TerrainTypes.Select(type => FourCC.Text((int)type)).Distinct().ToDictionary(id => id, Tile),
            _terrain.CliffTypes.Select(type => FourCC.Text((int)type)).Distinct().ToDictionary(id => id, Cliff));
    }

    /// <summary>
    /// Gives the map another tileset, list of tiles or list of cliff types. A cliff type's ground tile joins the list
    /// when it is not in it.
    /// </summary>
    /// <exception cref="ArgumentException">An id is unknown, a list is empty or too long, or a used type has no successor.</exception>
    public void SetTileset(TilesetEdit edit)
    {
        var tileset = TilesetNamed(edit.Tileset);
        var known = (_files.Table("TerrainArt/Terrain.slk") ?? []).Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
        var ground = (_files.Table("TerrainArt/CliffTypes.slk") ?? [])
            .ToDictionary(row => row.Id, row => row.Columns.GetValueOrDefault("groundTile", ""), StringComparer.Ordinal);
        var tiles = edit.Tiles.Distinct().ToList();
        var cliffs = edit.Cliffs.Distinct().ToList();
        if (tiles.Concat(cliffs.Select(id => ground.GetValueOrDefault(id, ""))).FirstOrDefault(id => !known.Contains(id)) is { } unknown)
        {
            throw new ArgumentException(Texts.Get("app.terrain.noTile", ("tile", unknown)));
        }

        tiles.AddRange(cliffs.Select(id => ground[id]).Where(id => !tiles.Contains(id)).Distinct().ToList());
        if (tiles.Count > MostTiles)
        {
            throw new ArgumentException(Texts.Get("app.terrain.tooManyTiles", ("most", MostTiles.ToString())));
        }

        if (tiles.Count == 0 || cliffs.Count is 0 or > MostCliffs)
        {
            throw new ArgumentException(Texts.Get("app.terrain.cliffCount", ("most", MostCliffs.ToString())));
        }

        var oldTiles = _terrain.TerrainTypes.Select(type => FourCC.Text((int)type)).ToList();
        var oldCliffs = _terrain.CliffTypes.Select(type => FourCC.Text((int)type)).ToList();
        var newTiles = Successors(oldTiles, tiles, edit.ReplaceTiles);
        var newCliffs = Successors(oldCliffs, cliffs, edit.ReplaceCliffs);
        Whole(stroke =>
        {
            for (var index = 0; index < _terrain.TerrainTiles.Count; index++)
            {
                var corner = _terrain.TerrainTiles[index];
                var texture = corner.Texture < newTiles.Count ? newTiles[corner.Texture] : 0;
                var cliff = corner.CliffTexture < newCliffs.Count ? newCliffs[corner.CliffTexture] : corner.CliffTexture;
                var other = corner.Texture < oldTiles.Count && oldTiles[corner.Texture] != tiles[texture];
                if (texture != corner.Texture || cliff != corner.CliffTexture)
                {
                    stroke.Touch(_terrain, index, other);
                    (corner.Texture, corner.CliffTexture) = (texture, cliff);
                }
            }

            _terrain.Tileset = tileset;
            _terrain.TerrainTypes.Clear();
            _terrain.TerrainTypes.AddRange(tiles.Select(id => (TerrainType)id.FromRawcode()));
            _terrain.CliffTypes.Clear();
            _terrain.CliffTypes.AddRange(cliffs.Select(id => (CliffType)id.FromRawcode()));
            _terrain.IsCustomTileset = !_terrain.IsDefaultTileset();
            if (tiles.Count > MostOldTiles)
            {
                _terrain.FormatVersion = MapEnvironmentFormatVersion.v12;
            }
        });

        // The numbers in the new list of what holds each old number.
        static List<int> Successors(List<string> old, List<string> now, IReadOnlyDictionary<string, string> replace) =>
            old.Select(id => Math.Max(now.IndexOf(replace.GetValueOrDefault(id) ?? id), 0)).ToList();
    }

    /// <summary>
    /// Gives the corners that hold tile <paramref name="from"/> tile <paramref name="to"/>, and with
    /// <paramref name="swap"/> the other way round too, in <paramref name="area"/> or everywhere. Gives how many changed.
    /// </summary>
    /// <exception cref="ArgumentException">A tile is unknown, or the list is full.</exception>
    public int ReplaceTiles(string from, string to, bool swap, CornerArea? area = null)
    {
        EndStroke();
        var old = _terrain.TerrainTypes.FindIndex(type => FourCC.Text((int)type) == from);
        if (old < 0 || from == to)
        {
            return 0;
        }

        return Whole(stroke =>
        {
            var next = TextureOf(to);
            foreach (var index in Corners(area))
            {
                var corner = _terrain.TerrainTiles[index];
                if (corner.Texture == old || (swap && corner.Texture == next))
                {
                    stroke.Touch(_terrain, index, true);
                    corner.Texture = corner.Texture == old ? next : old;
                }
            }
        });
    }

    /// <summary>
    /// Replaces a tile or, with <paramref name="cliffs"/>, a cliff type by another, both by their ids; see
    /// <see cref="ReplaceTiles"/> and <see cref="ReplaceCliffs"/>. Gives how many corners changed.
    /// </summary>
    /// <exception cref="ArgumentException">A tile is unknown, or the list is full.</exception>
    public int ReplaceTypes(string from, string to, bool cliffs, bool swap, CornerArea? area = null)
    {
        int Number(string id) => _terrain.CliffTypes.FindIndex(type => FourCC.Text((int)type) == id);
        return cliffs ? ReplaceCliffs(Number(from), Number(to), swap, area) : ReplaceTiles(from, to, swap, area);
    }

    /// <summary>
    /// Gives the corners that hold cliff type <paramref name="from"/> cliff type <paramref name="to"/> (their numbers in
    /// the map's list), and with <paramref name="swap"/> the other way round too. Gives how many changed.
    /// </summary>
    public int ReplaceCliffs(int from, int to, bool swap, CornerArea? area = null)
    {
        EndStroke();
        if (from == to || from < 0 || to < 0 || Math.Max(from, to) >= _terrain.CliffTypes.Count)
        {
            return 0;
        }

        return Whole(stroke =>
        {
            foreach (var index in Corners(area))
            {
                var corner = _terrain.TerrainTiles[index];
                if (corner.CliffTexture == from || (swap && corner.CliffTexture == to))
                {
                    stroke.Touch(_terrain, index, false);
                    corner.CliffTexture = corner.CliffTexture == from ? to : from;
                }
            }
        });
    }

    /// <summary>
    /// Moves every cliff level, and the water with it, by <paramref name="by"/> levels, or as many of them as keep all
    /// corners within the levels a map holds. Gives how many levels they moved.
    /// </summary>
    public int AdjustCliffs(int by)
    {
        EndStroke();
        var corners = _terrain.TerrainTiles;
        by = Math.Clamp(by, -corners.Min(corner => corner.CliffLevel), GroundTools.HighestLevel - corners.Max(corner => corner.CliffLevel));
        if (by != 0)
        {
            Whole(stroke =>
            {
                for (var index = 0; index < corners.Count; index++)
                {
                    // Every slope and depth stays, so the pathing does too.
                    stroke.Touch(_terrain, index, false);
                    corners[index].CliffLevel += by;
                    corners[index].WaterHeight = Math.Clamp(corners[index].WaterHeight + by, GroundTools.Lowest, GroundTools.Highest);
                }
            });
        }

        return by;
    }

    /// <summary>
    /// Sets every corner's height to <paramref name="height"/> game units above its cliff level, then moves each up or
    /// down by chance, up to <paramref name="noise"/> units. Gives how many corners changed.
    /// </summary>
    public int ResetHeights(float height, float noise, CornerArea? area = null) => Whole(stroke =>
    {
        foreach (var index in Corners(area))
        {
            var corner = _terrain.TerrainTiles[index];
            var by = noise == 0 ? 0 : ((Random.Shared.NextSingle() * 2f) - 1f) * noise;
            var next = Math.Clamp((height + by) / 128f, GroundTools.Lowest, GroundTools.Highest);
            if (corner.Height != next)
            {
                stroke.Touch(_terrain, index, true);
                corner.Height = next;
            }
        }
    });

    /// <summary>Gives every corner a ground variation by chance, as often as World Editor gives each; how many corners.</summary>
    public int ResetVariations(CornerArea? area = null) => Whole(stroke =>
    {
        foreach (var index in Corners(area))
        {
            stroke.Touch(_terrain, index, false);
            GroundTools.Vary(_terrain.TerrainTiles[index], GroundTools.AnyVariation());
        }
    });

    // The corners of an area, clamped to the map; all of them without one.
    private IEnumerable<int> Corners(CornerArea? area)
    {
        var (width, height) = ((int)_terrain.Width, (int)_terrain.Height);
        var (left, bottom, right, top) = area == null
            ? (0, 0, width, height)
            : (Math.Max(area.Left, 0), Math.Max(area.Bottom, 0), Math.Min(area.Right, width), Math.Min(area.Top, height));
        for (var row = bottom; row <= top; row++)
        {
            for (var column = left; column <= right; column++)
            {
                yield return (row * (width + 1)) + column;
            }
        }
    }

    // Makes a change to any of the corners and the tile list as one undo step; `change` touches each corner in the stroke
    // before it changes it. The things follow the ground, and the page finds what to redraw in Redrawn. Gives how many
    // corners changed.
    private int Whole(Action<OpenStroke> change)
    {
        EndStroke();
        var stroke = new OpenStroke(TileList.Of(_terrain), TerrainGrid.From(_terrain, _waterLevel), 0, 0);
        change(stroke);
        var lists = !stroke.Tiles.Same(TileList.Of(_terrain));
        if (stroke.Corners.Count == 0 && !lists)
        {
            return 0;
        }

        SyncTileset();
        Settle(stroke);
        Keep(stroke, Shown(stroke, lists));
        Version++;
        return stroke.Corners.Count;
    }

    // Works the cliffs and the pathing near the corners a stroke touched out again.
    private void Settle(OpenStroke stroke)
    {
        TilesChanged();
        CliffsChanged();
        if (_pathingFile == null || stroke.Repathed.Count == 0)
        {
            return;
        }

        var (columns, wide, high) = ((int)_terrain.Width + 1, (int)_terrain.Width, (int)_terrain.Height);
        var near = new HashSet<(int, int)>();
        foreach (var index in stroke.Repathed)
        {
            for (var row = (index / columns) - 2; row <= (index / columns) + 1; row++)
            {
                for (var column = (index % columns) - 2; column <= (index % columns) + 1; column++)
                {
                    if (column >= 0 && row >= 0 && column < wide && row < high && near.Add((column, row)))
                    {
                        ForCells(column, row, column, row, cell => stroke.Cells.TryAdd(cell, _cells[cell]));
                    }
                }
            }
        }

        _pathing.Rebuild(_cells, 0, 0, wide - 1, high - 1, (column, row) => near.Contains((column, row)));
    }

    // Notes what a change to the corners has the page redraw, and moves the things with the ground.
    private List<(int Number, War3Net.Build.Widget.WidgetData Thing, float Before, float After)> Shown(OpenStroke stroke, bool lists)
    {
        var columns = (int)_terrain.Width + 1;
        foreach (var index in stroke.Corners.Keys)
        {
            _unseen.Add(index % columns, index / columns);
        }

        var rises = Rise(stroke.Ground, stroke.Corners.Keys);
        _unseen.Cliffs = true;
        _unseen.Tiles |= lists;
        _unseen.Things |= rises.Count > 0;
        return rises;
    }

    private GroundTile TileOf(string id, IReadOnlyDictionary<string, string> row, string mode, bool inMap)
    {
        var stem = row.GetValueOrDefault("dir", "") + "\\" + row.GetValueOrDefault("file", "");
        return new GroundTile(id, row.GetValueOrDefault("comment", id), TerrainTextures.HdOrClassic(_files, stem, mode), inMap);
    }

    private static Tileset TilesetNamed(string letter) =>
        letter.Length == 1 && Enum.IsDefined((Tileset)letter[0]) && letter[0] != 0
            ? (Tileset)letter[0]
            : throw new ArgumentException(Texts.Get("app.terrain.noTileset", ("letter", letter)));
}
