using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The ground of a map that is pieced together from others'. Along a seam it is made one: the heights go over from one piece's to the
/// other's, the cliff levels follow so that no tile spans more than the cliff models cover, and the water has one shore, which holds it.
/// Where no piece lies it is flat, in the tileset's own first tile (<see cref="OpenGround"/>).
/// </summary>
internal sealed class CompositeGround
{
    private readonly PieceLayout _layout;
    private readonly int _columns;
    private readonly int _rows;

    // How far over the water the shore is that a seam gets where there was none, in levels.
    private const float Bank = 1f / 8f;

    // Which piece each corner is from, if any.
    private readonly int[] _from;

    // How many corners each is from one of a seam between two pieces, as far as matters; those have 0.
    private readonly int[] _away;

    private OpenGround? _open;

    private CompositeGround(PieceLayout layout, MapEnvironment terrain, int reach)
    {
        (_layout, Terrain) = (layout, terrain);
        (_columns, _rows) = (layout.Width + 1, layout.Height + 1);
        _from = [.. Enumerable.Range(0, _columns * _rows).Select(index => layout.OfCorner(index % _columns, index / _columns))];
        _away = Away(reach);
    }

    /// <summary>The terrain.</summary>
    public MapEnvironment Terrain { get; }

    /// <summary>The tiles whose cliffs can be others than in the pieces, by column and row.</summary>
    public HashSet<(int Column, int Row)> Followed { get; } = [];

    /// <summary>The corners of pieces that have another piece beside them, or none, by their numbers.</summary>
    public IEnumerable<int> Seams => Enumerable.Range(0, _away.Length).Where(index => _away[index] == 0).Union(Open.Edges);

    private OpenGround Open => _open ??= new OpenGround(Terrain, [.. _from.Select(piece => piece == PieceLayout.None)]);

    /// <summary>Makes the ground.</summary>
    /// <param name="layout">The pieces.</param>
    /// <param name="state">The new map's terrain as it is: its version, the game's types and water.</param>
    /// <param name="tileset">The map's tileset.</param>
    /// <param name="corner">Where its lower left corner is.</param>
    /// <param name="blend">Over how many tiles heights go from one piece's to another's.</param>
    /// <exception cref="RefusedException"><see cref="TerrainError.TileCount"/>: no map can list the tiles of all the pieces.</exception>
    public static CompositeGround Of(PieceLayout layout, TerrainState state, Tileset tileset, Vector2 corner, int blend)
    {
        var terrain = new MapEnvironment(state.NeedGround().Terrain.FormatVersion)
        {
            Tileset = tileset,
            Width = (uint)layout.Width,
            Height = (uint)layout.Height,
            Left = corner.X,
            Bottom = corner.Y,
        };
        var ground = new CompositeGround(layout, terrain, blend);
        ground.Lay(state.Types);
        ground.Blend(blend, corner => corner.Height, (corner, height) => corner.Height = height, _ => true);
        ground.Blend(blend, corner => corner.WaterHeight, (corner, height) => corner.WaterHeight = height, corner => corner.IsWater);
        ground.Open.Fray();
        ground.Open.Level();
        ground.Follow();
        ground.Open.NameCliffs();
        ground.Open.MakeRamps(state.CliffModelsIn(GraphicsMode.Sd));
        ground.Open.Slope(ground.Shore(Math.Max(blend, 1), state.WaterOf(terrain).Height));
        return ground;
    }

    /// <summary>The shadows that are baked for Classic, as each piece has them.</summary>
    public byte[] Shadows()
    {
        const int Across = Pathing.CellsAcross;
        var width = _layout.Width * Across;
        var shadows = new byte[width * _layout.Height * Across];
        for (var row = 0; row < _layout.Height; row++)
        {
            for (var column = 0; column < _layout.Width; column++)
            {
                var piece = _layout.OfTile(column, row);
                if (piece == PieceLayout.None || _layout.Pieces[piece].Shadows is not { } from)
                {
                    continue;
                }

                for (var quarter = 0; quarter < Across * Across; quarter++)
                {
                    var (x, y) = ((column * Across) + (quarter % Across), (row * Across) + (quarter / Across));
                    shadows[(y * width) + x] = from[_layout.Quarter(piece, x, y)];
                }
            }
        }

        return shadows;
    }

