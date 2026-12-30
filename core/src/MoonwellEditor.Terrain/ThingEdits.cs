using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>A place for a new thing, and how it stands there.</summary>
/// <param name="X">Where it goes.</param>
/// <param name="Y">Where it goes.</param>
/// <param name="Facing">Its facing in degrees, counter-clockwise from east.</param>
/// <param name="ScaleX">A doodad's or destructable's scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Variation">Its variation, from 0; null for one by chance.</param>
public sealed record PlaceSpot(
    float X, float Y, float Facing = 270, float ScaleX = 1, float ScaleY = 1, float ScaleZ = 1, int? Variation = null);

/// <summary>Things to place.</summary>
/// <param name="Kind">What they are.</param>
/// <param name="TypeId">Their type.</param>
/// <param name="Owner">The player units belong to, from 0; an item's is the neutral one.</param>
/// <param name="Spots">
/// Where they go; none is placed off the map. A player has one start location, so that one moves to the first.
/// </param>
/// <param name="Overlap">Whether they may stand in others; else those that would are left out.</param>
/// <param name="Trail">
/// The number of the drag that they are a part of, another one for each: its parts are one edit. Null for a part of none.
/// </param>
public sealed record PlaceArgs(
    ThingKind Kind, string TypeId, int Owner, IReadOnlyList<PlaceSpot> Spots, bool Overlap = false, long? Trail = null);

/// <summary>Placed things.</summary>
/// <param name="Numbers">Their numbers.</param>
public sealed record ThingsArgs(IReadOnlyList<int> Numbers);

/// <summary>Where a thing goes.</summary>
/// <param name="Number">Its number.</param>
/// <param name="X">Where it goes.</param>
/// <param name="Y">Where it goes.</param>
public sealed record ThingSpot(int Number, float X, float Y);

/// <summary>Things to move.</summary>
/// <param name="Things">Each with its new place; one asked off the map stops at its edge.</param>
/// <param name="Overlap">Whether they may come to stand in others; else that is refused.</param>
public sealed record MoveArgs(IReadOnlyList<ThingSpot> Things, bool Overlap = false);

/// <summary>Things to have twice.</summary>
/// <param name="Numbers">Their numbers. A start location is left out: a player has one.</param>
/// <param name="X">How far from it the copy of each goes, in game units; one that would go off the map stops at its edge.</param>
/// <param name="Y">The same to the north.</param>
/// <param name="Z">The same up, for doodads and destructables, which then keep that height whatever the ground does.</param>
/// <param name="Overlap">Whether the copies may stand in others; else that is refused, but for one that goes nowhere.</param>
public sealed record DuplicateArgs(IReadOnlyList<int> Numbers, float X = 0, float Y = 0, float Z = 0, bool Overlap = false);

/// <summary>What things are turned about.</summary>
public enum TurnAxis
{
    /// <summary>The line up through them: they face another way.</summary>
    Up,

    /// <summary>The line to the east: they tilt north or south.</summary>
    East,

    /// <summary>The line to the north: they tilt east or west.</summary>
    North,
}

/// <summary>Things to turn.</summary>
/// <param name="Numbers">Their numbers.</param>
/// <param name="Degrees">How far, counter-clockwise for who looks against the line they turn about.</param>
/// <param name="Together">Whether they turn about their middle, else each where it stands. They tilt each where it stands.</param>
/// <param name="About">What they turn about. Only doodads and destructables tilt; units and items among them stay as they are.</param>
/// <param name="Overlap">Whether they may come to stand in others; else that is refused.</param>
public sealed record TurnArgs(
    IReadOnlyList<int> Numbers, float Degrees, bool Together, TurnAxis About = TurnAxis.Up, bool Overlap = false);

/// <summary>Things to turn or mirror about their middle.</summary>
/// <param name="Numbers">Their numbers.</param>
/// <param name="How">How.</param>
/// <param name="Overlap">Whether they may come to stand in others; else that is refused.</param>
public sealed record ArrangeArgs(IReadOnlyList<int> Numbers, Arrangement How, bool Overlap = false);

