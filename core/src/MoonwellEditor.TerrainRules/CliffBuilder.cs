using MoonwellEditor.MapScript;
using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules;

/// <summary>Finds the cliff and ramp models of one terrain (<see cref="Cliffs"/> says how the game has them).</summary>
internal sealed class CliffBuilder
{
    // What a corner that names no cliff type holds.
    private const int NoType = 15;

    // How far around a corner a cliff that names no type looks for one.
    private const int TypeReach = 2;

    private readonly int _columns;
    private readonly int _rows;
    private readonly List<TerrainTile> _corners;
    private readonly IReadOnlyList<CliffFolders> _types;
    private readonly CliffModels _models;
    private readonly Ramps _ramps;

    // Of each tile: whether its corners are of different levels; whether it is one of a ramp's side, one with all its corners flagged,
    // and one that has a model; and whose ground a cliff or side gives its corners.
    private readonly bool[] _uneven;
    private readonly bool[] _side;
    private readonly bool[] _flagged;
    private readonly bool[] _modelled;
    private readonly int?[] _typed;

    private readonly List<CliffPiece> _pieces = [];

    // The ramps' sides that have a model, by the tiles that they lie over, with the line that a ramp climbs; and the corners of those that
    // have none.
    private readonly Dictionary<int, (RampSide Side, int Line)> _sides = [];
    private readonly List<int> _bare = [];

    /// <summary>Makes one for a terrain.</summary>
    /// <param name="terrain">The terrain.</param>
    /// <param name="types">The folders of each of its cliff types.</param>
    /// <param name="models">The models the game has.</param>
    public CliffBuilder(MapEnvironment terrain, IReadOnlyList<CliffFolders> types, CliffModels models)
    {
        _columns = (int)terrain.Width + 1;
        _rows = (int)terrain.Height + 1;
        _corners = terrain.TerrainTiles;
        _types = types;
        _models = models;
        _ramps = new Ramps(terrain);
        var tiles = _columns * _rows;
        (_uneven, _side, _flagged, _modelled) = (new bool[tiles], new bool[tiles], new bool[tiles], new bool[tiles]);
        _typed = new int?[tiles];
    }

    /// <summary>Finds them.</summary>
    public (IReadOnlyList<CliffPiece> Pieces, CliffTiles Tiles) Build()
    {
        for (var row = 0; row < _rows - 1; row++)
        {
            for (var column = 0; column < _columns - 1; column++)
            {
                var level = Level(column, row);
                _uneven[At(column, row)] = level != Level(column + 1, row) || level != Level(column, row + 1)
                    || level != Level(column + 1, row + 1);
            }
        }

        for (var column = 0; column < _columns - 1; column++)
        {
            for (var row = 0; row < _rows - 1; row++)
            {
                if (!AddSide(new RampSide(column, row, 0, 1)) && !AddSide(new RampSide(column, row, 1, 0))
                    && _uneven[At(column, row)] && !_side[At(column, row)] && !_ramps.Tile(column, row))
                {
                    AddCliff(column, row);
                }
            }
        }

        return (_pieces, new CliffTiles(_columns, Tiles(), _typed, [.. _corners.Select(corner => corner.CliffLevel)]));
    }

    /// <summary>The ramp-flagged corners where a ramp does not fit what is beside it (<see cref="Cliffs.LooseRamps"/>), once all is built.</summary>
    public IReadOnlyList<int> Loose()
    {
        var loose = new HashSet<int>(_bare);
        for (var row = 0; row < _rows - 1; row++)
        {
            for (var column = 0; column < _columns - 1; column++)
            {
                // The edge that the tile has with the one below, and with the one to the left.
                Meet(At(column, row), At(column + 1, row), row > 0 ? At(column, row - 1) : null);
                Meet(At(column, row), At(column, row + 1), column > 0 ? At(column - 1, row) : null);
            }
        }

        return [.. loose.Where(index => _corners[index].IsRamp)];

        void Meet(int from, int to, int? beside)
        {
            if (beside is { } other && _corners[from].CliffLevel != _corners[to].CliffLevel && IsSlope(from, from, to) != IsSlope(other, from, to))
            {
                loose.UnionWith([from, to]);
            }
        }
    }

