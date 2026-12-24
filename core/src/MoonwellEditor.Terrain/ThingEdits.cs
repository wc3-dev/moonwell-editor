using System.Numerics;
using MoonwellEditor.Files.Game;
using War3Net.Build.Common;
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
/// <param name="Spots">Where they go. A player has one start location, so that one moves to the first.</param>
public sealed record PlaceArgs(ThingKind Kind, string TypeId, int Owner, IReadOnlyList<PlaceSpot> Spots);

/// <summary>Placed things.</summary>
/// <param name="Numbers">Their numbers.</param>
public sealed record ThingsArgs(IReadOnlyList<int> Numbers);

/// <summary>Where a thing goes.</summary>
/// <param name="Number">Its number.</param>
/// <param name="X">Where it goes.</param>
/// <param name="Y">Where it goes.</param>
public sealed record ThingSpot(int Number, float X, float Y);

/// <summary>Things to move.</summary>
/// <param name="Things">Each with its new place.</param>
public sealed record MoveArgs(IReadOnlyList<ThingSpot> Things);

/// <summary>Things to turn.</summary>
/// <param name="Numbers">Their numbers.</param>
/// <param name="Degrees">How far, counter-clockwise.</param>
/// <param name="Together">Whether they turn about their middle, else each where it stands.</param>
public sealed record TurnArgs(IReadOnlyList<int> Numbers, float Degrees, bool Together);

/// <summary>Things to turn or mirror about their middle.</summary>
/// <param name="Numbers">Their numbers.</param>
/// <param name="How">How.</param>
public sealed record ArrangeArgs(IReadOnlyList<int> Numbers, Arrangement How);

/// <summary>Doodads and destructables to give another size.</summary>
/// <param name="Numbers">Their numbers; units and items among them are left as they are.</param>
/// <param name="Times">What each scale is multiplied by.</param>
public sealed record ResizeArgs(IReadOnlyList<int> Numbers, float Times);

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

