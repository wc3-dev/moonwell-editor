using MoonwellEditor.MapScript;
using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules;

/// <summary>
/// What the ground brushes do, as World Editor's do (measured in 3.0.1, 2026-12-26). Its round brush covers the corners at most
/// size − 1 from the one nearest the mouse, a square one those at most as many columns and rows from it. The editor's own round brush
/// is a circle out to the middle between two corners, size − 0.5 (mdlsvensson, 2026-12-27). The cliff and water tools set a cliff
/// level, and the corners around follow so that no tile spans more than two levels, the most the cliff models cover (their letters go
/// to C).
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

    // Level 2 is at height 0.
    private const int GroundLevel = 2;

    // How far off the water's height the land can lie that the water was made in, in levels.
    private const float LandReach = 0.5f;

    // How often a painted corner gets each variation, by its number: World Editor's, from its WorldEditData.txt's
    // [TerrainCellRarity]. 16 and 17 are a sheet's two plain pieces.
    private static readonly int[] Rarity = [85, 10, 4, 1, 85, 10, 4, 1, 85, 10, 4, 1, 85, 10, 4, 1, 85, 85];
    private static readonly int AllRarity = Rarity.Sum();

    /// <summary>
    /// Whether a stroke begins on land too low for the water that its tool makes. That lies a level or two below the land, and there is
    /// none below 0: the water would be another one than asked for, or lie under the ground and not show.
    /// </summary>
    public static bool IsTooLow(GroundTool tool, StrokeStart start) =>
        tool is GroundTool.ShallowWater or GroundTool.DeepWater && start.Water == null && start.Level + LevelsOf(tool) < 0;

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
    public static (int Column, int Row) Middle(MapEnvironment terrain, float x, float y)
    {
        var (across, up) = Under(terrain, x, y);
        return ((int)MathF.Round(across), (int)MathF.Round(up));
    }

    /// <summary>
    /// The corners a brush covers at a point of the map, each with how much of a raise it gets: 1 in the middle, falling to 0 at
    /// size − 1 from it, so that World Editor's square brush raises no more than its round one. In a true circle it falls to 0 one
    /// corner further out, as every corner in it is to be raised.
    /// </summary>
    public static IEnumerable<(int Column, int Row, float Weight)> Covered(
        MapEnvironment terrain, float x, float y, Brush brush)
    {
        var size = Math.Clamp(brush.Size, 1, LargestBrush);
        var reach = size - 1;
        var (farthest, none) = brush.Shape == BrushShape.Circle ? (size - 0.5f, size) : (reach, Math.Max(reach, 1));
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
                var weight = distance <= farthest ? MathF.Cos(MathF.PI / 2f * distance / none) : 0;
                if (brush.Shape == BrushShape.Square || distance <= farthest)
                {
                    yield return (column, row, weight);
                }
            }
        }
    }

    /// <summary>
    /// What a stroke that begins at a corner goes by, but for what the user chose. In water the tools go by the land around it, whatever
    /// was made of the floor since. Where the ground was raised out of the water, or lifted by a cliff tool that left it, there is none.
    /// </summary>
    /// <param name="terrain">The terrain.</param>
    /// <param name="grid">Its heights.</param>
    /// <param name="index">The corner's number.</param>
    public static StrokeStart StartAt(MapEnvironment terrain, TerrainGrid grid, int index)
    {
        var corner = terrain.TerrainTiles[index];
        return grid.Water(index % grid.Columns, index / grid.Columns) == null
            ? new StrokeStart(-1, corner.Height, corner.CliffLevel, 0)
            : new StrokeStart(-1, corner.Height, LandAround(terrain, index), 0, Water: corner.WaterHeight);
    }

    // The cliff level of the land that the water at a corner was made in: that of the nearest corner on its shore as high as the tools
    // take the land to be by the water, else of the one that comes closest to it, and by the water alone where there is no shore.
    private static int LandAround(MapEnvironment terrain, int index)
    {
        var (columns, corners) = ((int)terrain.Width + 1, terrain.TerrainTiles);
        var surface = corners[index].WaterHeight;
        var (level, off) = (Math.Clamp((int)MathF.Round(surface) + GroundLevel, 0, HighestLevel), float.MaxValue);
        var seen = new HashSet<int> { index };
        var water = new Queue<int>(seen);
        while (water.TryDequeue(out var wet))
        {
            foreach (var (column, row) in Within(terrain, wet % columns, wet / columns, 1))
            {
                var next = (row * columns) + column;
                if (!seen.Add(next))
                {
                    continue;
                }

                var corner = corners[next];
                if (corner.IsWater)
                {
                    water.Enqueue(next);
                    continue;
                }

                var away = MathF.Abs(corner.Height + corner.CliffLevel - GroundLevel - surface);
                if (away <= LandReach)
                {
                    return corner.CliffLevel;
                }

                (level, off) = away < off ? (corner.CliffLevel, away) : (level, off);
            }
        }

        return level;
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
        Func<int, TerrainTile> change) => new GroundUse(terrain, tool, brush, start, change).At(x, y);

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
            foreach (var (column, row) in Within(terrain, index % columns, index / columns, 1))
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

    /// <summary>
    /// Gives the dry corners around some that have water now the height of that. Water is drawn as far as the first dry corners, at the
    /// height each of them has for it, and World Editor's maps have the water's there (93 of 100 such corners round water that is not
    /// level 2's, in the install's 466).
    /// </summary>
    /// <param name="terrain">The terrain.</param>
    /// <param name="wet">The numbers of the corners with water; dry ones among them count for nothing.</param>
    /// <param name="stays">Whether a corner keeps the height that it has.</param>
    /// <param name="change">Gives each corner to change, as in <see cref="Use"/>.</param>
    public static void LevelShore(MapEnvironment terrain, IEnumerable<int> wet, Func<int, bool> stays, Func<int, TerrainTile> change)
    {
        var (columns, corners) = ((int)terrain.Width + 1, terrain.TerrainTiles);
        foreach (var index in wet.Where(index => corners[index].IsWater).ToList())
        {
            var surface = corners[index].WaterHeight;
            foreach (var (column, row) in Within(terrain, index % columns, index / columns, 1))
            {
                var around = (row * columns) + column;
                if (!corners[around].IsWater && corners[around].WaterHeight != surface && !stays(around))
                {
                    change(around).WaterHeight = surface;
                }
            }
        }
    }

    /// <summary>How many levels up a tool goes from where the stroke began.</summary>
    internal static int LevelsOf(GroundTool tool) => tool switch
    {
        GroundTool.CliffUpTwo => 2,
        GroundTool.CliffUp => 1,
        GroundTool.CliffDown or GroundTool.ShallowWater => -1,
        GroundTool.CliffDownTwo or GroundTool.DeepWater => -2,
        _ => 0,
    };

    /// <summary>
    /// How many columns and rows a point of the map is from its bottom left corner. Far off the map it is as far as no brush reaches it
    /// from: a larger number would not count up.
    /// </summary>
    internal static (float Across, float Up) Under(MapEnvironment terrain, float x, float y)
    {
        return (Near((x - terrain.Left) / 128f, terrain.Width), Near((y - terrain.Bottom) / 128f, terrain.Height));

        static float Near(float at, uint last) => Math.Clamp(at, -2f * LargestBrush, last + (2f * LargestBrush));
    }

    /// <summary>The corners of the map at most <paramref name="reach"/> columns and rows from one.</summary>
    internal static IEnumerable<(int Column, int Row)> Within(MapEnvironment terrain, int column, int row, int reach)
    {
        for (var j = Math.Max(row - reach, 0); j <= Math.Min(row + reach, (int)terrain.Height); j++)
        {
            for (var i = Math.Max(column - reach, 0); i <= Math.Min(column + reach, (int)terrain.Width); i++)
            {
                yield return (i, j);
            }
        }
    }
}