/// <summary>Doodads and destructables to give another size.</summary>
/// <param name="Numbers">Their numbers; units and items among them are left as they are.</param>
/// <param name="X">What the scale along each one's own x is multiplied by.</param>
/// <param name="Y">The same along its y.</param>
/// <param name="Z">The same along its z.</param>
public sealed record ResizeArgs(IReadOnlyList<int> Numbers, float X, float Y, float Z);

/// <summary>Doodads and destructables to move up or down, which then keep that height whatever the ground does.</summary>
/// <param name="Numbers">Their numbers; units and items among them are left as they are.</param>
/// <param name="By">How far up, in game units; down when negative.</param>
public sealed record LiftArgs(IReadOnlyList<int> Numbers, float By);

/// <summary>Doodads and destructables to put back on the ground, their heights fixed no more.</summary>
/// <param name="Numbers">Their numbers; null for all there are.</param>
public sealed record SettleArgs(IReadOnlyList<int>? Numbers);

/// <summary>Units to give to a player.</summary>
/// <param name="Numbers">Their numbers.</param>
/// <param name="Owner">The player, from 0.</param>
public sealed record OwnArgs(IReadOnlyList<int> Numbers, int Owner);

/// <summary>
/// A type to put in the place of another. The triggers that use such a thing follow, as its name there has the type in it.
/// </summary>
/// <param name="Kind">What both are.</param>
/// <param name="From">The type there is.</param>
/// <param name="To">The type to have.</param>
/// <param name="Swap">Whether the things of the new type become the old one.</param>
/// <param name="Vary">Whether each gets a variation by chance, else only one whose variation the new type does not have.</param>
/// <param name="Numbers">The things to look at; null for all.</param>
public sealed record ReplaceThingsArgs(
    ThingKind Kind, string From, string To, bool Swap, bool Vary, IReadOnlyList<int>? Numbers = null);

/// <summary>
/// What is done to the placed things. A new one takes World Editor's values (read from Blizzard's maps): the next creation
/// number in its file, the ground's height; a doodad life 255, a destructable life 100; a unit 12500 gold and hero level 1; an
/// item belongs to Neutral Passive.
/// </summary>
internal static class ThingEdits
{
    /// <summary>A degree in radians.</summary>
    public const float Degree = MathF.PI / 180f;

    /// <summary>What a file says of a thing that is in no group.</summary>
    public const uint NoGroup = uint.MaxValue;

    /// <summary>What World Editor writes for every doodad of the install's maps; what it stands for is not known.</summary>
    public const int NoUnk1 = -1;

    /// <summary>
    /// Places things, and gives their numbers. What would be off the map is left out, and what would stand in something, one of
    /// the others too, or on ground that is barred to it.
    /// </summary>
    public static IReadOnlyList<int> Place(TerrainEdit edit, PlaceArgs args)
    {
        var state = edit.State;
        var types = state.Placing;
        types.Need(args.Kind, args.TypeId);
        if (args.Kind == ThingKind.StartLocation && args.Spots.Count > 0
            && state.StartOf(args.Owner) is { } start)
        {
            Move(edit, new MoveArgs([new ThingSpot(start, args.Spots[0].X, args.Spots[0].Y)]));
            return [start];
        }

        if (!HasPlayer(state, args.Kind, args.Owner))
        {
            throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noPlayer", ("number", args.Owner + 1L)));
        }

        var ground = state.NeedGround();
        var numbers = new List<int>();
        var places = args.Spots.Select(spot => new Vector2(spot.X, spot.Y)).ToList();
        var there = args.Overlap ? null : new Crowding(state, places);
        var barred = new BarredGround(state, places);
        foreach (var spot in args.Spots.Take(args.Kind == ThingKind.StartLocation ? 1 : args.Spots.Count))
        {
            var thing = New(args.Kind, args.TypeId, args.Owner, spot, types);
            var at = types.Snapped(thing, new Vector2(spot.X, spot.Y));
            if (!ground.Has(at))
            {
                continue;
            }

            thing.Position = new Vector3(at, edit.GroundAt(at.X, at.Y));
            if (barred.Has(thing) || there?.Under(thing).Any() == true)
            {
                continue;
            }

            thing.CreationNumber = state.NextCreation(thing is DoodadData);
            numbers.Add(edit.Add(thing));
            there?.Add(numbers[^1], thing);
        }

        return numbers;
    }

