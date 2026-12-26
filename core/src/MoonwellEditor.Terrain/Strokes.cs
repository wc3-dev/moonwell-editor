using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;

namespace MoonwellEditor.Terrain;

/// <summary>What a tool for the ground does at some points, as a part of a stroke: from the mouse button's press to its release.</summary>
/// <param name="Stroke">The stroke's number, another one for each: its parts are one edit.</param>
/// <param name="Tool">The tool.</param>
/// <param name="Points">Where the mouse has been since the part before.</param>
/// <param name="Brush">The brush.</param>
/// <param name="Tile">The tile it gives the ground, by its id, whatever else it does; null for none, but a paint needs one.</param>
/// <param name="CliffType">The type of the cliffs it makes, by its place in the map's list.</param>
/// <param name="KeepWater">Whether a tool for cliffs leaves the water.</param>
public sealed record StrokeArgs(
    long Stroke,
    GroundTool Tool,
    IReadOnlyList<MapPoint> Points,
    Brush Brush,
    string? Tile = null,
    int CliffType = 0,
    bool KeepWater = false);

/// <summary>A point of the map, in the game's coordinates.</summary>
/// <param name="X">How far east.</param>
/// <param name="Y">How far north.</param>
public sealed record MapPoint(float X, float Y);

/// <summary>The strokes of the tools for the ground on a map.</summary>
internal sealed class Strokes(TerrainPart terrain)
{
    // The levels of World Editor's shallow water below the ground around it.
    private const int WaterLevels = 2;

    private long? _stroke;
    private StrokeStart _start = new(-1, 0, 0, 0);

    // The corner the brush was around last.
    private (int Column, int Row)? _last;

    /// <summary>
    /// Does a part of a stroke. What the first part begins on counts for all of it, and the brush is used once at each corner the
    /// mouse comes to, however long it stays: as World Editor's.
    /// </summary>
    public void Go(StrokeArgs args)
    {
        var ground = terrain.State.NeedGround();
        if (args.Points.Count == 0)
        {
            return;
        }

        if (_stroke != args.Stroke)
        {
            var begun = ground.Terrain.TerrainTiles[ground.Nearest(args.Points[0].X, args.Points[0].Y)];
            var level = begun.IsWater ? (int)MathF.Round(begun.WaterHeight - begun.Height) + WaterLevels : begun.CliffLevel;
            (_stroke, _start, _last) = (args.Stroke, new StrokeStart(-1, begun.Height, level, 0), null);
        }

        terrain.Do(
            edit =>
            {
                var texture = args.Tile != null || args.Tool == GroundTool.Paint ? edit.TileOf(args.Tile ?? "") : -1;
                var changed = edit.State.NeedGround().Terrain;
                var start = _start with
                {
                    Texture = texture,
                    CliffType = Math.Clamp(args.CliffType, 0, Math.Max(changed.CliffTypes.Count - 1, 0)),
                    KeepWater = args.KeepWater,
                    BlightTile = args.Tool == GroundTool.Blight ? edit.State.Types.BlightTileOf(changed) : -1,
                };
                foreach (var point in args.Points)
                {
                    var middle = GroundTools.Middle(changed, point.X, point.Y);
                    if (middle == _last && args.Tool != GroundTool.Ramp)
                    {
                        continue;
                    }

                    _last = middle;
                    GroundTools.Use(changed, args.Tool, point.X, point.Y, args.Brush, start, edit.Corner);
                }
            },
            (typeof(Strokes), args.Stroke));
    }
}
