using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules;

/// <summary>
/// What the ground brushes do, as World Editor's do (measured in 3.0.1, 2026-12-26). A round brush covers the corners at most
/// size − 1 from the one nearest the mouse, a square one those at most as many columns and rows from it. The cliff and water tools
/// set a cliff level, and the corners around follow so that no tile spans more than two levels, the most the cliff models cover
/// (their letters go to C).
/// </summary>
public static class GroundTools
{
    /// <summary>The largest brush's size.</summary>
    public const int LargestBrush = 8;

    /// <summary>The highest cliff level a corner can hold; the lowest is 0.</summary>
    public const int HighestLevel = 15;

    // The heights a corner can hold: War3Net's for the file's 0 to 16383.
    private const float Lowest = -16f;
    private const float Highest = (16383f / 512f) - 16f;

    // The most levels a tile's corners may differ.
    private const int Spread = 2;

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

    // How often a painted corner gets each variation, by its number: World Editor's, from its WorldEditData.txt's
    // [TerrainCellRarity]. 16 and 17 are a sheet's two plain pieces.
    private static readonly int[] Rarity = [85, 10, 4, 1, 85, 10, 4, 1, 85, 10, 4, 1, 85, 10, 4, 1, 85, 85];
    private static readonly int AllRarity = Rarity.Sum();

    /// <summary>Whether a tool changes cliff levels, ramps or water.</summary>
    public static bool ChangesCliffs(GroundTool tool) => tool switch
    {
        GroundTool.CliffUpTwo or GroundTool.CliffUp or GroundTool.CliffDown or GroundTool.CliffDownTwo
            or GroundTool.CliffLevel or GroundTool.Ramp or GroundTool.ShallowWater or GroundTool.DeepWater => true,
        _ => false,
    };

    /// <summary>A height as near as a corner can hold it.</summary>
    public static float Bounded(float height) => Math.Clamp(height, Lowest, Highest);

    /// <summary>A ground variation by chance, as often as World Editor gives each.</summary>
    public static int AnyVariation()
    {
        var left = Random.Shared.Next(AllRarity);
        var variation = 0;
        while (left >= Rarity[variation])
        {
            left -= Rarity[variation++];
        }

        return variation;
    }

    /// <summary>Gives a corner a ground variation, the low five bits of its variation byte; its cliff's stays.</summary>
    public static void Vary(TerrainTile corner, int variation)
    {
        var raw = (Cliffs.Raw(corner) & 0xE0) | (variation & 0x1F);
        corner.Variation = raw & 0x0F;
        corner.CliffVariation = raw >> 4;
    }

    /// <summary>A corner's ground variation.</summary>
    public static int VariationOf(TerrainTile corner) => Cliffs.Raw(corner) & 0x1F;

    /// <summary>The column and row of the corner a brush is around at a point of the map, which may be off it.</summary>
    public static (int Column, int Row) Middle(MapEnvironment terrain, float x, float y) => (
        (int)MathF.Round(Near((x - terrain.Left) / 128f, terrain.Width)),
        (int)MathF.Round(Near((y - terrain.Bottom) / 128f, terrain.Height)));

    /// <summary>
    /// The corners a brush covers at a point of the map, each with how much of a raise it gets: 1 in the middle, falling to 0 at
    /// size − 1 from it, so that a square brush raises no more than a round one.
    /// </summary>
    public static IEnumerable<(int Column, int Row, float Weight)> Covered(
        MapEnvironment terrain, float x, float y, Brush brush)
    {
        var reach = Math.Clamp(brush.Size, 1, LargestBrush) - 1;
        var (middleColumn, middleRow) = Middle(terrain, x, y);
        for (var row = middleRow - reach; row <= middleRow + reach; row++)
        {
            for (var column = middleColumn - reach; column <= middleColumn + reach; column++)
            {
                if (column < 0 || row < 0 || column > terrain.Width || row > terrain.Height)
                {
                    continue;
                }

                var distance = float.Hypot(column - middleColumn, row - middleRow);
                var weight = distance <= reach ? MathF.Cos(MathF.PI / 2f * distance / Math.Max(reach, 1)) : 0;
                if (brush.Shape == BrushShape.Square || distance <= reach)
                {
                    yield return (column, row, weight);
                }
            }
        }
    }