    /// <summary>A new thing, which has yet to get its creation number and its place on the ground.</summary>
    public static WidgetData New(ThingKind kind, string typeId, int owner, PlaceSpot spot, ThingTypes types)
    {
        WidgetData thing = kind is ThingKind.Doodad or ThingKind.Destructable
            ? new DoodadData
            {
                Variation = spot.Variation ?? Random.Shared.Next(types.VariationsOf(kind, typeId)),
                State = DoodadState.Normal,
                Life = kind == ThingKind.Destructable ? (byte)100 : byte.MaxValue,
                GroupId = NoGroup,
                Unk1 = NoUnk1,
            }
            : NewUnit(kind, owner);
        thing.TypeId = thing.SkinId = typeId.FromRawcode();
        thing.Rotation = Arrangements.Turned(spot.Facing * Degree);
        thing.MapItemTableId = -1;
        if (thing is DoodadData doodad)
        {
            doodad.Scale = new Vector3(types.Sized(doodad, spot.ScaleX), types.Sized(doodad, spot.ScaleY), types.Sized(doodad, spot.ScaleZ));
        }

        return thing;
    }

    /// <summary>
    /// Moves things, each to its place on the ground there; one whose height is fixed keeps it over the ground. Several that go the same
    /// way keep their places to each other: all go as far as those that keep to the grid.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.Taken"/> or <see cref="TerrainError.Barred"/>.</exception>
    public static void Move(TerrainEdit edit, MoveArgs args) => InRoom(edit, args.Things.Select(thing => thing.Number), args.Overlap, () =>
    {
        // The places cross the bridge as numbers with fewer digits than the page works with.
        const float Alike = 0.1f;
        var types = edit.State.Placing;
        var going = args.Things.Select(spot => (Spot: spot, Thing: edit.Thing(spot.Number))).ToList();
        var ways = going.Select(each => new Vector2(each.Spot.X, each.Spot.Y) - types.PlaceOf(each.Thing)).ToList();
        var way = ways.Count > 1 && ways.TrueForAll(each => Vector2.Distance(each, ways[0]) < Alike)
            ? Stepped(types, going.Select(each => each.Thing), ways[0])
            : (Vector2?)null;
        foreach (var (spot, _) in going)
        {
            Each(edit, [spot.Number], thing => thing.Position = Stood(
                edit, thing, way is { } by ? types.PlaceOf(thing) + by : new Vector2(spot.X, spot.Y)));
        }
    });