    // Lays the corners as the pieces have them, and the others as those of a new map.
    private void Lay(GameTypes types)
    {
        var open = new ClipCorner(new TerrainTile(), Tilesets.Tiles(Terrain.Tileset).First(), null);
        var all = Enumerable.Range(0, _from.Length).Select(index =>
        {
            var (column, row) = (index % _columns, index / _columns);
            var (isTile, tile) = (column < _layout.Width && row < _layout.Height, _layout.OfTile(column, row));
            var corner = _from[index] == PieceLayout.None ? open : _layout.Corner(_from[index], column, row);

            // A cliff's type is that of its tile, which the corner at the bottom left of it has: that one can be another piece's.
            var cliff = tile == PieceLayout.None ? null : _layout.Corner(tile, column, row).Cliff;
            return (Corner: corner, Cliff: cliff, Outside: isTile && MapSize.Outside(_layout.Margins, column, row, _layout.Width, _layout.Height));
        }).ToList();
        var (tiles, cliffs) = Lists(types, [.. all.Select(each => each.Corner.Tile).OfType<string>().Distinct()], [.. all.Select(each => each.Cliff).OfType<string>().Distinct()]);
        Terrain.TerrainTypes.AddRange(tiles.Select(types.Tile));
        Terrain.CliffTypes.AddRange(cliffs.Select(types.Cliff));
        Terrain.IsCustomTileset = !Terrain.IsDefaultTileset();
        TerrainEdit.Listed(Terrain);
        var tileAt = tiles.Index().ToDictionary(each => each.Item, each => each.Index);
        foreach (var (index, each) in all.Index())
        {
            var from = _from[index];
            var levels = from == PieceLayout.None ? 0 : _layout.Pieces[from].Levels;
            var corner = Copies.Of(each.Corner.Corner);
            corner.Texture = each.Corner.Tile is { } tile ? tileAt[tile] : 0;
            corner.CliffTexture = each.Cliff is { } cliff ? PlaceOf(cliff) : ToolRules.MostCliffTypes;
            corner.CliffLevel = Math.Clamp(corner.CliffLevel + levels, 0, GroundTools.HighestLevel);
            corner.WaterHeight = levels == 0 ? corner.WaterHeight : GroundTools.Bounded(corner.WaterHeight + levels);
            corner.IsBoundary &= from != PieceLayout.None && _layout.StaysBoundary(from, index % _columns, index / _columns);
            corner.IsEdgeTile = each.Outside;
            if (from == PieceLayout.None)
            {
                GroundTools.Vary(corner, GroundTools.AnyVariation());
            }

            Terrain.TerrainTiles.Add(corner);
        }

        // One that the list has no room for is another one of its class.
        int PlaceOf(string cliff) => cliffs.IndexOf(cliff) is >= 0 and var at ? at
            : Math.Max(cliffs.FindIndex(other => types.OfCliff(other, "cliffClass") == types.OfCliff(cliff, "cliffClass")), 0);
    }

    // The lists of tiles and cliff types: all that the pieces' maps list, one map after the other, or only what they use where those would
    // be more than an older game reads. The tile of the open ground and the one that the ground beside a cliff type shows are among them.
    private (List<string> Tiles, List<string> Cliffs) Lists(GameTypes types, IReadOnlyList<string> usedTiles, IReadOnlyList<string> usedCliffs)
    {
        var (tiles, cliffs) = With(
            _layout.Pieces.SelectMany(piece => piece.Clip.Tiles).Concat(usedTiles), _layout.Pieces.SelectMany(piece => piece.Clip.Cliffs));
        if (tiles.Count > TerrainEdit.MostOldTiles || cliffs.Count > ToolRules.MostCliffTypes)
        {
            (tiles, cliffs) = With(usedTiles, usedCliffs);
        }

        return tiles.Count > ToolRules.MostTiles
            ? throw new RefusedException(TerrainError.TileCount, Texts.Get("terrain.tooManyTiles", ("most", ToolRules.MostTiles)))
            : (tiles, cliffs);

        (List<string>, List<string>) With(IEnumerable<string> tiles, IEnumerable<string> cliffs)
        {
            // A map has a cliff type, be there a cliff or not.
            List<string> kinds = [.. cliffs.Distinct().Where(types.HasCliff)];
            kinds = kinds.Count > 0 ? kinds : [.. Tilesets.Cliffs(Terrain.Tileset).Take(1)];
            kinds = [.. kinds.Take(ToolRules.MostCliffTypes)];
            return ([.. tiles.Concat(kinds.Select(id => types.OfCliff(id, "groundTile")).Where(id => id.Length > 0)).Distinct()], kinds);
        }
    }

    // How far the corners are from a seam between two pieces, up to one more than a reach. A corner is of one that has another piece's beside
    // it.
    private int[] Away(int reach)
    {
        var away = new int[_from.Length];
        Array.Fill(away, reach + 2);
        var next = new Queue<int>();
        for (var index = 0; index < away.Length; index++)
        {
            if (_from[index] != PieceLayout.None && Around(index).Any(other => _from[other] != PieceLayout.None && _from[other] != _from[index]))
            {
                away[index] = 0;
                next.Enqueue(index);
            }
        }

        while (next.TryDequeue(out var index))
        {
            foreach (var other in Around(index).Where(other => away[other] > away[index] + 1 && away[index] <= reach))
            {
                away[other] = away[index] + 1;
                next.Enqueue(other);
            }
        }

        return away;
    }