    /// <summary>Uses a tool once at a point of the map, with what the stroke began on.</summary>
    /// <param name="terrain">The terrain.</param>
    /// <param name="tool">The tool.</param>
    /// <param name="x">Where the mouse is.</param>
    /// <param name="y">Where the mouse is.</param>
    /// <param name="brush">The brush.</param>
    /// <param name="start">What the stroke began on.</param>
    /// <param name="change">
    /// Gives the corner to change by its number, which is the terrain's from then on: itself, or a copy that takes its place.
    /// </param>
    public static void Use(
        MapEnvironment terrain,
        GroundTool tool,
        float x,
        float y,
        Brush brush,
        StrokeStart start,
        Func<int, TerrainTile> change)
    {
        var columns = (int)terrain.Width + 1;
        var covered = Covered(terrain, x, y, brush).ToList();
        if (tool == GroundTool.Ramp)
        {
            var (across, up) = (Near((x - terrain.Left) / 128f, terrain.Width), Near((y - terrain.Bottom) / 128f, terrain.Height));
            foreach (var index in RampTool.At(terrain, across, up).Where(index => !terrain.TerrainTiles[index].IsRamp))
            {
                change(index).IsRamp = true;
            }
        }
        else if (ChangesCliffs(tool))
        {
            UseCliff(terrain, tool, covered.Select(c => (c.Row * columns) + c.Column), start, change);
        }
        else
        {
            var evens = tool is GroundTool.Smooth or GroundTool.Roughen;
            var sound = tool == GroundTool.Blight && start.BlightTile >= 0
                ? covered.Where(c => !terrain.TerrainTiles[(c.Row * columns) + c.Column].IsBlighted).ToList()
                : [];
            var around = evens ? covered.Select(c => Around(terrain, c.Column, c.Row)).ToList() : null;
            for (var i = 0; i < covered.Count; i++)
            {
                var (column, row, weight) = covered[i];
                UseOn(terrain, (row * columns) + column, tool, weight, brush, start, around?[i] ?? 0, change);
            }

            foreach (var (column, row, _) in sound)
            {
                RoughUp(terrain, column, row, start.BlightTile, change);
            }
        }

        if (start.Texture >= 0)
        {
            foreach (var (column, row, _) in covered)
            {
                GiveTile(terrain, (row * columns) + column, start.Texture, change);
            }
        }
    }

    /// <summary>
    /// Moves the corners around each one that got another cliff level toward it, so that no two corners of a tile are more
    /// than two levels apart; each corner moved in turn moves those around it.
    /// </summary>
    /// <param name="terrain">The terrain.</param>
    /// <param name="moved">The numbers of the corners that got another level.</param>
    /// <param name="change">Gives each corner to change, as in <see cref="Use"/>.</param>
    public static void Follow(MapEnvironment terrain, Queue<int> moved, Func<int, TerrainTile> change)
    {
        var columns = (int)terrain.Width + 1;
        var corners = terrain.TerrainTiles;
        while (moved.Count > 0)
        {
            var index = moved.Dequeue();
            var level = corners[index].CliffLevel;
            foreach (var (column, row, _) in Within(terrain, index % columns, index / columns, 1))
            {
                var around = (row * columns) + column;
                var bounded = Math.Clamp(corners[around].CliffLevel, level - Spread, level + Spread);
                if (bounded != corners[around].CliffLevel)
                {
                    change(around).CliffLevel = bounded;
                    moved.Enqueue(around);
                }
            }
        }
    }

    // A corner that got blight has another tile under it, and so have some of the corners around it.
    private static void RoughUp(MapEnvironment terrain, int column, int row, int tile, Func<int, TerrainTile> change)
    {
        var columns = (int)terrain.Width + 1;
        var index = (row * columns) + column;
        if (terrain.TerrainTiles[index].Texture != tile)
        {
            var corner = change(index);
            corner.Texture = tile;
            Vary(corner, AnyVariation());
        }

        foreach (var (right, up, _) in Within(terrain, column, row, BlightReach))
        {
            var around = (up * columns) + right;
            var far = Math.Max(Math.Abs(right - column), Math.Abs(up - row)) == BlightReach;
            if (far && !terrain.TerrainTiles[around].IsBlighted && Random.Shared.Next(BlightChance) == 0)
            {
                GiveTile(terrain, around, tile, change);
            }
        }
    }

    // A painted corner loses its blight, and gets a variation by chance when its tile is another one.
    private static void GiveTile(MapEnvironment terrain, int index, int texture, Func<int, TerrainTile> change)
    {
        var was = terrain.TerrainTiles[index];
        if (was.Texture == texture && !was.IsBlighted)
        {
            return;
        }

        var corner = change(index);
        if (corner.Texture != texture)
        {
            Vary(corner, AnyVariation());
        }

        corner.Texture = texture;
        corner.IsBlighted = false;
    }

