using War3Net.Build.Environment;

namespace MoonwellEditor.MapScript;

/// <summary>
/// Where a terrain's ramp-flagged corners make a ramp. The game asks for more than the flags (seen in 3.0.1, by pictures
/// and by the heights of 1,474 ramp corners: this gives all but two in tight bends, and eight at a drop of three levels).
/// A ramp climbs along three flagged corners in a line, its high corner one cliff level above the low one and its foot,
/// the corner beyond, as low as that. Beside the line nothing lies lower than the ramp or more than a level above its low
/// corner. Flagged corners without such a line, as those squeezed between two cliffs with no foot, are the plain cliff.
/// </summary>
public sealed class Ramps
{
    private static readonly (int X, int Y)[] Ways = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly IReadOnlyList<TerrainTile> _corners;
    private readonly int _columns;
    private readonly int _rows;

    /// <summary>The ramps of <paramref name="terrain"/> as it is each time one is asked for.</summary>
    public Ramps(MapEnvironment terrain)
    {
        _corners = terrain.TerrainTiles;
        _columns = (int)terrain.Width + 1;
        _rows = (int)terrain.Height + 1;
    }

    /// <summary>
    /// Whether a cliff tile is a ramp's ground and not a cliff: three or four of its corners are ramp-flagged, its corners
    /// are not high at two across from each other and low at the others, and a ramp climbs along one of its edges.
    /// </summary>
    public bool Tile(int column, int row)
    {
        var (right, top) = (column + 1, row + 1);
        var flagged = (Flagged(column, row) ? 1 : 0) + (Flagged(right, row) ? 1 : 0) + (Flagged(column, top) ? 1 : 0)
            + (Flagged(right, top) ? 1 : 0);
        return flagged >= 3
            && !(Level(column, row) == Level(right, top) && Level(column, top) == Level(right, row))
            && (Climbs(column, row, 1, 0) || Climbs(right, row, -1, 0) || Climbs(column, top, 1, 0) || Climbs(right, top, -1, 0)
                || Climbs(column, row, 0, 1) || Climbs(column, top, 0, -1) || Climbs(right, row, 0, 1) || Climbs(right, top, 0, -1));
    }

    /// <summary>Whether a ramp climbs along a corner, or has it in a bend: a ramp-flagged corner can also be one where no ramp is.</summary>
    public bool Corner(int column, int row) =>
        Ways.Any(way => Climbs(column, row, way.X, way.Y) || Climbs(column - way.X, row - way.Y, way.X, way.Y)
            || Climbs(column + way.X, row + way.Y, way.X, way.Y))
        || (Flagged(column, row) && Enumerable.Range(0, 4).Select(tile => (Column: column - (tile % 2), Row: row - (tile / 2)))
            .Any(tile => Inside(tile.Column, tile.Row) && Inside(tile.Column + 1, tile.Row + 1) && Tile(tile.Column, tile.Row)));

    /// <summary>
    /// Whether the line of three corners along <paramref name="x"/>, <paramref name="y"/>, by its middle one, is a ramp's
    /// edge toward the line beside it at <paramref name="besideX"/>, <paramref name="besideY"/>: a ramp climbs along it
    /// and none along the other. A ramp's bend is no edge: there some of the other's corners are flagged too, at other
    /// levels. (In the game a few corners in tight bends still take the cliff's ground.)
    /// </summary>
    public bool Edge(int column, int row, int x, int y, int besideX, int besideY)
    {
        bool Line(int middleX, int middleY) => Climbs(middleX, middleY, x, y) || Climbs(middleX, middleY, -x, -y);
        if (!Line(column, row) || Line(besideX, besideY))
        {
            return false;
        }

        var ends = new[] { -1, 0, 1 }.Select(at => (X: column + (at * x), Y: row + (at * y))).ToList();
        return Level(ends[0].X, ends[0].Y) != Level(ends[2].X, ends[2].Y) // not a trench one corner wide
            && (ends.All(end => !Flagged(end.X + besideX - column, end.Y + besideY - row))
                || ends.All(end => Level(end.X + besideX - column, end.Y + besideY - row) == Level(end.X, end.Y)));
    }

    /// <summary>
    /// How far a ramp raises a corner above its cliff level: 64, half a level, where one ramp climbs from it. In a bend,
    /// 96 where two climb from it and 32 where the higher corner is only diagonal, each if a ramp climbs from both corners
    /// beside it too, and from each of them that one alone; else a bend raises nothing, nor does a trench one corner wide.
    /// </summary>
    public float Raise(int column, int row)
    {
        if (!Flagged(column, row))
        {
            return 0;
        }

        var ways = Ways.Where(way => Climbs(column, row, way.X, way.Y)).ToList();
        if (ways.Count == 2 && ways[0].X != 0 && ways[1].X == 0)
        {
            var (x, y) = (ways[0].X, ways[1].Y);
            return OnlyClimbs(column - x, row, 0, y) && OnlyClimbs(column, row - y, x, 0) ? 96 : 0;
        }

        if (ways.Count > 0)
        {
            return ways.Count == 1 ? 64 : 0;
        }

        var raised = 0;
        foreach (var x in new[] { -1, 1 })
        {
            foreach (var y in new[] { -1, 1 })
            {
                if (Flagged(column + x, row + y) && Level(column + x, row + y) == Level(column, row) + 1
                    && OnlyClimbs(column + x, row, 0, y) && OnlyClimbs(column, row + y, x, 0))
                {
                    raised += 32;
                }
            }
        }

        return raised;
    }

    // Whether a ramp climbs from the low corner at column, row to the one x, y away.
    private bool Climbs(int column, int row, int x, int y)
    {
        if (!Flagged(column, row) || !Flagged(column + x, row + y) || !Flagged(column - x, row - y))
        {
            return false;
        }

        var low = Level(column, row);
        var foot = Level(column - x, row - y);
        return Level(column + x, row + y) == low + 1 && Clear(1) && Clear(-1)
            && (foot == low || (foot == low + 1 && Wide(1) && Wide(-1)));

        // Whether the corners beside the line, on one side, leave room for it: none lower than its low corner and foot,
        // none more than a level above them. The map's end does.
        bool Clear(int side)
        {
            var (besideX, besideY) = (column + (side * y), row + (side * x));
            return !Inside(besideX, besideY)
                || (Level(besideX, besideY) - low is 0 or 1 && Level(besideX - x, besideY - y) - low is 0 or 1
                    && Level(besideX + x, besideY + y) - low <= 1);
        }

        // Whether the three corners beside the line are flagged too: a foot that is up again, in a trench one corner
        // wide, asks for it.
        bool Wide(int side) => Flagged(column + (side * y), row + (side * x))
            && Flagged(column + x + (side * y), row + y + (side * x)) && Flagged(column - x + (side * y), row - y + (side * x));
    }

    private bool OnlyClimbs(int column, int row, int x, int y) =>
        Climbs(column, row, x, y) && Ways.Count(way => Climbs(column, row, way.X, way.Y)) == 1;

    private bool Inside(int column, int row) => column >= 0 && row >= 0 && column < _columns && row < _rows;

    private bool Flagged(int column, int row) => Inside(column, row) && _corners[(row * _columns) + column].IsRamp;

    private int Level(int column, int row) => _corners[(row * _columns) + column].CliffLevel;
}