    /// <summary>
    /// Puts copies of things some way from them, all as one, and gives the copies' numbers. What was copied to be pasted stays.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.Taken"/> or <see cref="TerrainError.Barred"/>.</exception>
    public static IReadOnlyList<int> Duplicate(TerrainEdit edit, DuplicateArgs args)
    {
        var state = edit.State;
        var types = state.Placing;
        var goes = (args.X, args.Y) != (0f, 0f);
        var originals = args.Numbers.Distinct().Select(number => (Number: number, Thing: edit.Thing(number)))
            .Where(each => !each.Thing.IsStart()).ToList();
        var by = Stepped(types, originals.Select(each => each.Thing), new Vector2(args.X, args.Y));
        var places = originals.Select(each => PlaceOf(each.Thing)).SelectMany(at => new[] { at, at + by }).ToList();
        var there = args.Overlap || !goes ? null : new Crowding(state, places);
        var barred = new BarredGround(state, places);
        var copies = originals.Select(each =>
        {
            var (number, original) = each;
            var copy = Copies.Of(original);
            copy.CreationNumber = state.NextCreation(copy is DoodadData);
            if (goes)
            {
                copy.Position = Stood(edit, copy, types.PlaceOf(original) + by);
            }

            if (args.Z != 0)
            {
                Raise(edit, copy, args.Z);
            }

            if (goes && barred.Has(copy) && !barred.Has(original))
            {
                throw BarredGround.Refused();
            }

            // It may stand in what its original does, as if that were moved on, but not in the original.
            if (there != null && there.Under(copy).Except(there.Under(original).Where(under => under != number)).Any())
            {
                throw Taken();
            }

            Properties.Mark(copy);
            return copy;
        }).ToList();
        return [.. copies.Select(edit.Add)];
    }

    /// <summary>Turns things, each where it stands or all about their middle, or tilts them.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="TerrainError.Taken"/>, <see cref="TerrainError.Barred"/>, or <see cref="TerrainError.TerrainFile"/>: the map's file has no room for a tilt.
    /// </exception>
    public static void Turn(TerrainEdit edit, TurnArgs args) => InRoom(edit, args.Numbers, args.Overlap, () =>
    {
        if (args.About != TurnAxis.Up)
        {
            Tilts.Tilt(edit, args.Numbers, args.About, args.Degrees * Degree);
            return;
        }

        var turn = ThingTurn.By(args.Degrees);
        if (args.Together)
        {
            AboutMiddle(edit, args.Numbers, turn);
        }
        else
        {
            Each(edit, args.Numbers, thing => Face(edit, thing, () => Tilts.Follow(thing, edit.State.Placing, turn)));
        }
    });

    /// <summary>Turns things a quarter or mirrors them, about their middle.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.Taken"/> or <see cref="TerrainError.Barred"/>.</exception>
    public static void Arrange(TerrainEdit edit, ArrangeArgs args) =>
        InRoom(edit, args.Numbers, args.Overlap, () => AboutMiddle(edit, args.Numbers, ThingTurn.Of(args.How)));

    /// <summary>
    /// Has a thing face another way where it stands. When its pathing texture lies the other way then, it goes to the grid again.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="thing">The thing, a copy.</param>
    /// <param name="turn">Gives it the facing.</param>
    public static void Face(TerrainEdit edit, WidgetData thing, Action turn)
    {
        var types = edit.State.Placing;
        var (at, lay) = (types.PlaceOf(thing), types.LieOf(thing));
        turn();
        if (types.LieOf(thing) != lay && HalfStep(lay.Across / 2, lay.Up / 2) is not 0f and var step)
        {
            thing.Position = Stood(edit, thing, at + new Vector2(step));
        }
    }

    /// <summary>Gives doodads and destructables another size, within what their types allow, as they are drawn.</summary>
    public static void Resize(TerrainEdit edit, ResizeArgs args) =>
        Each(
            edit,
            args.Numbers.Where(number => edit.Thing(number) is DoodadData),
            thing =>
            {
                var (types, doodad, scale) = (edit.State.Placing, (DoodadData)thing, thing.Scale);
                thing.Scale = new Vector3(
                    types.Resized(doodad, scale.X, args.X), types.Resized(doodad, scale.Y, args.Y), types.Resized(doodad, scale.Z, args.Z));
            });

    /// <summary>Moves doodads and destructables up or down from where they are drawn, and fixes their height there.</summary>
    public static void Lift(TerrainEdit edit, LiftArgs args) => Each(edit, args.Numbers, thing => Raise(edit, thing, args.By));

