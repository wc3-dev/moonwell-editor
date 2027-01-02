using System.Numerics;
using War3Net.Build.Common;
using War3Net.Build.Info;

namespace MoonwellEditor.Terrain;

/// <summary>
/// Near whom each player starts where a game puts teams together, in a map that has no priorities of its own for that. World Editor works
/// them out from where the start locations stand, for the users alone and among them: high for all who are up to a quarter farther away than
/// the nearest, and low for those who are up to half farther away. All 2,096 pairs in the game's own maps are so, and all in 33 maps that it
/// saved after edits (3.0.1, 2027-01-02). None of them is exactly half farther away.
/// </summary>
internal static class StartPriorities
{
    private const float HighUpTo = 1.25f;
    private const float LowUpTo = 1.5f;

    /// <summary>Whether a map has priorities of its own, which stay as they are.</summary>
    public static bool AreOwn(MapInfo info) => info.MapFlags.HasFlag(MapFlags.ModifyAllyPriorities);

    /// <summary>What they go by: the users, and where each starts.</summary>
    public static IEnumerable<(int Player, Vector2 Start)> Starts(MapInfo info) =>
        info.Players.Where(IsUser).Select(player => (player.Id, player.StartPosition));

    /// <summary>
    /// Gives the users of a map those that World Editor does. The other players keep what the map has: it writes what was in memory for them.
    /// </summary>
    public static void WorkOut(MapInfo info)
    {
        var starts = Starts(info).ToList();
        for (var place = 0; place < info.Players.Count; place++)
        {
            if (!IsUser(info.Players[place]))
            {
                continue;
            }

            var player = info.Players[place] = Copies.Of(info.Players[place]);
            var others = starts.Where(other => other.Player != player.Id)
                .Select(other => (other.Player, Distance: Vector2.Distance(other.Start, player.StartPosition))).ToList();
            var nearest = others.Select(other => other.Distance).DefaultIfEmpty().Min();
            player.AllyHighPriorityFlags = Mask(others.Where(other => other.Distance <= nearest * HighUpTo));
            player.AllyLowPriorityFlags = Mask(others.Where(other => other.Distance > nearest * HighUpTo && other.Distance <= nearest * LowUpTo));
            (player.EnemyHighPriorityFlags, player.EnemyLowPriorityFlags) = (new Bitmask32(0), new Bitmask32(0));
        }

        static Bitmask32 Mask(IEnumerable<(int Player, float Distance)> players) =>
            new(players.Aggregate(0, (mask, player) => mask | (1 << player.Player)));
    }

    // A damaged map can have players with numbers that no mask has room for.
    private static bool IsUser(PlayerData player) => player is { Controller: PlayerController.User, Id: >= 0 and < 32 };
}
