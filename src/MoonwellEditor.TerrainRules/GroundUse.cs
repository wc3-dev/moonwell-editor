using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules;

/// <summary>What a ground tool changes when it is used once (<see cref="GroundTools.Use"/>).</summary>
internal sealed class GroundUse(
    MapEnvironment terrain, GroundTool tool, Brush brush, StrokeStart start, Func<int, TerrainTile> change)
{
    // A corner's height is a whole number of these to a level in the terrain file, and World Editor rounds each time it changes one.
    private const double Steps = 512;

    // How far a raise lifts the middle of a brush of size 1, in the steps above; one of size n lifts it n times as far. Noise goes
    // up to ten times this either way, by whole times, with any size.
    private const double Lift = 25.6;
    private const int NoiseLifts = 10;

    // What a smooth and a roughen make of a corner's own height and of the average of the three by three corners around it: World
    // Editor's weights, from its WorldEditData.txt.
    private static readonly (double Own, double Around) Smoothed = (0.80, 0.20);
    private static readonly (double Own, double Around) Roughened = (1.00, 0.05);

    // Blight lays rough dirt by chance on one in so many of the corners two columns or rows from each corner it covers.
    private const int BlightChance = 5;
    private const int BlightReach = 2;

    private readonly int _columns = (int)terrain.Width + 1;
    private readonly List<TerrainTile> _corners = terrain.TerrainTiles;

    /// <summary>Uses it at a point of the map.</summary>
    public void At(float x, float y)
    {
        if (tool == GroundTool.Ramp)
        {
            // The page shows where that is, whatever the brush: only there the ground gets the tile too.
            MakeRamp(x, y);
            return;
        }

        var covered = GroundTools.Covered(terrain, x, y, brush).ToList();
        if (GroundTools.ChangesCliffs(tool))
        {
            MakeCliffs(covered.Select(corner => Number(corner.Column, corner.Row)));
        }
        else
        {
            Shape(covered);
        }

        if (start.Texture >= 0)
        {
            foreach (var (column, row, _) in covered)
            {
                GiveTile(Number(column, row), start.Texture);
            }
        }
    }

    private int Number(int column, int row) => (row * _columns) + column;

    private void MakeRamp(float x, float y)
    {
        var (across, up) = GroundTools.Under(terrain, x, y);
        foreach (var index in RampTool.At(terrain, across, up))
        {
            if (!_corners[index].IsRamp)
            {
                change(index).IsRamp = true;
            }

            if (start.Texture >= 0)
            {
                GiveTile(index, start.Texture);
            }
        }
    }

    // The tools for heights, blight and the boundary. A paint does nothing here: its tile comes after.
    private void Shape(List<(int Column, int Row, float Weight)> covered)
    {
        // Both go by the ground as it was before the brush changed any of it.
        var averages = tool is GroundTool.Smooth or GroundTool.Roughen
            ? covered.ConvertAll(corner => Average(corner.Column, corner.Row))
            : null;
        var sound = tool == GroundTool.Blight && start.BlightTile >= 0
            ? covered.FindAll(corner => !_corners[Number(corner.Column, corner.Row)].IsBlighted)
            : [];
        foreach (var (at, (column, row, weight)) in covered.Index())
        {
            Shape(Number(column, row), weight, averages?[at] ?? 0);
        }

        foreach (var (column, row, _) in sound)
        {
            RoughUp(column, row);
        }
    }

    private void Shape(int index, float weight, float average)
    {
        var corner = _corners[index];
        var height = GroundTools.Bounded(HeightOf(corner, weight, average));
        var blighted = tool == GroundTool.Blight || (tool != GroundTool.BlightRemove && corner.IsBlighted);
        var boundary = tool == GroundTool.Boundary || (tool != GroundTool.BoundaryRemove && corner.IsBoundary);
        if (corner.Height == height && corner.IsBlighted == blighted && corner.IsBoundary == boundary)
        {
            return;
        }

        corner = change(index);
        corner.Height = height;
        corner.IsBlighted = blighted;
        corner.IsBoundary = boundary;
    }

    private float HeightOf(TerrainTile corner, float weight, float average)
    {
        var own = corner.Height * Steps;
        var lift = Lift * brush.Strength;
        return tool switch
        {
            GroundTool.Raise => Whole(own + (lift * brush.Size * weight)),
            GroundTool.Lower => Whole(own - (lift * brush.Size * weight)),
            GroundTool.Noise => Whole(own + (lift * Random.Shared.Next(-NoiseLifts, NoiseLifts + 1))),
            GroundTool.Plateau => start.Plateau,
            GroundTool.Smooth => Whole((own * Smoothed.Own) + (average * Steps * Smoothed.Around)),
            GroundTool.Roughen => Whole((own * Roughened.Own) + (average * Steps * Roughened.Around)),
            _ => corner.Height,
        };
    }

    // A height in steps, as World Editor rounds it: down. What is a hair under a whole step by a double's error is that step.
    private static float Whole(double steps) => (float)(Math.Floor(steps + 1e-4) / Steps);

    // The average height of a corner and the up to eight around it.
    private float Average(int column, int row) =>
        GroundTools.Within(terrain, column, row, 1).Average(corner => _corners[Number(corner.Column, corner.Row)].Height);

    // A corner that got blight has another tile under it, and so have some of the corners around it.
    private void RoughUp(int column, int row)
    {
        var tile = start.BlightTile;
        var index = Number(column, row);
        if (_corners[index].Texture != tile)
        {
            var corner = change(index);
            corner.Texture = tile;
            GroundTools.Vary(corner, GroundTools.AnyVariation());
        }

        foreach (var (right, up) in GroundTools.Within(terrain, column, row, BlightReach))
        {
            var around = Number(right, up);
            var far = Math.Max(Math.Abs(right - column), Math.Abs(up - row)) == BlightReach;
            if (far && !_corners[around].IsBlighted && Random.Shared.Next(BlightChance) == 0)
            {
                GiveTile(around, tile);
            }
        }
    }

    // A painted corner loses its blight, and gets a variation by chance when its tile is another one.
    private void GiveTile(int index, int texture)
    {
        var was = _corners[index];
        if (was.Texture == texture && !was.IsBlighted)
        {
            return;
        }

        var corner = change(index);
        if (corner.Texture != texture)
        {
            GroundTools.Vary(corner, GroundTools.AnyVariation());
        }

        corner.Texture = texture;
        corner.IsBlighted = false;
    }

    // A cliff or water tool on some corners; then the corners around follow (see GroundTools.Follow).
    private void MakeCliffs(IEnumerable<int> indices)
    {
        var water = tool is GroundTool.ShallowWater or GroundTool.DeepWater;
        var level = Math.Clamp(start.Level + LevelsOf(tool), 0, GroundTools.HighestLevel);

        // The water's surface, in the corners' own height: that of the water where the stroke began, or on land the ground there, so
        // the tileset's water level (−89.6) puts it below that ground as World Editor's is below level 2's.
        var surface = start.Water ?? GroundTools.Bounded(start.Plateau + start.Level - 2f);
        var moved = new Queue<int>();
        var levelled = new HashSet<int>();
        var covered = indices.ToList();
        foreach (var index in covered)
        {
            var corner = _corners[index];
            var wet = water || (start.KeepWater && corner.IsWater);
            if (corner.CliffLevel == level && !corner.IsRamp && corner.IsWater == wet
                && (water ? corner.WaterHeight == surface : corner.CliffTexture == start.CliffType))
            {
                continue;
            }

            corner = change(index);
            corner.CliffLevel = level;
            corner.IsRamp = false;
            corner.IsBlighted = false;
            corner.IsWater = wet;
            if (water)
            {
                corner.WaterHeight = surface;
            }
            else
            {
                corner.CliffTexture = start.CliffType;
            }

            moved.Enqueue(index);
            levelled.Add(index);
        }

        GroundTools.Follow(terrain, moved, index =>
        {
            levelled.Add(index);
            return change(index);
        });
        if (water)
        {
            LevelShore(covered, surface);
        }
        else
        {
            GiveType(levelled);
        }
    }

    // Water is drawn as far as the first dry corners, at the height each of them has for it. So those get the water's too, as in
    // World Editor's maps (93 of 100 such corners round water that is not level 2's, in the install's 466).
    private void LevelShore(IEnumerable<int> wet, float surface)
    {
        var around = wet.SelectMany(index => GroundTools.Within(terrain, index % _columns, index / _columns, 1))
            .Select(corner => Number(corner.Column, corner.Row)).Distinct();
        foreach (var index in around.Where(index => !_corners[index].IsWater && _corners[index].WaterHeight != surface).ToList())
        {
            change(index).WaterHeight = surface;
        }
    }

    // How many levels up a tool goes from where the stroke began.
    private static int LevelsOf(GroundTool tool) => tool switch
    {
        GroundTool.CliffUpTwo => 2,
        GroundTool.CliffUp => 1,
        GroundTool.CliffDown or GroundTool.ShallowWater => -1,
        GroundTool.CliffDownTwo or GroundTool.DeepWater => -2,
        _ => 0,
    };

    // A cliff is of the type its tile's bottom left corner names (see Cliffs), so the cliffs around the corners moved,
    // left of them and below them too, get the type there.
    private void GiveType(IEnumerable<int> moved)
    {
        int[] around = [0, -1, -_columns, -_columns - 1];
        foreach (var tile in moved.SelectMany(_ => around, (index, by) => index + by).Distinct())
        {
            if (tile < 0 || tile % _columns == _columns - 1 || tile / _columns >= terrain.Height)
            {
                continue;
            }

            var level = _corners[tile].CliffLevel;
            var cliff = _corners[tile + 1].CliffLevel != level || _corners[tile + _columns].CliffLevel != level
                || _corners[tile + _columns + 1].CliffLevel != level;
            if (cliff && _corners[tile].CliffTexture != start.CliffType)
            {
                change(tile).CliffTexture = start.CliffType;
            }
        }
    }
}