    /// <summary>How high a doodad or destructable is drawn, which floats on the water if its height is not fixed and its type does.</summary>
    public static float HeightOf(TerrainEdit edit, DoodadData doodad) => doodad.IsFixed()
        ? doodad.Position.Z
        : new PlacedThings(edit.State.LooksIn(GraphicsMode.Sd), edit.State.Grid, null).Of(0, doodad).Z;

    /// <summary>Puts doodads and destructables back on the ground.</summary>
    public static void Settle(TerrainEdit edit, SettleArgs args) =>
        Each(edit, (args.Numbers ?? [.. edit.State.Things.All.Keys]).Where(number => edit.Thing(number).IsFixed()), thing =>
        {
            ((DoodadData)thing).State &= ~DoodadState.WithZ;
            thing.Position = thing.Position with { Z = edit.GroundAt(thing.Position.X, thing.Position.Y) };
        });

    /// <summary>
    /// Gives units to a player. A start location goes to no player who has one, nor to a neutral one, and items belong to nobody.
    /// </summary>
    public static void Own(TerrainEdit edit, OwnArgs args) => Each(edit, args.Numbers, thing =>
    {
        if (thing is UnitData unit && MayOwn(edit, unit, args.Owner))
        {
            UnitOwner.Give(unit, args.Owner);
        }
    });

    /// <summary>Whether a unit can be given to a player.</summary>
    public static bool MayOwn(TerrainEdit edit, UnitData unit, int player) => edit.State.Placing.KindOf(unit) switch
    {
        ThingKind.Item => false,
        var kind => HasPlayer(edit.State, kind, player) && (kind != ThingKind.StartLocation || edit.State.StartOf(player) == null),
    };

    /// <summary>
    /// Whether there is a player whom a new thing can belong to, if one of its kind belongs to a player at all. The script makes
    /// no units of the two other neutral players, and only the players the map lists have a start location.
    /// </summary>
    public static bool HasPlayer(TerrainState state, ThingKind kind, int player) => kind switch
    {
        ThingKind.Unit => player == PlayerRules.NeutralHostile || player == PlayerRules.NeutralPassive
            || (player >= 0 && player < (state.Info is { } info ? UnitOwner.Players(info) : PlayerRules.NeutralHostile)),
        ThingKind.StartLocation => state.Info?.Players.Exists(each => each.Id == player) == true,
        _ => true,
    };

    /// <summary>Takes things off the map.</summary>
    public static void Remove(TerrainEdit edit, ThingsArgs args)
    {
        foreach (var number in args.Numbers.Distinct())
        {
            edit.Thing(number);
            edit.Set(number, (WidgetData?)null);
        }
    }

    /// <summary>
    /// Puts a type in the place of another, with its own skin where the old one had its own. Gives how many things changed. As in
    /// World Editor a unit loses what was set for the old type's abilities, a hero its learned skills, and each goes to the grid
    /// of its new type and faces a way that has.
    /// </summary>
    public static int Replace(TerrainEdit edit, ReplaceThingsArgs args)
    {
        var types = edit.State.Placing;
        types.Need(args.Kind, args.To);
        if (args.Swap || args.From == ThingRules.StartLocation || args.From.Length != args.To.Length)
        {
            // A map can have things of a type that is no more, but not of one that is no id.
            types.Need(args.Kind, args.From);
        }

        var doodads = args.Kind is ThingKind.Doodad or ThingKind.Destructable;
        var (from, to) = (args.From.FromRawcode(), args.To.FromRawcode());
        var numbers = (args.Numbers ?? [.. edit.State.Things.All.Keys]).Where(number =>
            from != to && edit.Thing(number) is var thing && thing is DoodadData == doodads
            && (thing.TypeId == from || (args.Swap && thing.TypeId == to))).ToList();
        Each(edit, numbers, thing =>
        {
            var at = types.PlaceOf(thing);
            var type = thing.TypeId == from ? to : from;
            var count = types.VariationsOf(args.Kind, type.ToRawcode());
            thing.SkinId = thing.SkinId == thing.TypeId || thing.SkinId == 0 ? type : thing.SkinId;
            thing.TypeId = type;
            thing.Variation = doodads && (args.Vary || thing.Variation >= count) ? Random.Shared.Next(count) : thing.Variation;
            if (thing is DoodadData doodad)
            {
                doodad.Rotation = types.Faced(doodad);
            }
            else
            {
                ((UnitData)thing).AbilityData.Clear();
            }

            thing.Position = types.Snapped(thing, at) == PlaceOf(thing) ? thing.Position : Stood(edit, thing, at);
        });
        return numbers.Count;
    }

