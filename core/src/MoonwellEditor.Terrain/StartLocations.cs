using System.Numerics;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The start locations of players who are new on the map. World Editor puts them anywhere on it (3.0.1); here they go where a town can
/// stand, as near the middle as that is, and apart from the others. Those who find no such place stand as near the middle as no other does.
/// </summary>
internal static class StartLocations
{
    // How far apart the places are that are tried, and how far from another start location one with room for a town has to be.
    private const float Step = 256f;
    private const float Apart = 1024f;

    /// <summary>Gives each of some players a start location. One who has one from before keeps it.</summary>
    public static void Add(TerrainEdit edit, IEnumerable<int> players)
    {
        if (edit.State.Ground == null)
        {
            return;
        }

        var others = edit.State.Things.All.Values.Where(thing => thing.IsStart()).Select(ThingEdits.PlaceOf).ToList();
        using var free = Free(edit.State, others).GetEnumerator();
        foreach (var player in players.ToList())
        {
            var state = edit.State;
            if (state.StartOf(player) is { } there)
            {
                At(edit, player, ThingEdits.PlaceOf(edit.Thing(there)));
                continue;
            }

            free.MoveNext();
            var spot = free.Current;
            others.Add(spot);
            var start = ThingEdits.New(ThingKind.StartLocation, ThingRules.StartLocation, player, new PlaceSpot(spot.X, spot.Y), state.Placing);
            start.Position = new Vector3(spot, edit.GroundAt(spot.X, spot.Y));
            start.CreationNumber = state.NextCreation(doodad: false);
            edit.Add(start);
        }
    }

    /// <summary>Moves a start location to where a town can stand.</summary>
    public static void Move(TerrainEdit edit, int number)
    {
        var others = edit.State.Things.All.Where(each => each.Key != number && each.Value.IsStart()).Select(each => ThingEdits.PlaceOf(each.Value));
        var spot = Free(edit.State, [.. others]).First();
        ThingEdits.Each(edit, [number], start => start.Position = new Vector3(spot, edit.GroundAt(spot.X, spot.Y)));
    }

    private static void At(TerrainEdit edit, int player, Vector2 place) => edit.SetInfo(info =>
    {
        var at = info.Players.FindIndex(each => each.Id == player);
        info.Players[at] = Copies.Of(info.Players[at]);
        info.Players[at].StartPosition = place;
    });

    // The places for one start location after another, the best first and without an end. Each that is taken is to be added to the others.
    // None that was passed over gets better by that, so the next one is looked for from there on.
    private static IEnumerable<Vector2> Free(TerrainState state, List<Vector2> others)
    {
        var ground = state.NeedGround();
        var terrain = ground.Terrain;
        var area = MapBounds.Of(terrain, state.Info)?.Playable ?? new MapRect(terrain.Left, terrain.Bottom, terrain.Right, terrain.Top);
        var middle = new Vector2(Snapped((area.Left + area.Right) / 2f), Snapped((area.Bottom + area.Top) / 2f));
        var (across, up) = ((int)((area.Right - area.Left) / 2f / Step), (int)((area.Top - area.Bottom) / 2f / Step));
        List<Vector2> places =
        [
            .. from row in Enumerable.Range(-up, (2 * up) + 1)
               from column in Enumerable.Range(-across, (2 * across) + 1)
               let place = middle + new Vector2(column * Step, row * Step)
               orderby Vector2.DistanceSquared(place, middle), column, row
               select place,
        ];
        var towns = ground.Cells == null ? [] : TownRoom.Among(state, places);
        foreach (var place in towns.Where(place => IsFree(place, Apart)).Concat(places.Where(place => IsFree(place, Step))))
        {
            yield return place;
        }

        while (true)
        {
            yield return middle;
        }

        bool IsFree(Vector2 place, float apart) => others.TrueForAll(other => Vector2.Distance(other, place) >= apart);

        static float Snapped(float along) => MathF.Round(along / GroundRules.TileSize) * GroundRules.TileSize;
    }
}
