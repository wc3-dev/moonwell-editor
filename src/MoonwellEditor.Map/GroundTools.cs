using System.Text.Json.Serialization;
using War3Net.Build.Environment;

namespace MoonwellEditor.Map;

/// <summary>What a ground brush does to the corners under it; it goes to and from the page by its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GroundTool>))]
public enum GroundTool
{
    /// <summary>Gives the corners a tile.</summary>
    Paint,

    /// <summary>Raises the ground, most in the brush's middle.</summary>
    Raise,

    /// <summary>Lowers the ground, most in the brush's middle.</summary>
    Lower,

    /// <summary>Brings the ground to the height where the stroke began.</summary>
    Plateau,

    /// <summary>Evens the ground out toward its neighbours' height.</summary>
    Smooth,

    /// <summary>Moves the ground away from its neighbours' height: a smooth turned round.</summary>
    Roughen,

    /// <summary>Raises or lowers each corner by chance, up to the brush's strength in its middle.</summary>
    Noise,

    /// <summary>Lays the tileset's blight on the corners.</summary>
    Blight,

    /// <summary>Takes the blight off the corners.</summary>
    BlightRemove,

    /// <summary>Marks the corners as boundary: nothing walks, flies or builds there.</summary>
    Boundary,

    /// <summary>Takes the boundary mark off the corners.</summary>
    BoundaryRemove,

    /// <summary>Makes the corners two cliff levels higher than where the stroke began, in the cliff type chosen.</summary>
    CliffUpTwo,

    /// <summary>Makes the corners a cliff level higher than where the stroke began, in the cliff type chosen.</summary>
    CliffUp,

    /// <summary>Makes the corners a cliff level lower than where the stroke began, in the cliff type chosen.</summary>
    CliffDown,

    /// <summary>Makes the corners two cliff levels lower than where the stroke began, in the cliff type chosen.</summary>
    CliffDownTwo,

    /// <summary>Brings the corners to the cliff level where the stroke began, in the cliff type chosen.</summary>
    CliffLevel,

    /// <summary>Flags the corners as a ramp's: three rows across a cliff of one level make a ramp up it.</summary>
    Ramp,

    /// <summary>
    /// Makes the corners shallow water: a cliff level down, under water standing as World Editor's does below the
    /// ground where the stroke began (38.4 deep there).
    /// </summary>
    ShallowWater,

    /// <summary>Makes the corners deep water: two cliff levels down, under the same water (166.4 deep there).</summary>
    DeepWater,
}

/// <summary>A brush's outline; it goes to and from the page by its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BrushShape>))]
public enum BrushShape
{
    /// <summary>A round brush.</summary>
    Circle,

    /// <summary>A square brush.</summary>
    Square,
}

/// <summary>A ground brush.</summary>
/// <param name="Shape">Its outline.</param>
/// <param name="Size">1 to 8, as World Editor's: 2 × Size − 1 corners across.</param>
/// <param name="Strength">
/// How far a raise, a lower or noise moves the ground in the brush's middle at each step, in game units.
/// </param>
public sealed record Brush(BrushShape Shape, int Size, float Strength);

/// <summary>What the steps of one stroke share, worked out where it began.</summary>
/// <param name="Texture">The tile the corners get: its number in the map's list; -1 to leave their tiles.</param>
/// <param name="Plateau">The Height where the stroke began: what a plateau brings the corners to.</param>
/// <param name="Level">
/// The cliff level the stroke began on; in water, the land's: the water's height above the corner's Height, + 2.
/// </param>
/// <param name="CliffType">The cliff type a cliff tool gives the corners: its number in the map's list.</param>
/// <param name="KeepWater">Whether a cliff tool leaves the corners' water as it is; else it takes the water away.</param>
public sealed record StrokeStart(int Texture, float Plateau, int Level, int CliffType, bool KeepWater = false);

/// <summary>
/// The ground brushes' rules (the editor's own, after World Editor's palette): a brush covers the corners within its
/// outline around the corner nearest the mouse, 2 × size − 1 corners across as World Editor's. The
/// cliff and water tools set a cliff level, and the corners around follow so that no tile spans more than two levels,
/// the most the cliff models cover (their letters go to C).
/// </summary>
public static class GroundTools
{
    /// <summary>The largest brush.</summary>
    public const int Largest = 8;