    /// <summary>
    /// Where a thing stands when it is put at a point, by its type and the way it faces. It stops at the map's edge; one that is
    /// off the map already goes no further off it.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="thing">The thing.</param>
    /// <param name="at">The point.</param>
    /// <param name="down">Whether it goes to the lesser of two places of the grid in the middle between them.</param>
    public static Vector3 Stood(TerrainEdit edit, WidgetData thing, Vector2 at, bool down = false)
    {
        var (least, most) = RoomFor(edit, [PlaceOf(thing)]);
        var near = edit.State.Placing.Snapped(thing, Vector2.Clamp(at, least, most), down);
        var place = new Vector2(Inside(near.X, least.X, most.X), Inside(near.Y, least.Y, most.Y));
        var over = thing.IsFixed() ? thing.Position.Z - edit.GroundAt(thing.Position.X, thing.Position.Y) : 0;
        return new Vector3(place, edit.GroundAt(place.X, place.Y) + over);

        // The place on the grid nearest to the edge can be just over it.
        static float Inside(float at, float least, float most) =>
            at > most ? at - ThingRules.Grid : at < least ? at + ThingRules.Grid : at;
    }

    /// <summary>
    /// Gives some things in the map's file the places where they stand (<see cref="ThingTypes.PlaceOf"/>), which their pathing pictures
    /// lie at then too: World Editor lays those where the file has a thing.
    /// </summary>
    public static void ToGrid(TerrainEdit edit, IEnumerable<int> numbers)
    {
        var types = edit.State.Placing;
        Each(edit, numbers.Where(number => types.PlaceOf(edit.Thing(number)) != PlaceOf(edit.Thing(number))), thing =>
            thing.Position = Stood(edit, thing, types.PlaceOf(thing)));
    }

    /// <summary>Where the map's file has a thing: it can stand beside that (<see cref="ThingTypes.PlaceOf"/>).</summary>
    public static Vector2 PlaceOf(WidgetData thing) => new(thing.Position.X, thing.Position.Y);

    /// <summary>The name of the map's file that a thing is in.</summary>
    public static string FileOf(WidgetData? thing) => thing is DoodadData ? MapDoodads.FileName : MapUnits.FileName;

    /// <summary>The middle of the box around some places.</summary>
    public static Vector2 MiddleOf(IEnumerable<Vector2> places)
    {
        var (least, most) = BoxOf([.. places]);
        return (least + most) / 2f;
    }

    /// <summary>Gives a changed copy of each thing its place.</summary>
    public static void Each(TerrainEdit edit, IEnumerable<int> numbers, Action<WidgetData> change)
    {
        foreach (var number in numbers.Distinct().ToList())
        {
            var thing = Copies.Of(edit.Thing(number));
            change(thing);
            edit.Set(number, thing);
        }
    }

    /// <summary>Takes a thing out of the group that World Editor has it in.</summary>
    public static void Ungroup(WidgetData thing)
    {
        if (thing is DoodadData doodad)
        {
            doodad.GroupId = NoGroup;
        }
        else if (thing is UnitData unit)
        {
            unit.GroupId = NoGroup;
        }
    }

    /// <summary>What is thrown when a thing would stand in another.</summary>
    public static RefusedException Taken() => new(TerrainError.Taken, Texts.Get("terrain.taken"));