    // Takes a height near a seam toward the mean of those around it, all the way at the seam itself and less with each corner from it.
    private void Blend(int reach, Func<TerrainTile, float> of, Action<TerrainTile, float> set, Func<TerrainTile, bool> counts)
    {
        if (reach <= 0)
        {
            return;
        }

        // What there is of the heights to the left of and below each corner.
        var corners = Terrain.TerrainTiles;
        var (sums, numbers) = (new double[(_columns + 1) * (_rows + 1)], new int[(_columns + 1) * (_rows + 1)]);
        for (var row = 0; row < _rows; row++)
        {
            for (var column = 0; column < _columns; column++)
            {
                var corner = corners[(row * _columns) + column];
                var has = _from[(row * _columns) + column] != PieceLayout.None && counts(corner);
                var at = ((row + 1) * (_columns + 1)) + column + 1;
                sums[at] = sums[at - 1] + sums[at - _columns - 1] - sums[at - _columns - 2] + (has ? of(corner) : 0);
                numbers[at] = numbers[at - 1] + numbers[at - _columns - 1] - numbers[at - _columns - 2] + (has ? 1 : 0);
            }
        }

        for (var index = 0; index < corners.Count; index++)
        {
            if (_away[index] >= reach || _from[index] == PieceLayout.None || !counts(corners[index]))
            {
                continue;
            }

            var (column, row) = (index % _columns, index / _columns);
            var (left, right) = (Math.Max(column - reach, 0), Math.Min(column + reach, _columns - 1) + 1);
            var (bottom, top) = (Math.Max(row - reach, 0), Math.Min(row + reach, _rows - 1) + 1);
            var (a, b, c, d) = (Place(right, top), Place(left, top), Place(right, bottom), Place(left, bottom));
            var mean = (float)((sums[a] - sums[b] - sums[c] + sums[d]) / (numbers[a] - numbers[b] - numbers[c] + numbers[d]));
            var part = 1f - (_away[index] / (float)reach);
            set(corners[index], float.Lerp(of(corners[index]), mean, part * part * (3f - (2f * part))));
        }

        int Place(int column, int row) => (row * (_columns + 1)) + column;
    }

    // Has the cliffs of the two sides of a seam meet, and the open ground's follow those of the pieces.
    private void Follow()
    {
        foreach (var edge in Open.Edges)
        {
            Beside(edge);
        }

        GroundTools.Follow(Terrain, new Queue<int>(Seams.Concat(Open.Steps)), index =>
        {
            Beside(index);
            return Terrain.TerrainTiles[index];
        });

        void Beside(int index)
        {
            var (column, row) = (index % _columns, index / _columns);
            Followed.UnionWith([(column - 1, row - 1), (column, row - 1), (column - 1, row), (column, row)]);
        }
    }

    // Gives the dry corners beside the water near a seam its height, whichever piece they are from. Where the land of one is lower than the
    // water of the other it becomes a bank: the water would end in the air there. Gives how high the banks of the open ground have to be.
    private Dictionary<int, float> Shore(int reach, float waterLevel)
    {
        var corners = Terrain.TerrainTiles;
        List<int> wet = [.. Enumerable.Range(0, _away.Length).Where(index => _away[index] <= reach && corners[index].IsWater)];
        List<int> edges = [.. Open.Edges.Where(index => corners[index].IsWater)];
        GroundTools.LevelShore(Terrain, edges, index => _from[index] != PieceLayout.None, index => corners[index]);
        GroundTools.LevelShore(Terrain, wet, index => _from[index] == PieceLayout.None, index => corners[index]);
        foreach (var corner in Banks(wet).Where(index => _from[index] != PieceLayout.None).Select(index => corners[index]))
        {
            corner.Height = GroundTools.Bounded(Math.Max(corner.Height, LeastOver(corner) + Bank));
        }

        return Banks(edges).Where(index => _from[index] == PieceLayout.None).ToDictionary(index => index, index => LeastOver(corners[index]) + Bank);

        // The dry corners beside some with water that shows.
        IEnumerable<int> Banks(IEnumerable<int> wet) => wet.Where(index => LeastOver(corners[index]) > corners[index].Height)
            .SelectMany(Around).Distinct().Where(index => !corners[index].IsWater);

        // The height at which a corner's ground is as high as its water.
        float LeastOver(TerrainTile corner) => corner.WaterHeight + (waterLevel / GroundRules.TileSize) - (corner.CliffLevel - 2);
    }

    private IEnumerable<int> Around(int index)
    {
        var (column, row) = (index % _columns, index / _columns);
        for (var j = Math.Max(row - 1, 0); j <= Math.Min(row + 1, _rows - 1); j++)
        {
            for (var i = Math.Max(column - 1, 0); i <= Math.Min(column + 1, _columns - 1); i++)
            {
                yield return (j * _columns) + i;
            }
        }
    }
}
