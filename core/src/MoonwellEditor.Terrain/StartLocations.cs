using System.Numerics;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The start locations of players who are new on the map. World Editor puts them anywhere on it (3.0.1); here they go where a town can
/// stand, as near the middle as that is, and apart from the others.
/// </summary>
internal static class StartLocations
{
    // How far apart the places are that are tried, and how far from another start location one has to be.
    private const float Step = 256f;
    private const float Apart = 1024f;

    /// <summary>Gives each of some players a start location. One who has one from before keeps it.</summary>
    public static void Add(TerrainEdit edit, IEnumerable<int> players)
    {
        foreach (var player in players.ToList())
        {
            var state = edit.State;
            if (state.Ground == null)
            {
                return;
            }

            if (state.StartOf(player) is { } there)
            {
                At(edit, player, ThingEdits.PlaceOf(edit.Thing(there)));
                continue;
            }

            var spot = Free(edit);
            var start = ThingEdits.New(ThingKind.StartLocation, ThingRules.StartLocation, player, new PlaceSpot(spot.X, spot.Y), state.Placing);
            start.Position = new Vector3(spot, edit.GroundAt(spot.X, spot.Y));
            start.CreationNumber = state.NextCreation(doodad: false);
            edit.Add(start);
        }
    }

    /// <summary>Moves a start location to where a town can stand.</summary>
    public static void Move(TerrainEdit edit, int number)
    {
        var spot = Free(edit, number);
        ThingEdits.Each(edit, [number], start => start.Position = new Vector3(spot, edit.GroundAt(spot.X, spot.Y)));
    }

    private static void At(TerrainEdit edit, int player, Vector2 place) => edit.SetInfo(info =>
    {
        var at = info.Players.FindIndex(each => each.Id == player);
        info.Players[at] = Copies.Of(info.Players[at]);
        info.Players[at].StartPosition = place;
    });

    private static Vector2 Free(TerrainEdit edit, int? besides = null)
    {
        var state = edit.State;
        var terrain = state.NeedGround().Terrain;
        var area = MapBounds.Of(terrain, state.Info)?.Playable ?? new MapRect(terrain.Left, terrain.Bottom, terrain.Right, terrain.Top);
        var middle = new Vector2(Snapped((area.Left + area.Right) / 2f), Snapped((area.Bottom + area.Top) / 2f));
        var others = state.Things.All.Where(each => each.Value.IsStart() && each.Key != besides)
            .Select(each => ThingEdits.PlaceOf(each.Value)).ToList();
        var (across, up) = ((int)((area.Right - area.Left) / 2f / Step), (int)((area.Top - area.Bottom) / 2f / Step));
        var places =
            from row in Enumerable.Range(-up, (2 * up) + 1)
            from column in Enumerable.Range(-across, (2 * across) + 1)
            let place = middle + new Vector2(column * Step, row * Step)
            where others.TrueForAll(other => Vector2.Distance(other, place) >= Apart)
            orderby Vector2.DistanceSquared(place, middle), column, row
            select place;
        return places.Where(place => state.Ground?.Cells != null && TownRoom.At(state, place)).Cast<Vector2?>().FirstOrDefault() ?? middle;

        static float Snapped(float along) => MathF.Round(along / GroundRules.TileSize) * GroundRules.TileSize;
    }
}