    private static void Raise(TerrainEdit edit, WidgetData thing, float by)
    {
        if (thing is DoodadData doodad)
        {
            doodad.Position = doodad.Position with { Z = HeightOf(edit, doodad) + by };
            doodad.State |= DoodadState.WithZ;
        }
    }

    // How far things go that are to go some way together: by whole steps of the grid when one of them keeps to it, so that they all keep
    // their places to each other.
    private static Vector2 Stepped(ThingTypes types, IEnumerable<WidgetData> things, Vector2 by) =>
        things.Any(thing => types.LieOf(thing) is { Across: > 0, Up: > 0 })
            ? new Vector2(PlacedThings.Nearest(by.X, 0), PlacedThings.Nearest(by.Y, 0))
            : by;

    // Makes a change of where things stand, and refuses it when one comes to stand on ground that is barred to it, or in something, be it
    // another one of them: those that keep to the grid do not go quite as far as the rest when they are turned.
    private static void InRoom(TerrainEdit edit, IEnumerable<int> numbers, bool overlap, Action change)
    {
        var before = numbers.Distinct().ToDictionary(number => number, edit.Thing);
        change();
        if (BarredGround.Came(edit.State, before))
        {
            throw BarredGround.Refused();
        }

        if (!overlap && Crowding.Came(edit.State, before))
        {
            throw Taken();
        }
    }

    // Turns or mirrors things about their middle. At the map's edge they all move back alike, so that they keep their places to each other.
    private static void AboutMiddle(TerrainEdit edit, IReadOnlyList<int> numbers, ThingTurn turn)
    {
        var types = edit.State.Placing;
        var things = numbers.Select(edit.Thing).ToList();
        var (from, keepsToGrid) = SquaresOf(types, things, turn.IsQuarter);
        var middle = (from.Least + from.Most) / 2f;
        var step = keepsToGrid && turn.IsQuarter
            ? HalfStep((int)(from.Most.X - from.Least.X) / ThingRules.Grid, (int)(from.Most.Y - from.Least.Y) / ThingRules.Grid)
            : 0f;
        Vector2 After(WidgetData thing)
        {
            var below = turn.IsQuarter ? BelowOf(types, thing) : Vector2.Zero;
            return middle + turn.Of(types.PlaceOf(thing) + below - middle) - below + new Vector2(step);
        }

        var room = RoomFor(edit, things.Select(types.PlaceOf));
        var box = BoxOf([.. things.Select(After)]);
        var (size, most) = (box.Most - box.Least, room.Most - room.Least);
        if (size.X > most.X || size.Y > most.Y)
        {
            throw new RefusedException(TerrainError.NoRoom, Texts.Get("terrain.noRoom"));
        }

        var back = Vector2.Max(room.Least - box.Least, Vector2.Zero) + Vector2.Min(room.Most - box.Most, Vector2.Zero);
        back = keepsToGrid ? new Vector2(Whole(back.X), Whole(back.Y)) : back;
        Each(edit, numbers, thing =>
        {
            var at = After(thing) + back;
            Tilts.Follow(thing, types, turn);
            thing.Position = Stood(edit, thing, at, down: step > 0);
        });

        // As many steps of the grid as are needed at least.
        static float Whole(float back) => MathF.CopySign(MathF.Ceiling(MathF.Abs(back) / ThingRules.Grid) * ThingRules.Grid, back);
    }

    // Whether the texture of a thing lies as before after a quarter turn, though it is not as high as it is wide: that of a building, and of
    // what has a facing of its own.
    private static bool StaysLying(ThingTypes types, WidgetData thing)
    {
        var (across, up) = types.LieOf(thing);
        return across != up && (thing is not DoodadData || types.TurningOf(thing) == Turning.Never);
    }