    // Whether an edge of a tile, between corners of different levels, is a slope there and not a cliff's steps.
    private bool IsSlope(int tile, int from, int to)
    {
        if (_ramps.Tile(tile % _columns, tile / _columns))
        {
            return true;
        }

        if (!_side[tile])
        {
            return false;
        }

        return !_sides.TryGetValue(tile, out var its)
            || (IsOn(from) && IsOn(to));

        bool IsOn(int corner) => Enumerable.Range(0, 3).Any(step => At(its.Side.Corner(step, its.Line)) == corner);
    }

    private CliffTile[] Tiles()
    {
        var tiles = new CliffTile[_columns * _rows];
        for (var row = 0; row < _rows - 1; row++)
        {
            for (var column = 0; column < _columns - 1; column++)
            {
                var at = At(column, row);
                var ramp = _ramps.Tile(column, row);
                var cliff = _uneven[at] && !_side[at] && !ramp;
                var ground = !cliff && IsRamp(column, row) && IsRamp(column + 1, row) && IsRamp(column, row + 1)
                    && IsRamp(column + 1, row + 1);
                tiles[at] = (cliff ? CliffTile.Cliff : 0)
                    | (_side[at] ? CliffTile.Side : 0)
                    | (cliff || (_modelled[at] && !ramp) ? CliffTile.Covered : 0)
                    | (cliff || _flagged[at] || (_side[at] && !ramp) ? CliffTile.Blocks : 0)
                    | (ground ? CliffTile.RampGround : 0);
            }
        }

        return tiles;
    }

    // Gives two tiles a model if they are a ramp's side: if one of the lines of corners along them is a ramp's edge. False when they are
    // none, or there is no model for them: their ground is drawn then, not a cliff.
    private bool AddSide(RampSide side)
    {
        var (endColumn, endRow) = side.Corner(2, 1);
        if (endColumn >= _columns || endRow >= _rows)
        {
            return false;
        }

        // A ramp's edge has a flagged middle, which most tiles are far from.
        if (!IsRamp(side.Corner(1, 0)) && !IsRamp(side.Corner(1, 1)))
        {
            return false;
        }

        var climbs = IsEdge(side, 0);
        if (!climbs && !IsEdge(side, 1))
        {
            return false;
        }

        var upAtEnd = Level(side.Corner(2, 0)) + Level(side.Corner(2, 1)) > Level(side.Corner(0, 0)) + Level(side.Corner(0, 1));
        var named = Named(side.Corner(upAtEnd ? 2 : 0, 0));
        var (first, second) = (At(side.Corner(0, 0)), At(side.Corner(1, 0)));
        _side[first] = _side[second] = true;
        _typed[first] = _typed[second] = named;
        if (IsFlagged(side, 0) && IsFlagged(side, 1))
        {
            _flagged[first] = _flagged[second] = true;
        }

        // The line no ramp climbs is a cliff or level beside the ramp.
        var cliff = climbs ? 1 : 0;
        if (SidePiece(side, cliff, named ?? 0) is not { } piece)
        {
            // The ramp fits once that line is no ramp; if it is none already, this ramp cannot be there.
            var line = HasFlag(side, cliff) ? cliff : 1 - cliff;
            _bare.AddRange(Enumerable.Range(0, 3).Select(step => At(side.Corner(step, line))));
            return false;
        }

        _pieces.Add(piece);
        _sides[first] = _sides[second] = (side, 1 - cliff);
        _modelled[first] = _modelled[second] = true;
        return true;
    }

    // The model of a ramp's side, whose cliff is along one of its lines; null when the game has none. A model takes a cliff without
    // flags, and lines without bends.
    private CliffPiece? SidePiece(RampSide side, int cliff, int type)
    {
        var lows = new[] { 0, 1 }.Select(line => Math.Min(Level(side.Corner(0, line)), Level(side.Corner(2, line)))).ToArray();
        if (HasFlag(side, cliff) || Level(side.Corner(1, 0)) != lows[0] || Level(side.Corner(1, 1)) != lows[1])
        {
            return null;
        }

        var foot = Math.Min(lows[0], lows[1]);
        var (left, bottom) = side.Corner(0, 0);
        var (right, top) = side.Corner(2, 1);
        var letters = new string([Letter(left, top, foot), Letter(right, top, foot), Letter(right, bottom, foot), Letter(left, bottom, foot)]);
        var folder = FoldersOf(type).Ramp;
        return _models.In(folder).ContainsKey(letters)
            ? new CliffPiece(left, bottom, Path(folder, letters, 0), type, HeightOf(foot), right - left, top - bottom)
            : null;
    }