/// <summary>A type to put in the place of another.</summary>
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

    // What a file says of a thing that is in no group.
    private const uint NoGroup = uint.MaxValue;

    /// <summary>Places things, and gives their numbers.</summary>
    public static IReadOnlyList<int> Place(TerrainEdit edit, PlaceArgs args)
    {
        var state = edit.State;
        var types = state.Placing;
        types.Need(args.Kind, args.TypeId);
        if (args.Kind == ThingKind.StartLocation && args.Spots.Count > 0
            && state.StartOf(args.Owner) is { } start)
        {
            Move(edit, [new ThingSpot(start, args.Spots[0].X, args.Spots[0].Y)]);
            return [start];
        }

        var creation = state.NextCreation(args.Kind is ThingKind.Doodad or ThingKind.Destructable);
        return
        [
            .. args.Spots.Take(args.Kind == ThingKind.StartLocation ? 1 : args.Spots.Count).Select((spot, at) =>
            {
                var thing = New(args.Kind, args.TypeId, args.Owner, spot, types);
                thing.CreationNumber = creation + at;
                thing.Position = Stood(edit, thing, new Vector2(spot.X, spot.Y));
                return edit.Add(thing);
            }),
        ];
    }

    /// <summary>A new thing, which has yet to get its creation number and its place on the ground.</summary>
    public static WidgetData New(ThingKind kind, string typeId, int owner, PlaceSpot spot, ThingTypes types)
    {
        WidgetData thing = kind is ThingKind.Doodad or ThingKind.Destructable
            ? new DoodadData
            {
                Variation = spot.Variation ?? Random.Shared.Next(types.VariationsOf(kind, typeId)),
                Scale = Sized(new Vector3(spot.ScaleX, spot.ScaleY, spot.ScaleZ)),
                State = DoodadState.Normal,
                Life = kind == ThingKind.Destructable ? (byte)100 : byte.MaxValue,
                GroupId = NoGroup,
                Unk1 = -1, // as World Editor writes it for every doodad of the install's maps; what it stands for is not known
            }
            : NewUnit(kind, owner);
        thing.TypeId = thing.SkinId = typeId.FromRawcode();
        thing.Rotation = Arrangements.Turned(spot.Facing * Degree);
        thing.MapItemTableId = -1;
        return thing;
    }

    /// <summary>Moves things, each to its place on the ground there; one whose height is fixed keeps it over the ground.</summary>
    public static void Move(TerrainEdit edit, IReadOnlyList<ThingSpot> things)
    {
        foreach (var (number, x, y) in things)
        {
            Each(edit, [number], thing => thing.Position = Stood(edit, thing, new Vector2(x, y)));
        }
    }

    /// <summary>Turns things, each where it stands or all about their middle.</summary>
    public static void Turn(TerrainEdit edit, TurnArgs args)
    {
        var middle = MiddleOf(args.Numbers.Select(edit.Thing));
        var by = Matrix3x2.CreateRotation(args.Degrees * Degree, middle);
        Each(edit, args.Numbers, thing =>
        {
            thing.Rotation = Arrangements.Turned(thing.Rotation + (args.Degrees * Degree));
            if (args.Together)
            {
                thing.Position = Stood(edit, thing, Vector2.Transform(PlaceOf(thing), by));
            }
        });
    }

    /// <summary>Turns things a quarter or mirrors them, about their middle.</summary>
    public static void Arrange(TerrainEdit edit, ArrangeArgs args)
    {
        var middle = MiddleOf(args.Numbers.Select(edit.Thing));
        Each(edit, args.Numbers, thing =>
        {
            thing.Rotation = Arrangements.Of(thing.Rotation, args.How);
            thing.Position = Stood(edit, thing, middle + Arrangements.Of(PlaceOf(thing) - middle, args.How));
        });
    }

    /// <summary>Gives doodads and destructables another size.</summary>
    public static void Resize(TerrainEdit edit, ResizeArgs args) =>
        Each(edit, args.Numbers.Where(number => edit.Thing(number) is DoodadData), thing => thing.Scale = Sized(thing.Scale * args.Times));

    /// <summary>Moves doodads and destructables up or down, and fixes their height there.</summary>
    public static void Lift(TerrainEdit edit, LiftArgs args) => Each(edit, args.Numbers, thing =>
    {
        if (thing is DoodadData doodad)
        {
            doodad.Position += new Vector3(0, 0, args.By);
            doodad.State |= DoodadState.WithZ;
        }
    });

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
            unit.OwnerId = args.Owner;
        }
    });

    /// <summary>Whether a unit can be given to a player.</summary>
    public static bool MayOwn(TerrainEdit edit, UnitData unit, int player) => edit.State.Placing.KindOf(unit) switch
    {
        ThingKind.Item => false,
        ThingKind.StartLocation => player < PlayerRules.NeutralHostile && edit.State.StartOf(player) == null,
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
    /// Puts a type in the place of another, with its own skin where the old one had its own. Gives how many things changed.
    /// </summary>
    public static int Replace(TerrainEdit edit, ReplaceThingsArgs args)
    {
        var types = edit.State.Placing;
        types.Need(args.Kind, args.To);
        var doodads = args.Kind is ThingKind.Doodad or ThingKind.Destructable;
        var (from, to) = (args.From.FromRawcode(), args.To.FromRawcode());
        var numbers = (args.Numbers ?? [.. edit.State.Things.All.Keys]).Where(number =>
            from != to && edit.Thing(number) is var thing && thing is DoodadData == doodads
            && (thing.TypeId == from || (args.Swap && thing.TypeId == to))).ToList();
        Each(edit, numbers, thing =>
        {
            var type = thing.TypeId == from ? to : from;
            var count = types.VariationsOf(args.Kind, type.ToRawcode());
            thing.SkinId = thing.SkinId == thing.TypeId || thing.SkinId == 0 ? type : thing.SkinId;
            thing.TypeId = type;
            thing.Variation = doodads && (args.Vary || thing.Variation >= count) ? Random.Shared.Next(count) : thing.Variation;
        });
        return numbers.Count;
    }

    /// <summary>Where a thing stands when it is put at a point, by its type and the way it faces.</summary>
    public static Vector3 Stood(TerrainEdit edit, WidgetData thing, Vector2 at)
    {
        var types = edit.State.Placing;
        var (x, y) = types.Snapped(types.KindOf(thing), thing.TypeId.ToRawcode(), at.X, at.Y, thing.Rotation);
        var over = thing.IsFixed() ? thing.Position.Z - edit.GroundAt(thing.Position.X, thing.Position.Y) : 0;
        return new Vector3(x, y, edit.GroundAt(x, y) + over);
    }

    /// <summary>The middle of the box around things.</summary>
    public static Vector2 MiddleOf(IEnumerable<WidgetData> things)
    {
        var places = things.Select(PlaceOf).ToList();
        return places.Count == 0
            ? Vector2.Zero
            : (places.Aggregate(Vector2.Min) + places.Aggregate(Vector2.Max)) / 2f;
    }

    /// <summary>A scale within what a doodad or destructable can have.</summary>
    public static Vector3 Sized(Vector3 scale) =>
        Vector3.Clamp(scale, new Vector3(ThingRules.LeastScale), new Vector3(ThingRules.MostScale));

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

    private static Vector2 PlaceOf(WidgetData thing) => new(thing.Position.X, thing.Position.Y);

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