    // How far from its middle the point is that such a thing turns with. When it is an odd number of squares one way and an even number the
    // other, its middle would come to lie between two places of the grid, now to one side and now to the other: it would creep. Half a
    // square below there is a point that comes to one with every quarter turn.
    private static Vector2 BelowOf(ThingTypes types, WidgetData thing)
    {
        var (across, up) = types.LieOf(thing);
        return StaysLying(types, thing) && ((across / 2) - (up / 2)) % 2 != 0 ? new Vector2(0, -ThingRules.Grid / 2f) : Vector2.Zero;
    }

    // The box around all the squares of the grid that things cover with their pathing textures, or that they are in; and whether one of
    // them keeps to the grid. Without one it is the box around where they are. For a quarter turn it has to be one that turns with them: of
    // what stays lying it has as many squares up as across, around the point that this turns with.
    private static ((Vector2 Least, Vector2 Most) Box, bool KeepsToGrid) SquaresOf(
        ThingTypes types, IReadOnlyList<WidgetData> things, bool forQuarter)
    {
        var all = things.Select(thing =>
        {
            var (at, lie) = (types.PlaceOf(thing), types.LieOf(thing));
            return forQuarter && StaysLying(types, thing) ? (At: at + BelowOf(types, thing), Lie: (lie.Across, Up: lie.Across)) : (At: at, Lie: lie);
        }).ToList();
        if (all.TrueForAll(each => each.Lie.Across == 0 || each.Lie.Up == 0))
        {
            return (BoxOf([.. all.Select(each => each.At)]), false);
        }

        return (BoxOf([.. all.SelectMany(each =>
        {
            var half = new Vector2(each.Lie.Across / 2, each.Lie.Up / 2) * ThingRules.Grid / 2f;
            return new[] { Lines(each.At - half, MathF.Floor), Lines(each.At + half, MathF.Ceiling) };
        })]), true);

        // A place on a line of the grid can lie just beside it by the digits that it has.
        static Vector2 Lines(Vector2 at, Func<float, float> nearest) =>
            new Vector2(Line(at.X, nearest), Line(at.Y, nearest)) * ThingRules.Grid;
        static float Line(float at, Func<float, float> nearest) => nearest(MathF.Round(at / ThingRules.Grid, 3));
    }

    // How far to the right and up a box of so many squares of the grid goes in a quarter turn. When it is an odd number of them wider than
    // high, or higher than wide, its middle would come to lie between two places of the grid along both axes. It goes to the greater one when
    // it comes to stand upright and to the lesser when it comes to lie, so that two such turns are a half turn, and four none.
    private static float HalfStep(int across, int up) =>
        (across - up) % 2 == 0 ? 0f : across > up ? ThingRules.Grid / 2f : -ThingRules.Grid / 2f;

    // Where things at some places can go: anywhere on the map, and off it no further than they are.
    private static (Vector2 Least, Vector2 Most) RoomFor(TerrainEdit edit, IEnumerable<Vector2> places)
    {
        var terrain = edit.State.NeedGround().Terrain;
        return BoxOf([new Vector2(terrain.Left, terrain.Bottom), new Vector2(terrain.Right, terrain.Top), .. places]);
    }

    private static (Vector2 Least, Vector2 Most) BoxOf(IReadOnlyList<Vector2> places) => places.Count == 0
        ? default
        : (places.Aggregate(Vector2.Min), places.Aggregate(Vector2.Max));

    private static UnitData NewUnit(ThingKind kind, int owner)
    {
        var unit = kind == ThingKind.Unit;
        return new UnitData
        {
            Scale = Vector3.One,
            Flags = 2,
            OwnerId = kind == ThingKind.Item ? PlayerRules.NeutralPassive : owner,
            GroupId = NoGroup,
            HP = -1,
            MP = -1,
            GoldAmount = unit ? 12500 : 0,
            TargetAcquisition = unit ? -1 : 0,
            HeroLevel = unit ? 1 : 0,
            CustomPlayerColorId = -1,
            WaygateDestinationRegionId = -1,
            RandomData = new RandomUnitAny { Level = 1 },
        };
    }
}
