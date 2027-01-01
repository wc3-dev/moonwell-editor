using System.Numerics;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// Whether a town's hall can stand at a start location, without which World Editor takes the map for no melee map: all of the 16 by 16
/// cells round it can be built on, no destructable takes any of them up, not even a bridge, and no gold mine is near. Other units do not
/// matter, nor do buildings, not even right on it (3.0.1, asked with one thing at a time, 2026-12-29; bridges 2026-12-31).
/// </summary>
internal static class TownRoom
{
    private const int Side = 16;

    // One at 749 is refused, and one at 751 taken, both slantwise.
    private const float FromMine = 750f;

    private static readonly int GoldMine = ThingRules.GoldMine.FromRawcode();

    private static readonly Body Hall = new(0, false, Side, Side, new string('2', Side * Side));

    /// <summary>Whether it can at each of some start locations.</summary>
    public static bool AtAll(TerrainState state, IEnumerable<WidgetData> starts)
    {
        List<Vector2> places = [.. starts.Select(ThingEdits.PlaceOf)];
        return Among(state, places).Count() == places.Count;
    }

    /// <summary>Those of some places where it can. Each is only looked at when it is asked for, and what stands on the map once for all.</summary>
    public static IEnumerable<Vector2> Among(TerrainState state, IReadOnlyCollection<Vector2> places)
    {
        List<Vector2> mines = [.. state.Things.All.Values.Where(thing => thing is UnitData && thing.TypeId == GoldMine).Select(ThingEdits.PlaceOf)];
        var things = new Crowding(state, places, bridges: true);
        return places.Where(place => IsBuildable(state.NeedGround(), place)
            && !things.AnyDestructableIn(place, Hall)
            && mines.TrueForAll(mine => Vector2.Distance(mine, place) >= FromMine));
    }

    private static bool IsBuildable(Ground ground, Vector2 place)
    {
        var lie = PictureLie.Of(Side, Side, place.X - ground.Terrain.Left, place.Y - ground.Terrain.Bottom, 0);
        var up = ground.Cells!.Length / ground.CellsAcross;
        for (var y = lie.Bottom; y < lie.Bottom + Side; y++)
        {
            for (var x = lie.Left; x < lie.Left + Side; x++)
            {
                if (x < 0 || y < 0 || x >= ground.CellsAcross || y >= up || !Pathing.IsBuildable(ground.Cells[(y * ground.CellsAcross) + x]))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
