using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>What a tool for the ground does at some points, as a part of a stroke: from the mouse button's press to its release.</summary>
/// <param name="Stroke">The stroke's number, another one for each: its parts are one edit.</param>
/// <param name="Tool">The tool.</param>
/// <param name="Points">Where the mouse has been since the part before.</param>
/// <param name="Brush">The brush.</param>
/// <param name="Tile">The tile it gives the ground, by its id, whatever else it does; null for none, but a paint needs one.</param>
/// <param name="CliffType">The type of the cliffs it makes, by its place in the map's list.</param>
/// <param name="KeepWater">Whether a tool for cliffs leaves the water.</param>
/// <param name="Last">
/// Whether nothing more comes of the stroke, which then takes the things off the map that stand on ground barred to them as it left it.
/// </param>
public sealed record StrokeArgs(
    long Stroke,
    GroundTool Tool,
    IReadOnlyList<MapPoint> Points,
    Brush Brush,
    string? Tile = null,
    int CliffType = 0,
    bool KeepWater = false,
    bool Last = false);

/// <summary>A point of the map, in the game's coordinates.</summary>
/// <param name="X">How far east.</param>
/// <param name="Y">How far north.</param>
public sealed record MapPoint(float X, float Y);

/// <summary>The strokes of the tools for the ground on a map.</summary>
internal sealed class Strokes(TerrainPart terrain)
{
    private long? _stroke;
    private StrokeStart _start = new(-1, 0, 0, 0);

    // The corner the brush was around last.
    private (int Column, int Row)? _last;

    // The tiles whose ground it has changed for what stands there.
    private readonly HashSet<(int Column, int Row)> _remade = [];

    /// <summary>
    /// Does a part of a stroke, and gives the numbers of the things that the ground is barred to as it is by now: those go with the
    /// stroke's last part, if it leaves the ground so. What the first part begins on counts for all of it, and the brush is used once at
    /// each corner the mouse comes to, however long it stays: as World Editor's.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="TerrainError.TooLow"/>, and what <see cref="TerrainPart.Do(Action{TerrainEdit}, object?)"/> and the tools refuse.
    /// </exception>
    public IReadOnlyList<int> Go(StrokeArgs args)
    {
        if (args.Points.Count > 0)
        {
            Draw(args);
        }

        var barred = _stroke == args.Stroke ? BarredGround.On(terrain.State, _remade) : [];
        if (!args.Last || barred.Count == 0)
        {
            return barred;
        }

        terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs(barred)), JoinsOf(args));
        return [];
    }

    private static object JoinsOf(StrokeArgs args) => (typeof(Strokes), args.Stroke);

    private void Draw(StrokeArgs args)
    {
        var ground = terrain.State.NeedGround();
        if (_stroke != args.Stroke)
        {
            var begun = ground.Nearest(args.Points[0].X, args.Points[0].Y);
            (_stroke, _start, _last) = (args.Stroke, GroundTools.StartAt(ground.Terrain, terrain.State.Grid!, begun), null);
            _remade.Clear();
        }

        if (GroundTools.IsTooLow(args.Tool, _start))
        {
            throw new RefusedException(TerrainError.TooLow, Texts.Get("terrain.tooLow"));
        }

        TerrainEdit? made = null;
        terrain.Do(
            edit =>
            {
                made = edit;
                var texture = args.Tile != null || args.Tool == GroundTool.Paint ? edit.TileOf(args.Tile ?? "") : -1;
                var changed = edit.State.NeedGround().Terrain;
                var start = _start with
                {
                    Texture = texture,
                    CliffType = Math.Clamp(args.CliffType, 0, Math.Max(changed.CliffTypes.Count - 1, 0)),
                    KeepWater = args.KeepWater,
                    Blight = args.Tool == GroundTool.Blight ? edit.Blight() : null,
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
            JoinsOf(args));
        _remade.UnionWith(made!.Remade);
    }
}