    // The heights a corner can hold: War3Net's Height for the file's 0 to 16383.
    internal const float Lowest = -16f;
    internal const float Highest = 16383f / 512f - 16f;

    // The cliff levels a corner can hold, and the most a tile's corners may differ.
    internal const int HighestLevel = 15;
    private const int Spread = 2;

    // How far a smooth brings a corner toward its neighbours' height each time, and a roughen away from it, in the
    // brush's middle: World Editor's weights (0.80 and 0.20, 1.00 and 0.05 in its WorldEditData.txt).
    private const float SmoothPart = 0.2f;
    private const float RoughenPart = 0.05f;

    // How often a painted corner gets each variation, by its number: World Editor's, from its WorldEditData.txt's
    // [TerrainCellRarity]. 16 and 17 are a sheet's two plain pieces.
    private static readonly int[] Rarity = [85, 10, 4, 1, 85, 10, 4, 1, 85, 10, 4, 1, 85, 10, 4, 1, 85, 85];
    private static readonly int AllRarity = Rarity.Sum();

    /// <summary>Whether <paramref name="tool"/> changes cliff levels, ramps or water, so the cliff models change.</summary>
    public static bool ChangesCliffs(GroundTool tool) => tool switch
    {
        GroundTool.CliffUpTwo or GroundTool.CliffUp or GroundTool.CliffDown or GroundTool.CliffDownTwo
            or GroundTool.CliffLevel or GroundTool.Ramp or GroundTool.ShallowWater or GroundTool.DeepWater => true,
        _ => false,
    };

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

    /// <summary>
    /// The corners <paramref name="brush"/> covers at <paramref name="x"/>, <paramref name="y"/>, each with its weight:
    /// 1 in the middle, falling toward 0 at the outline.
    /// </summary>
    public static IEnumerable<(int Column, int Row, float Weight)> Covered(MapEnvironment terrain, float x, float y, Brush brush)
    {
        var across = (2 * Math.Clamp(brush.Size, 1, Largest)) - 1;
        var cu = MathF.Round((x - terrain.Left) / 128f);
        var cv = MathF.Round((y - terrain.Bottom) / 128f);
        var reach = (across - 1) / 2f;
        var radius = across / 2f;
        for (var row = (int)MathF.Ceiling(cv - reach); row <= (int)MathF.Floor(cv + reach); row++)
        {
            for (var column = (int)MathF.Ceiling(cu - reach); column <= (int)MathF.Floor(cu + reach); column++)
            {
                if (column < 0 || row < 0 || column > terrain.Width || row > terrain.Height)
                {
                    continue;
                }

                var distance = MathF.Sqrt(((column - cu) * (column - cu)) + ((row - cv) * (row - cv)));
                if (brush.Shape == BrushShape.Circle && distance > radius)
                {
                    continue;
                }

                var cosine = MathF.Cos(MathF.PI / 2f * distance / (radius + 0.5f));
                yield return (column, row, cosine * cosine);
            }
        }
    }

    /// <summary>
    /// Uses <paramref name="tool"/> once at <paramref name="x"/>, <paramref name="y"/>, with what the stroke began on.
    /// Each corner is passed to <paramref name="changing"/> before it changes.
    /// </summary>
    public static void Use(
        MapEnvironment terrain, GroundTool tool, float x, float y, Brush brush, StrokeStart start, Action<int> changing)
    {
        var columns = (int)terrain.Width + 1;
        var corners = terrain.TerrainTiles;
        var covered = tool == GroundTool.Ramp
            ? RampCovered(terrain, x, y, brush).Select(c => (c.Column, c.Row, Weight: 1f)).ToList()
            : Covered(terrain, x, y, brush).ToList();
        if (ChangesCliffs(tool))
        {
            UseCliff(terrain, tool, covered.Select(c => (c.Row * columns) + c.Column), start, changing);
        }
        else
        {
            var evens = tool is GroundTool.Smooth or GroundTool.Roughen;
            var around = evens ? covered.Select(c => Around(terrain, c.Column, c.Row)).ToList() : null;
            for (var i = 0; i < covered.Count; i++)
            {
                var (column, row, weight) = covered[i];
                var index = (row * columns) + column;
                UseOn(corners[index], tool, weight, brush, start, around?[i] ?? 0, () => changing(index));
            }
        }

        if (start.Texture >= 0)
        {
            foreach (var (column, row, _) in covered)
            {
                var index = (row * columns) + column;
                var corner = corners[index];
                if (corner.Texture != start.Texture || corner.IsBlighted)
                {
                    changing(index);
                    if (corner.Texture != start.Texture)
                    {
                        Vary(corner, AnyVariation());
                    }

                    corner.Texture = start.Texture;
                    corner.IsBlighted = false;
                }
            }
        }
    }

