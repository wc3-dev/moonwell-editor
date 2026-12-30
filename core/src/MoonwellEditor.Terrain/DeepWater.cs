using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// Whether the water is too deep for a thing where it would stand: that is where only ships go, for a unit that walks or hovers
/// (<see cref="TypeLimits.Walks"/>). Of the 52,000 in the 466 maps of the install (3.0.1, counted 2026-12-30) none stands there, and
/// one has a cell of it in its circle. The page has the same rule, to show where a unit can stand (<c>terrain/room.ts</c>).
/// </summary>
internal sealed class DeepWater(TerrainState state)
{
    // As near as units come to each other by the digits of their places alone (Crowding).
    private const float Touching = 0.05f;

    private readonly Ground? _ground = state.Ground;
    private readonly PlacedThings _drawn = new(state.LooksIn(GraphicsMode.Sd), null, null);

    /// <summary>What is thrown when a thing would stand there.</summary>
    public static RefusedException Refused() => new(TerrainError.TooDeep, Texts.Get("terrain.tooDeep"));

    /// <summary>Whether it is for a thing.</summary>
    public bool Has(WidgetData thing)
    {
        if (_ground == null || state.Placing.LimitsOf(thing) is not { Walks: true })
        {
            return false;
        }

        var at = ThingEdits.PlaceOf(thing);
        if (_ground.OnlyShipsAt(at.X, at.Y))
        {
            return true;
        }

        var side = (float)PathingRules.CellSize;
        var radius = _drawn.Of(0, thing).Body?.Radius ?? 0f;
        var least = new Vector2(_ground.Terrain.Left, _ground.Terrain.Bottom);
        var from = at - least;
        for (var y = MathF.Floor((from.Y - radius) / side) * side; y < from.Y + radius; y += side)
        {
            for (var x = MathF.Floor((from.X - radius) / side) * side; x < from.X + radius; x += side)
            {
                var corner = new Vector2(x, y);
                var middle = least + corner + new Vector2(side / 2f);
                if (Vector2.Distance(from, Vector2.Clamp(from, corner, corner + new Vector2(side))) < radius - Touching
                    && _ground.OnlyShipsAt(middle.X, middle.Y))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether some things that were changed stand there now that did not before. What does already can be moved on.</summary>
    /// <param name="state">The map's terrain, with the change.</param>
    /// <param name="before">The things as they were, by their numbers.</param>
    public static bool Came(TerrainState state, IReadOnlyDictionary<int, WidgetData> before)
    {
        var water = new DeepWater(state);
        return before.Any(thing => water.Has(state.Need(thing.Key)) && !water.Has(thing.Value));
    }
}