    // A height, blight or boundary tool on one corner; a paint does nothing here (its tile comes after).
    private static void UseOn(
        MapEnvironment terrain,
        int index,
        GroundTool tool,
        float weight,
        Brush brush,
        StrokeStart start,
        float around,
        Func<int, TerrainTile> change)
    {
        var corner = terrain.TerrainTiles[index];
        var blight = tool switch
        {
            GroundTool.Blight => true,
            GroundTool.BlightRemove => false,
            _ => corner.IsBlighted,
        };
        var boundary = tool switch
        {
            GroundTool.Boundary => true,
            GroundTool.BoundaryRemove => false,
            _ => corner.IsBoundary,
        };
        var own = corner.Height * Steps;
        var lift = Lift * brush.Strength;
        var height = Bounded(tool switch
        {
            GroundTool.Raise => Whole(own + (lift * brush.Size * weight)),
            GroundTool.Lower => Whole(own - (lift * brush.Size * weight)),
            GroundTool.Noise => Whole(own + (lift * Random.Shared.Next(-NoiseLifts, NoiseLifts + 1))),
            GroundTool.Plateau => start.Plateau,
            GroundTool.Smooth => Whole((own * Smoothed.Own) + (around * Steps * Smoothed.Around)),
            GroundTool.Roughen => Whole((own * Roughened.Own) + (around * Steps * Roughened.Around)),
            _ => corner.Height,
        });
        if (corner.Height == height && corner.IsBlighted == blight && corner.IsBoundary == boundary)
        {
            return;
        }

        corner = change(index);
        corner.Height = height;
        corner.IsBlighted = blight;
        corner.IsBoundary = boundary;
    }

    // A height in steps, as World Editor rounds it: down. What is a hair under a whole step by a double's error is that step.
    private static float Whole(double steps) => (float)(Math.Floor(steps + 1e-4) / Steps);

    // A cliff or water tool on the corners at `indices`; then the corners around follow (see Follow).
    private static void UseCliff(
        MapEnvironment terrain,
        GroundTool tool,
        IEnumerable<int> indices,
        StrokeStart start,
        Func<int, TerrainTile> change)
    {
        var corners = terrain.TerrainTiles;
        var water = tool is GroundTool.ShallowWater or GroundTool.DeepWater;
        var level = Math.Clamp(start.Level + StepOf(tool), 0, HighestLevel);

        // The water's surface, in the corners' own height: the ground where the stroke began, so the tileset's water level
        // (−89.6) puts it below that ground as World Editor's is below level 2's.
        var surface = Bounded(start.Plateau + start.Level - 2f);
        var moved = new Queue<int>();
        var levelled = new HashSet<int>();
        foreach (var index in indices)
        {
            var corner = corners[index];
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

        Follow(terrain, moved, index =>
        {
            levelled.Add(index);
            return change(index);
        });
        if (!water)
        {
            GiveType(terrain, levelled, start.CliffType, change);
        }
    }

    private static int StepOf(GroundTool tool) => tool switch
    {
        GroundTool.CliffUpTwo => 2,
        GroundTool.CliffUp => 1,
        GroundTool.CliffDown or GroundTool.ShallowWater => -1,
        GroundTool.CliffDownTwo or GroundTool.DeepWater => -2,
        _ => 0,
    };

    // A cliff is of the type its tile's bottom left corner names (see Cliffs), so the cliffs around the corners moved,
    // left of them and below them too, get the type there.
    private static void GiveType(MapEnvironment terrain, IEnumerable<int> moved, int type, Func<int, TerrainTile> change)
    {
        var columns = (int)terrain.Width + 1;
        var corners = terrain.TerrainTiles;
        int[] around = [0, -1, -columns, -columns - 1];
        foreach (var tile in moved.SelectMany(_ => around, (index, by) => index + by).Distinct())
        {
            if (tile < 0 || tile % columns == columns - 1 || tile / columns >= terrain.Height)
            {
                continue;
            }

            var level = corners[tile].CliffLevel;
            var cliff = corners[tile + 1].CliffLevel != level || corners[tile + columns].CliffLevel != level
                || corners[tile + columns + 1].CliffLevel != level;
            if (cliff && corners[tile].CliffTexture != type)
            {
                change(tile).CliffTexture = type;
            }
        }
    }

    // A column or row under the mouse. Far off the map, one from where no brush reaches it: a larger number would not count up.
    private static float Near(float at, uint last) => Math.Clamp(at, -2f * LargestBrush, last + (2f * LargestBrush));

    // The average height of a corner and the up to eight around it.
    private static float Around(MapEnvironment terrain, int column, int row)
    {
        var columns = (int)terrain.Width + 1;
        return Within(terrain, column, row, 1).Average(at => terrain.TerrainTiles[(at.Row * columns) + at.Column].Height);
    }

    // The corners of the map at most `reach` columns and rows from one, with their distance from it, squared.
    private static IEnumerable<(int Column, int Row, int Distance)> Within(
        MapEnvironment terrain, int column, int row, int reach)
    {
        for (var j = Math.Max(row - reach, 0); j <= Math.Min(row + reach, (int)terrain.Height); j++)
        {
            for (var i = Math.Max(column - reach, 0); i <= Math.Min(column + reach, (int)terrain.Width); i++)
            {
                yield return (i, j, ((i - column) * (i - column)) + ((j - row) * (j - row)));
            }
        }
    }
}