    // A height, blight or boundary tool on one corner; a paint does nothing here (its tile comes after).
    private static void UseOn(
        TerrainTile corner, GroundTool tool, float weight, Brush brush, StrokeStart start, float around, Action changing)
    {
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
        var height = tool switch
        {
            GroundTool.Raise => corner.Height + (brush.Strength / 128f * weight),
            GroundTool.Lower => corner.Height - (brush.Strength / 128f * weight),
            GroundTool.Noise => corner.Height + (((Random.Shared.NextSingle() * 2f) - 1f) * brush.Strength / 128f * weight),
            GroundTool.Plateau => start.Plateau,
            GroundTool.Smooth => corner.Height + ((around - corner.Height) * SmoothPart * weight),
            GroundTool.Roughen => corner.Height - ((around - corner.Height) * RoughenPart * weight),
            _ => corner.Height,
        };
        height = Math.Clamp(height, Lowest, Highest);
        if (corner.Height == height && corner.IsBlighted == blight && corner.IsBoundary == boundary)
        {
            return;
        }

        changing();
        corner.Height = height;
        corner.IsBlighted = blight;
        corner.IsBoundary = boundary;
    }

    // A cliff or water tool on the corners at `indices`; then the corners around follow (see Follow).
    private static void UseCliff(
        MapEnvironment terrain, GroundTool tool, IEnumerable<int> indices, StrokeStart start, Action<int> changing)
    {
        var corners = terrain.TerrainTiles;
        var moved = new Queue<int>();
        var levelled = new HashSet<int>();
        foreach (var index in indices)
        {
            var corner = corners[index];
            if (tool == GroundTool.Ramp)
            {
                if (!corner.IsRamp && RampFits(terrain, index))
                {
                    changing(index);
                    corner.IsRamp = true;
                }

                continue;
            }

            var water = tool is GroundTool.ShallowWater or GroundTool.DeepWater;
            var step = tool switch
            {
                GroundTool.CliffUpTwo => 2,
                GroundTool.CliffUp => 1,
                GroundTool.CliffDown or GroundTool.ShallowWater => -1,
                GroundTool.CliffDownTwo or GroundTool.DeepWater => -2,
                _ => 0,
            };
            var level = Math.Clamp(start.Level + step, 0, HighestLevel);

            // The water's surface, in Height's units: the ground where the stroke began, so the tileset's water level
            // (−89.6) puts it below that ground as World Editor's is below level 2's.
            var surface = start.Plateau + start.Level - 2f;
            var wet = water || (start.KeepWater && corner.IsWater);
            var same = corner.CliffLevel == level && !corner.IsRamp && corner.IsWater == wet
                && (water ? corner.WaterHeight == surface : corner.CliffTexture == start.CliffType);
            if (same)
            {
                continue;
            }

            changing(index);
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
            changing(index);
            levelled.Add(index);
        });
        if (tool is not (GroundTool.Ramp or GroundTool.ShallowWater or GroundTool.DeepWater))
        {
            GiveType(terrain, levelled, start.CliffType, changing);
        }
    }

    // A cliff is of the type its tile's bottom left corner names (see Cliffs), so the cliffs around the corners moved,
    // left of them and below them too, get the type there.
    private static void GiveType(MapEnvironment terrain, IEnumerable<int> moved, int type, Action<int> changing)
    {
        var columns = (int)terrain.Width + 1;
        var corners = terrain.TerrainTiles;
        foreach (var tile in moved.SelectMany(index => new[] { index, index - 1, index - columns, index - columns - 1 }).Distinct())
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
                changing(tile);
                corners[tile].CliffTexture = type;
            }
        }
    }

    // Moves the corners around each moved one toward its level, so that no two corners of a tile are more than Spread
    // levels apart; each corner moved in turn moves those around it.
    internal static void Follow(MapEnvironment terrain, Queue<int> moved, Action<int> changing)
    {
        var columns = (int)terrain.Width + 1;
        var corners = terrain.TerrainTiles;
        while (moved.Count > 0)
        {
            var index = moved.Dequeue();
            var level = corners[index].CliffLevel;
            var (column, row) = (index % columns, index / columns);
            for (var j = Math.Max(row - 1, 0); j <= Math.Min(row + 1, (int)terrain.Height); j++)
            {
                for (var i = Math.Max(column - 1, 0); i <= Math.Min(column + 1, (int)terrain.Width); i++)
                {
                    var around = (j * columns) + i;
                    var corner = corners[around];
                    var bounded = Math.Clamp(corner.CliffLevel, level - Spread, level + Spread);
                    if (bounded != corner.CliffLevel)
                    {
                        changing(around);
                        corner.CliffLevel = bounded;
                        moved.Enqueue(around);
                    }
                }
            }
        }
    }

    // The corners a ramp covers, as World Editor's: those of the 2 × size − 1 tiles across around the tile under the
    // mouse (its sample, 11-07: a size 3 ramp flagged within 6 by 6 corners).
    private static IEnumerable<(int Column, int Row)> RampCovered(MapEnvironment terrain, float x, float y, Brush brush)
    {
        var reach = Math.Clamp(brush.Size, 1, Largest) - 1;
        var (tu, tv) = ((int)MathF.Floor((x - terrain.Left) / 128f), (int)MathF.Floor((y - terrain.Bottom) / 128f));
        var seen = new HashSet<(int, int)>();
        for (var row = tv - reach; row <= tv + reach; row++)
        {
            for (var column = tu - reach; column <= tu + reach; column++)
            {
                if (brush.Shape == BrushShape.Circle && Math.Pow(column - tu, 2) + Math.Pow(row - tv, 2) > (reach + 0.5) * (reach + 0.5))
                {
                    continue;
                }

                for (var j = row; j <= row + 1; j++)
                {
                    for (var i = column; i <= column + 1; i++)
                    {
                        if (i >= 0 && j >= 0 && i <= terrain.Width && j <= terrain.Height && seen.Add((i, j)))
                        {
                            yield return (i, j);
                        }
                    }
                }
            }
        }
    }

    // Whether a ramp may flag the corner at `index`, as World Editor's does (its samples, 11-07): a corner on a cliff's
    // top edge (a corner around it a level lower), or a corner below one, within √5 of a corner a level higher (two
    // corners out from a straight edge, three across from a slanted one).
    private static bool RampFits(MapEnvironment terrain, int index)
    {
        var columns = (int)terrain.Width + 1;
        var level = terrain.TerrainTiles[index].CliffLevel;
        var (column, row) = (index % columns, index / columns);
        for (var j = Math.Max(row - 2, 0); j <= Math.Min(row + 2, (int)terrain.Height); j++)
        {
            for (var i = Math.Max(column - 2, 0); i <= Math.Min(column + 2, (int)terrain.Width); i++)
            {
                var other = terrain.TerrainTiles[(j * columns) + i].CliffLevel;
                var distance = ((i - column) * (i - column)) + ((j - row) * (j - row));
                if ((other == level + 1 && distance <= 5) || (other == level - 1 && distance <= 2))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // The average Height of a corner and the up to eight around it.
    private static float Around(MapEnvironment terrain, int column, int row)
    {
        var columns = (int)terrain.Width + 1;
        var (sum, count) = (0f, 0);
        for (var j = Math.Max(row - 1, 0); j <= Math.Min(row + 1, (int)terrain.Height); j++)
        {
            for (var i = Math.Max(column - 1, 0); i <= Math.Min(column + 1, (int)terrain.Width); i++)
            {
                sum += terrain.TerrainTiles[(j * columns) + i].Height;
                count++;
            }
        }

        return sum / count;
    }
}
