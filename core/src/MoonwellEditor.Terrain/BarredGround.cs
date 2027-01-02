using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// Whether the ground is barred to a thing where it would stand: a cell of the map's pathing that it covers (<see cref="CellsUnder"/>) has
/// one of the bits that its type does not stand on (<see cref="TypeLimits.Bars"/>). World Editor puts nothing there (tried for every kind
/// of thing in 3.0.1, 2026-12-30, and so are the 466 maps of the install). What the doodads there make of the pathing does not count, as
/// those take up room themselves (<see cref="Crowding"/>). The page has the same rule, to show where a thing can stand
/// (<c>terrain/room.ts</c>).
/// </summary>
internal sealed class BarredGround
{
    private readonly TerrainState _state;
    private readonly PlacedThings _drawn;
    private readonly Lazy<Crowding> _there;

    /// <summary>The ground at some places.</summary>
    /// <param name="state">The map's terrain.</param>
    /// <param name="places">The places.</param>
    /// <param name="before">
    /// Things that an edit has changed as they were, by their numbers: the pathing only follows once the edit ends.
    /// </param>
    public BarredGround(TerrainState state, IReadOnlyCollection<Vector2> places, IReadOnlyDictionary<int, WidgetData>? before = null)
    {
        _state = state;
        _drawn = new PlacedThings(state.LooksIn(GraphicsMode.Sd), null, null);
        _there = new Lazy<Crowding>(() =>
        {
            var there = new Crowding(state, places);
            foreach (var (number, thing) in before ?? new Dictionary<int, WidgetData>())
            {
                there.Add(number, thing);
            }

            return there;
        });
    }

    /// <summary>What is thrown when a thing would stand there.</summary>
    public static RefusedException Refused() => new(TerrainError.Barred, Texts.Get("terrain.barred"));

    /// <summary>Whether it is barred to a thing.</summary>
    public bool Has(WidgetData thing)
    {
        if (_state.Ground is not { Cells: { } cells } ground || _state.Placing.LimitsOf(thing) is not { Bars: not 0 and var bars })
        {
            return false;
        }

        var up = cells.Length / ground.CellsAcross;
        var placed = _drawn.Of(0, thing);
        return CellsUnder.Of(placed, ground.Terrain).Any(cell =>
            cell.X >= 0 && cell.Y >= 0 && cell.X < ground.CellsAcross && cell.Y < up
            && (BitsOf(cells[(cell.Y * ground.CellsAcross) + cell.X]) & bars) != 0
            && !_there.Value.HasDoodadOn(placed, cell.X, cell.Y));
    }

    /// <summary>
    /// The numbers of the things that some tiles are barred to, where they stand on them. World Editor takes those off the map when a
    /// stroke or a paste changes the ground so, and leaves all others where they are, however deep they stand (3.0.1, 2026-12-30). What is
    /// on a bridge or in the mouth of a cave stands on that, whatever the ground under it is. One that is in a file that a save could not
    /// write is none of them.
    /// </summary>
    /// <param name="state">The map's terrain, whose pathing goes by the ground on these tiles.</param>
    /// <param name="tiles">The tiles, by column and row.</param>
    public static IReadOnlyList<int> On(TerrainState state, IReadOnlySet<(int Column, int Row)> tiles)
    {
        if (tiles.Count == 0 || state.Ground is not { Cells: not null } ground)
        {
            return [];
        }

        var looks = state.LooksIn(GraphicsMode.Sd);
        var (drawn, types, stamps) = (new PlacedThings(looks, null, null), state.Placing, new PlacedStamps(looks));
        var pathing = state.PathingWith([]);

        // Most strokes bar nothing, so the bridges and the caves are only looked for once the ground alone does.
        var bridged = new Lazy<Func<int, int, byte>>(() => state.PathingWith(
        [
            .. stamps.On(state.Things.All.Values.OfType<DoodadData>()).Where(stamp => stamp.Bridge), .. stamps.OfThoseInPathing(state),
        ]).Over(tiles));
        var terrain = ground.Terrain;
        var far = new Vector2(Crowding.FurthestOf(state, drawn) + PathingRules.CellSize);
        var first = new Vector2(terrain.Left, terrain.Bottom);
        var least = first + (new Vector2(tiles.Min(tile => tile.Column), tiles.Min(tile => tile.Row)) * GroundRules.TileSize) - far;
        var most = first + (new Vector2(tiles.Max(tile => tile.Column) + 1, tiles.Max(tile => tile.Row) + 1) * GroundRules.TileSize) + far;
        return
        [
            .. from each in state.Things.All
               let at = ThingEdits.PlaceOf(each.Value)
               where at.X >= least.X && at.Y >= least.Y && at.X <= most.X && at.Y <= most.Y
               let bars = types.LimitsOf(each.Value)?.Bars ?? 0
               where bars != 0 && state.Writes(ThingEdits.FileOf(each.Value))
                   && CellsUnder.Of(drawn.Of(0, each.Value), terrain).Any(cell => IsBarred(cell, bars))
               select each.Key,
        ];

        bool IsBarred((int X, int Y) cell, int bars) =>
            cell.X >= 0 && cell.Y >= 0 && cell.X < ground.CellsAcross && cell.Y < (ground.Rows - 1) * Pathing.CellsAcross
            && tiles.Contains((cell.X / Pathing.CellsAcross, cell.Y / Pathing.CellsAcross))
            && (BitsOf(pathing.Bare(cell.X, cell.Y)) & bars) != 0
            && (BitsOf(bridged.Value(cell.X, cell.Y)) & bars) != 0;
    }

