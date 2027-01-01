using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The ground of a composite map where none of the pieces lies. It is flat, at the cliff level that most of the pieces end with there, and
/// slopes up or down to each of them in as few tiles as a slope takes that is not steep.
/// </summary>
internal sealed class OpenGround
{
    // How much the ground rises or falls in a tile, in cliff levels: some 27 degrees.
    private const float Steepness = 0.5f;

    // How often the heights are evened out, so that a slope begins and ends round, and what is left then that nobody sees.
    private const int Rounds = 2;
    private const float Flat = 1f / 64f;

    private readonly MapEnvironment _terrain;
    private readonly IReadOnlyList<bool> _isOpen;
    private readonly int _columns;
    private readonly List<TerrainTile> _corners;

    // The open corners beside a piece.
    private readonly List<int> _beside;

    // The corners that ramps can be made of between the cliff levels.
    private readonly HashSet<int> _steps = [];

    /// <summary>The open ground of a map.</summary>
    /// <param name="terrain">The terrain, with the pieces' corners.</param>
    /// <param name="isOpen">Which corners are of none of the pieces, by their numbers.</param>
    public OpenGround(MapEnvironment terrain, IReadOnlyList<bool> isOpen)
    {
        (_terrain, _isOpen) = (terrain, isOpen);
        (_columns, _corners) = ((int)terrain.Width + 1, terrain.TerrainTiles);
        Edges = [.. Enumerable.Range(0, isOpen.Count).Where(index => !isOpen[index] && Around(index).Any(other => isOpen[other]))];
        _beside = [.. Edges.SelectMany(Around).Where(index => isOpen[index]).Distinct()];
    }

    /// <summary>The corners of pieces that open ground is beside, by their numbers.</summary>
    public IReadOnlyList<int> Edges { get; }

    /// <summary>The corners that go between the cliff levels, by their numbers.</summary>
    public IEnumerable<int> Steps => _steps;

    /// <summary>
    /// Gives the open ground its cliff level. To a piece that ends with another one it goes by a level in two tiles, which is how long a ramp
    /// is; beside water it does not, and there is a cliff.
    /// </summary>
    public void Level()
    {
        var level = Edges.Select(index => _corners[index]).Where(corner => !corner.IsWater).CountBy(corner => corner.CliffLevel)
            .OrderByDescending(each => each.Value).ThenBy(each => Math.Abs(each.Key - NewMapRules.CliffLevel))
            .Select(each => (int?)each.Key).FirstOrDefault() ?? NewMapRules.CliffLevel;
        foreach (var (index, corner) in _corners.Index())
        {
            corner.CliffLevel = _isOpen[index] ? level : corner.CliffLevel;
        }

        foreach (var edge in Edges.Where(index => !_corners[index].IsWater && _corners[index].CliffLevel != level))
        {
            var (from, column, row) = (_corners[edge].CliffLevel, edge % _columns, edge / _columns);
            _steps.Add(edge);
            foreach (var at in GroundTools.Within(_terrain, column, row, 2 * Math.Abs(from - level)).Where(at => _isOpen[(at.Row * _columns) + at.Column]))
            {
                // A ramp is a corner at the upper level and two at the lower one, whichever of the two is the piece's.
                var away = Math.Max(Math.Abs(at.Column - column), Math.Abs(at.Row - row));
                var there = from > level ? Math.Max(from - ((away + 1) / 2), level) : Math.Min(from + (away / 2), level);
                var corner = _corners[(at.Row * _columns) + at.Column];
                corner.CliffLevel = Math.Abs(there - level) > Math.Abs(corner.CliffLevel - level) ? there : corner.CliffLevel;
                _steps.Add((at.Row * _columns) + at.Column);
            }
        }
    }

    /// <summary>
    /// Gives the open ground, and the edges where no piece says it, the cliff type of the nearest corner that has one: what names none is of
    /// the map's first type, which can be another piece's.
    /// </summary>
    public void NameCliffs()
    {
        var next = new Queue<int>(Enumerable.Range(0, _corners.Count).Where(index => _corners[index].CliffTexture != ToolRules.MostCliffTypes));
        var types = new Dictionary<int, int>(next.Select(index => KeyValuePair.Create(index, _corners[index].CliffTexture)));
        while (next.TryDequeue(out var index))
        {
            foreach (var other in Around(index).Where(other => types.TryAdd(other, types[index])))
            {
                next.Enqueue(other);
            }
        }

        foreach (var index in Enumerable.Range(0, _corners.Count).Where(index => _isOpen[index]).Concat(Edges).Where(types.ContainsKey))
        {
            _corners[index].CliffTexture = types[index];
        }
    }