    private void AddCliff(int column, int row)
    {
        var (type, variation) = LookOf(column, row);
        _typed[At(column, row)] = type;
        var (right, top) = (column + 1, row + 1);
        var foot = Math.Min(Math.Min(Level(column, row), Level(right, row)), Math.Min(Level(column, top), Level(right, top)));
        var letters = new string([Above(column, top, foot), Above(right, top, foot), Above(right, row, foot), Above(column, row, foot)]);
        var folder = FoldersOf(type).Cliff;
        var last = _models.In(folder).GetValueOrDefault(letters);
        _pieces.Add(new CliffPiece(column, row, Path(folder, letters, variation % (last + 1)), type, HeightOf(foot)));
    }

    // The type and the variation of the cliff on a tile: both of the corner that names its type.
    private (int Type, int Variation) LookOf(int column, int row)
    {
        foreach (var (x, y) in Asked(column, row))
        {
            if (Named((x, y)) is { } type)
            {
                return (type, Cliffs.CliffVariation(_corners[At(x, y)]));
            }
        }

        return (0, 0);
    }

    // The corners a cliff on a tile has its type from, the first that names one.
    private IEnumerable<(int Column, int Row)> Asked(int column, int row)
    {
        yield return (column, row);
        yield return (column + 1, row);
        yield return (column, row + 1);
        yield return (column + 1, row + 1);
        for (var x = Math.Max(column - TypeReach, 0); x <= Math.Min(column + TypeReach, _columns - 1); x++)
        {
            for (var y = Math.Max(row - TypeReach, 0); y <= Math.Min(row + TypeReach, _rows - 1); y++)
            {
                yield return (x, y);
            }
        }
    }

    // The type a corner names, as one the map lists; null for none.
    private int? Named((int Column, int Row) corner) => _corners[At(corner)].CliffTexture is not NoType and var type
        ? Math.Clamp(type, 0, Math.Max(_types.Count - 1, 0))
        : null;

    private CliffFolders FoldersOf(int type) => _types.Count > 0 ? _types[type] : CliffFolders.Usual;

    // Whether a ramp climbs along one line of a side and none along the other.
    private bool IsEdge(RampSide side, int line)
    {
        var (column, row) = side.Corner(1, line);
        var (besideColumn, besideRow) = side.Corner(1, 1 - line);
        return _ramps.Edge(column, row, side.Across, side.Up, besideColumn, besideRow);
    }

    private bool IsFlagged(RampSide side, int line) =>
        IsRamp(side.Corner(0, line)) && IsRamp(side.Corner(1, line)) && IsRamp(side.Corner(2, line));

    private bool HasFlag(RampSide side, int line) =>
        IsRamp(side.Corner(0, line)) || IsRamp(side.Corner(1, line)) || IsRamp(side.Corner(2, line));

    // A corner's letter in a model's name: it counts up from A with the corner's level.
    private char Above(int column, int row, int foot) => (char)('A' + (Level(column, row) - foot));

    // The same in the name of a ramp's model, where a ramp corner's counts down from L by 4 a level.
    private char Letter(int column, int row, int foot) =>
        IsRamp(column, row) ? (char)('L' - (4 * (Level(column, row) - foot))) : Above(column, row, foot);

    private static float HeightOf(int level) => (level - 2) * 128f;

    private static string Path(string folder, string letters, int variation) =>
        $@"Doodads\Terrain\{folder}\{folder}{letters}{variation}.mdx";

    private int At(int column, int row) => (row * _columns) + column;

    private int At((int Column, int Row) corner) => At(corner.Column, corner.Row);

    private int Level(int column, int row) => _corners[At(column, row)].CliffLevel;

    private int Level((int Column, int Row) corner) => _corners[At(corner)].CliffLevel;

    private bool IsRamp(int column, int row) => _corners[At(column, row)].IsRamp;

    private bool IsRamp((int Column, int Row) corner) => _corners[At(corner)].IsRamp;

    // The two tiles from a corner on that go right (1, 0) or up (0, 1), which may be a ramp's side.
    private readonly record struct RampSide(int Column, int Row, int Across, int Up)
    {
        // The corner after so many tiles (0 to 2) on one of the two lines along them: 0 for the one from the first corner.
        public (int Column, int Row) Corner(int step, int line) =>
            (Column + (step * Across) + (line * Up), Row + (step * Up) + (line * Across));
    }
}