    /// <summary>
    /// The numbers of some newly pasted things that the ground is barred to, without the pathing of any pasted doodad. Pre-existing
    /// doodads, all bridges (including pasted ones) and caves keep their cells on the map.
    /// </summary>
    /// <param name="state">The map's terrain, with the pasted things and repathed ground.</param>
    /// <param name="numbers">The pasted things' numbers.</param>
    /// <param name="left">The pasted things still to check.</param>
    public static IReadOnlyList<int> Pasted(TerrainState state, IReadOnlySet<int> numbers, IEnumerable<int> left)
    {
        if (state.Ground is not { Cells: { } groundCells } ground)
        {
            return [];
        }

        var check = left.ToList();
        if (check.Count == 0)
        {
            return [];
        }

        var looks = state.LooksIn(GraphicsMode.Sd);
        var (drawn, types, stamps) = (new PlacedThings(looks, null, null), state.Placing, new PlacedStamps(looks));
        var terrain = ground.Terrain;
        var up = (ground.Rows - 1) * Pathing.CellsAcross;
        var pastedStamps = state.Things.All
            .Where(each => numbers.Contains(each.Key) && each.Value is DoodadData)
            .Select(each => (each.Key, Stamp: stamps.Of(each.Value)))
            .Where(each => each.Stamp is { Bridge: false })
            .ToList();
        var pastedDoodads = pastedStamps.Select(each => each.Key).ToHashSet();

        var cells = groundCells;
        if (pastedStamps.Count > 0 && state.PathingLacks.Count == 0)
        {
            var tiles = new HashSet<(int Column, int Row)>();
            foreach (var (_, stamp) in pastedStamps)
            {
                var (column, row) = ground.TileAt(stamp!.X, stamp.Y);
                var reach = stamps.ReachOf(stamp);
                for (var y = Math.Max(0, row - reach); y < Math.Min(ground.Rows - 1, row + reach); y++)
                {
                    for (var x = Math.Max(0, column - reach); x < Math.Min(ground.Columns - 1, column + reach); x++)
                    {
                        tiles.Add((x, y));
                    }
                }
            }

            if (tiles.Count > 0)
            {
                cells = (byte[])groundCells.Clone();
                var kept = stamps.On(state.Things.All.Where(each => !pastedDoodads.Contains(each.Key)).Select(each => each.Value).OfType<DoodadData>());
                state.PathingWith([.. kept, .. stamps.OfThoseInPathing(state)]).Rebuild(cells, tiles);
            }
        }

        var there = new Crowding(state, [.. check.Select(number => ThingEdits.PlaceOf(state.Need(number)))], pastedDoodads);
        return
        [
            .. from number in check
               let thing = state.Need(number)
               let bars = types.LimitsOf(thing)?.Bars ?? 0
               let placed = drawn.Of(0, thing)
               where bars != 0 && state.Writes(ThingEdits.FileOf(thing))
                   && CellsUnder.Of(placed, terrain).Any(cell =>
                       cell.X >= 0 && cell.Y >= 0 && cell.X < ground.CellsAcross && cell.Y < up
                       && (BitsOf(cells[(cell.Y * ground.CellsAcross) + cell.X]) & bars) != 0
                       && !there.HasDoodadOn(placed, cell.X, cell.Y))
               select number,
        ];
    }

    /// <summary>Whether some things that were changed stand there now that did not before. What does already can be moved on.</summary>
    /// <param name="state">The map's terrain, with the change.</param>
    /// <param name="before">The things as they were, by their numbers.</param>
    public static bool Came(TerrainState state, IReadOnlyDictionary<int, WidgetData> before)
    {
        var now = before.Keys.ToDictionary(number => number, state.Need);
        var barred = new BarredGround(state, [.. before.Values.Concat(now.Values).Select(ThingEdits.PlaceOf)], before);
        return now.Any(thing => barred.Has(thing.Value) && !barred.Has(before[thing.Key]));
    }

    // A cell's own bits, and whether it is a cliff or water. Only cliffs stop what swims and not what flies: nothing flies over the
    // boundary. And ships float on the water, but on a bridge nothing tells what is under it: its cells have at most blight.
    private static int BitsOf(byte cell) => cell
        | ((cell & (PathingRules.NotSwimmable | PathingRules.NotFlyable)) == PathingRules.NotSwimmable ? PathingRules.Cliff : 0)
        | ((cell & ~PathingRules.Blighted) != 0 && (cell & PathingRules.NotFloatable) == 0 ? PathingRules.Water : 0);
}