    /// <summary>
    /// Makes ramps between the cliff levels, as wide as they can be. Where one does not fit what is beside it, as at a bend of a piece's
    /// own cliff, a cliff stays.
    /// </summary>
    /// <param name="models">The cliff models that the game has.</param>
    public void MakeRamps(CliffModels models)
    {
        // A piece's own ramp stays as it is, and none climbs along a piece's edge, as its side would lie on the piece.
        var edges = Edges.ToHashSet();
        _steps.RemoveWhere(index => _corners[index].IsRamp || (edges.Contains(index) && Around(index).Any(other =>
            edges.Contains(other) && Apart(index, other) == 1f && _corners[other].CliffLevel > _corners[index].CliffLevel)));
        Flag(_steps, true);
        while (Cliffs.LooseRamps(_terrain, models).Where(_steps.Contains).ToList() is { Count: > 0 } loose)
        {
            Flag(loose, false);
            _steps.ExceptWith(loose);
        }

        // What is left where no ramp came to be would only have the game light the ground as a ramp's.
        var ramps = new Ramps(_terrain);
        Flag([.. _steps.Where(index => !ramps.Corner(index % _columns, index / _columns))], false);

        void Flag(IEnumerable<int> corners, bool isRamp)
        {
            foreach (var index in corners)
            {
                _corners[index].IsRamp = isRamp;
            }
        }
    }

    /// <summary>Has a piece's tile go on here and there beside it: the line between two tiles would be as straight as the piece's edge.</summary>
    public void Fray()
    {
        foreach (var index in _beside.Where(_ => Random.Shared.Next(2) == 0))
        {
            _corners[index].Texture = _corners[Around(index).First(other => !_isOpen[other])].Texture;
        }
    }

    /// <summary>Gives the open ground its heights, once it has its cliff levels.</summary>
    /// <param name="banks">How high it has to be at least where it holds a piece's water, by the corners' numbers.</param>
    public void Slope(IReadOnlyDictionary<int, float> banks)
    {
        // What rises to a piece and what falls to one, apart: between two pieces there can be both.
        var (up, down) = (new float[_isOpen.Count], new float[_isOpen.Count]);
        foreach (var index in _beside)
        {
            foreach (var edge in Around(index).Where(other => !_isOpen[other]))
            {
                var (height, fall) = (_corners[edge].Height, Steepness * Apart(index, edge));
                up[index] = Math.Max(up[index], height - fall);
                down[index] = Math.Max(down[index], -height - fall);
            }

            if (banks.TryGetValue(index, out var least) && least > up[index] - down[index])
            {
                (up[index], down[index]) = (Math.Max(least, 0), Math.Max(-least, 0));
            }
        }

        Spread(up);
        Spread(down);
        foreach (var (index, corner) in _corners.Index().Where(each => _isOpen[each.Index]))
        {
            corner.Height = up[index] - down[index];
        }

        for (var round = 0; round < Rounds; round++)
        {
            var heights = _corners.Select((corner, index) => _isOpen[index] ? Around(index).Average(other => _corners[other].Height) : corner.Height).ToList();
            foreach (var (index, corner) in _corners.Index().Where(each => _isOpen[each.Index]))
            {
                var height = Math.Max(heights[index], banks.GetValueOrDefault(index, float.NegativeInfinity));
                corner.Height = round == Rounds - 1 && Math.Abs(height) < Flat ? 0 : GroundTools.Bounded(height);
            }
        }
    }

    // Has each height fall off over the open ground around it, as steep as it may be.
    private void Spread(float[] heights)
    {
        var next = new PriorityQueue<int, float>(heights.Index().Where(each => each.Item > 0).Select(each => (each.Index, -each.Item)));
        while (next.TryDequeue(out var index, out var height))
        {
            if (-height < heights[index])
            {
                continue;
            }

            foreach (var other in Around(index).Where(other => _isOpen[other]))
            {
                var there = heights[index] - (Steepness * Apart(index, other));
                if (there > heights[other])
                {
                    heights[other] = there;
                    next.Enqueue(other, -there);
                }
            }
        }
    }

    private float Apart(int one, int other) => one % _columns != other % _columns && one / _columns != other / _columns ? MathF.Sqrt(2f) : 1f;

    private IEnumerable<int> Around(int index) =>
        GroundTools.Within(_terrain, index % _columns, index / _columns, 1).Select(at => (at.Row * _columns) + at.Column);
}
