using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// What placing a thing, and drawing it where it stands, needs to know of its type. That is looked up once, so one of these holds as long
/// as the looks do.
/// </summary>
internal sealed class ThingTypes(TypeLooks looks)
{
    private static readonly TypeLimits Free = new(0, 0, Turning.Freely, null);

    // Blight Growth, small and large.
    private static readonly string[] GrowBlight = ["Abgs", "Abgl"];

    // By the type and the skin; for a doodad or destructable whether it has the state's first flag too, for others what they are, and of a
    // unit whether it is uprooted.
    private readonly Dictionary<(int Type, int Skin, bool Marked, ThingKind? Kind), Keeping> _kept = [];

    /// <summary>Which values of its units and items count in the game.</summary>
    public PlacedRules Rules { get; } = new(
        (id, field) => looks.Find(field[0] == 'i' ? ObjectKind.Item : ObjectKind.Unit, id)?.Scripted(field),
        ability => looks.Objects.BaseOf(ObjectKind.Ability, ability));

    /// <summary>What a placed thing is. One of a type that neither the map nor the game has counts as a doodad.</summary>
    public ThingKind KindOf(WidgetData thing) => thing switch
    {
        DoodadData => looks.Find(ObjectKind.Destructable, thing.TypeId.ToRawcode()) != null
            ? ThingKind.Destructable
            : ThingKind.Doodad,
        _ when thing.IsStart() => ThingKind.StartLocation,
        UnitData unit when unit.IsItem() => ThingKind.Item,
        _ => ThingKind.Unit,
    };

    /// <summary>The name of a placed thing in the script; null for a doodad or a start location, which have none.</summary>
    public string? ScriptNameOf(WidgetData thing)
    {
        var id = thing.TypeId.ToRawcode();
        return KindOf(thing) switch
        {
            ThingKind.Unit => TriggerNames.Unit(id, thing.CreationNumber),
            ThingKind.Item => TriggerNames.Item(id, thing.CreationNumber),
            ThingKind.Destructable => TriggerNames.Destructable(id, thing.CreationNumber),
            _ => null,
        };
    }

    /// <summary>Whether a thing is of a type of doodad that the map or the game has.</summary>
    public bool IsDoodad(WidgetData thing) =>
        KindOf(thing) == ThingKind.Doodad && looks.Find(ObjectKind.Doodad, thing.TypeId.ToRawcode()) != null;

    /// <summary>A type's look; null for one that stands for another picked by chance, and for a start location.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>: there is no such type.</exception>
    public TypeLook? Need(ThingKind kind, string id)
    {
        if (looks.Find(kind.ObjectKind(), id) is { } look)
        {
            return look;
        }

        var byChance = kind switch
        {
            ThingKind.Unit => id == ThingRules.RandomUnit || id == ThingRules.RandomBuilding,
            ThingKind.Item => id == ThingRules.RandomItem,
            ThingKind.StartLocation => id == ThingRules.StartLocation,
            _ => false,
        };
        return byChance ? null : throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noType", ("id", id)));
    }

    /// <summary>
    /// How many variations a type has, at least one and at most what an object can be given
    /// (<see cref="ObjectRules.MostLevels"/>).
    /// </summary>
    public int VariationsOf(ThingKind kind, string id) => kind is ThingKind.Doodad or ThingKind.Destructable
        ? Math.Clamp((int)(looks.Find(kind.ObjectKind(), id)?.Number(kind == ThingKind.Doodad ? "dvar" : "bvar", 1f) ?? 1f), 1, ObjectRules.MostLevels)
        : 1;

    /// <summary>
    /// How many levels an ability has, at least one. For one that neither the map nor the game has, the most there can be
    /// (<see cref="ObjectRules.MostLevels"/>).
    /// </summary>
    public int LevelsOf(string ability) => looks.Find(ObjectKind.Ability, ability) is { } look
        ? Math.Clamp((int)look.Number("alev", 1f), 1, ObjectRules.MostLevels)
        : ObjectRules.MostLevels;

    /// <summary>
    /// The pathing texture that a type's things keep to the grid by, and take up room with; null for a type that World Editor lets stand
    /// anywhere, as it does with units that walk, whatever texture their type names. A building picked by chance has World Editor's own
    /// (<c>UI\WorldEditData.txt</c>, RandomBuildingPathingTexture).
    /// </summary>
    public Footprint? FootprintOf(ThingKind kind, string id)
    {
        var look = looks.Find(kind.ObjectKind(), id);
        return kind switch
        {
            ThingKind.Unit when look?.Text("ubdg") == "1" => looks.FootprintOf(look, "upat"),
            ThingKind.Unit when look == null && id == ThingRules.RandomBuilding => looks.FootprintAt(@"PathTextures\12x12Simple.tga"),
            ThingKind.Destructable => looks.FootprintOf(look, "bptx"),
            ThingKind.Doodad => looks.FootprintOf(look, "dptx"),
            _ => null,
        };
    }

    /// <summary>The cells of 32 of that texture, along x and y where it lies unturned; 0 for none.</summary>
    public (int Across, int Up) CellsOf(ThingKind kind, string id) =>
        FootprintOf(kind, id) is { } footprint ? (footprint.Width, footprint.Height) : (0, 0);

    /// <summary>
    /// What its type keeps a thing to; null when it stands upright on the ground anywhere, any way and as large as its file says.
    /// </summary>
    public TypeLimits? LimitsOf(WidgetData thing)
    {
        var limits = KeepingOf(thing).Limits;
        limits = thing.IsFixed() && limits.Floats != Floating.Never ? limits with { Floats = Floating.Never } : limits;
        return limits == Free ? null : limits;
    }

    /// <summary>
    /// How far from a building the ground gets blight when it is put on the map, as in World Editor (tried in 3.0.1, 2026-12-30); 0 for none.
    /// That is the area of its ability to grow blight. An ability made from one of the game's two does nothing there, nor does one that a
    /// unit has which is no building.
    /// </summary>
    public float BlightAround(WidgetData thing) =>
        KindOf(thing) == ThingKind.Unit && looks.Find(ObjectKind.Unit, thing.TypeId.ToRawcode()) is { } look && look.Text("ubdg") == "1"
            ? (look.Text("uabi") ?? "").Split(',', StringSplitOptions.TrimEntries).Intersect(GrowBlight)
                .Max(ability => (float?)looks.Find(ObjectKind.Ability, ability)?.Number("aare", 0f, level: 1)) ?? 0f
            : 0f;

    /// <summary>How a thing turns, by what it is and by its type.</summary>
    public Turning TurningOf(WidgetData thing) => KeepingOf(thing).Limits.Turns;

    /// <summary>
    /// The values that a thing has, by what it is and by its type. What its file says of any other counts for nothing in the game.
    /// </summary>
    public IReadOnlySet<ThingValue> ValuesOf(WidgetData thing) => KeepingOf(thing).Values;

    /// <summary>
    /// The scale that a doodad or destructable gets which is asked to have one along an axis: one within its type's limits and within what
    /// this editor gives.
    /// </summary>
    public float Sized(DoodadData thing, float asked)
    {
        var (least, most) = SizesOf(KeepingOf(thing).Limits.Scales);
        return Math.Clamp(asked, least, most);
    }

    /// <summary>
    /// The scale that a doodad or destructable gets which is to be so many times as large as it is drawn, along an axis. One that another
    /// program has made larger or smaller than this editor would grows or shrinks no further, and one that is mirrored stays so.
    /// </summary>
    public float Resized(DoodadData thing, float scale, float times)
    {
        if (times == 1f)
        {
            return scale;
        }

        var limits = KeepingOf(thing).Limits.Scales;
        var now = limits?.Counted(scale) ?? scale;
        var (size, (least, most)) = (MathF.Abs(now), SizesOf(limits));
        return MathF.CopySign(Math.Clamp(size * times, MathF.Min(least, size), MathF.Max(most, size)), now);
    }

    /// <summary>
    /// The way a doodad or destructable faces that is asked to face a way, in radians: its type's own where it has one, and a quarter
    /// turn where its type's pathing texture is another when it is turned.
    /// </summary>
    public float Faced(DoodadData thing) => KeepingOf(thing) is var keeping && keeping.Facing is { } facing ? facing
        : keeping.Limits.Turns == Turning.Quarters ? PictureLie.QuartersOf(thing.Rotation) * (MathF.PI / 2f)
        : thing.Rotation;

    /// <summary>
    /// Where a thing stands in the game, and which way it faces, whatever its file says. That goes by its pathing texture; without one both
    /// are the file's.
    /// </summary>
    public (float X, float Y, float Facing) StandOf(WidgetData thing)
    {
        var (x, y) = (thing.Position.X, thing.Position.Y);
        var facing = thing is DoodadData turned ? Faced(turned) : thing.Rotation;
        var (across, up) = LieOf(thing);
        return across == 0 || up == 0 ? (x, y, facing)
            : thing is DoodadData doodad && IsPlain(doodad) ? (PlacedThings.Nearest(x, across), PlacedThings.Nearest(y, up), facing)
            : (PlacedThings.OnGrid(x, across), PlacedThings.OnGrid(y, up), facing);
    }

    /// <summary>Where a thing stands in the game.</summary>
    public Vector2 PlaceOf(WidgetData thing)
    {
        var (x, y, _) = StandOf(thing);
        return new Vector2(x, y);
    }

    /// <summary>The cells that a thing keeps to the grid by, along x and y as its texture lies; 0 for one that stands anywhere.</summary>
    public (int Across, int Up) LieOf(WidgetData thing)
    {
        // A texture lies turned a quarter at 0 and 180 degrees, but for a building's, which never turns, whichever way that faces.
        var limits = KeepingOf(thing).Limits;
        return thing is DoodadData doodad && PictureLie.QuartersOf(Faced(doodad)) % 2 == 0
            ? (limits.CellsY, limits.CellsX)
            : (limits.CellsX, limits.CellsY);
    }

    /// <summary>
    /// Where World Editor puts a thing asked to a point: a type with a pathing texture on the 64 grid, its middle 32 off it along
    /// an axis with an odd number of 64s. In the middle between two places it goes to the greater one. All of these are places the
    /// game leaves it at.
    /// </summary>
    /// <param name="thing">The thing, which its type and the way it faces matter of.</param>
    /// <param name="at">The point.</param>
    /// <param name="down">Whether it goes to the lesser of two places instead.</param>
    public Vector2 Snapped(WidgetData thing, Vector2 at, bool down = false)
    {
        var (across, up) = LieOf(thing);
        return across == 0 || up == 0 ? at : new Vector2(Near(at.X, across), Near(at.Y, up));

        // What was turned to the middle between two places can be beside it by the digits that it has.
        float Near(float point, int cells) => PlacedThings.Nearest(MathF.Round(point, 1), cells, down);
    }

    // Whether the game makes a thing like a doodad: it does so with a destructable that has the state's first flag, as those outside the
    // playable area have.
    private bool IsPlain(DoodadData thing) =>
        KindOf(thing) == ThingKind.Doodad || thing.State.HasFlag(DoodadState.NonSolidVisible);

    // The least and the most scale that this editor gives, within a type's own.
    private static (float Least, float Most) SizesOf(ScaleLimits? limits) => limits == null
        ? (ThingRules.LeastScale, ThingRules.MostScale)
        : (limits.Counted(ThingRules.LeastScale), limits.Counted(ThingRules.MostScale));

    private Keeping KeepingOf(WidgetData thing)
    {
        var doodad = thing as DoodadData;
        var key = doodad == null
            ? (thing.TypeId, thing.SkinId, IsUprooted(thing), KindOf(thing))
            : (thing.TypeId, doodad.SkinId, doodad.State.HasFlag(DoodadState.NonSolidVisible), (ThingKind?)null);
        if (_kept.TryGetValue(key, out var keeping))
        {
            return keeping;
        }

        // The game makes an item without a facing, and of a start location only its place counts. A building turns, though World Editor does
        // not turn one (mdlsvensson, 2027-01-01).
        var kind = KindOf(thing);
        var footprint = FootprintOf(kind, thing.TypeId.ToRawcode());
        var facing = doodad == null ? null : looks.FixedFacingOf(doodad);
        var turns = facing != null || kind is ThingKind.Item or ThingKind.StartLocation ? Turning.Never
            : doodad != null && footprint is { Even: false } ? Turning.Quarters
            : Turning.Freely;
        var limits = new TypeLimits(
            footprint?.Width ?? 0, footprint?.Height ?? 0, turns, doodad == null ? null : ScalesOf(doodad), FloatingOf(thing), FootingOf(thing),
            BarsOf(thing));
        return _kept[key] = new Keeping(limits, facing, Counting(thing, kind, turns).ToHashSet());
    }

    private IEnumerable<ThingValue> Counting(WidgetData thing, ThingKind kind, Turning turns)
    {
        var id = thing.TypeId.ToRawcode();
        var byChance = kind is ThingKind.Unit or ThingKind.Item && PlacedThings.RandomName(id) != null;
        return
        [
            ThingValue.X, ThingValue.Y,
            .. When(turns != Turning.Never, ThingValue.Facing),
            .. When(
                kind is ThingKind.Doodad or ThingKind.Destructable,
                ThingValue.Z, ThingValue.FixedHeight, ThingValue.ScaleX, ThingValue.ScaleY, ThingValue.ScaleZ),
            .. When(VariationsOf(kind, id) > 1, ThingValue.Variation),
            .. When(kind == ThingKind.Destructable, ThingValue.Life),
            .. When(kind is ThingKind.Unit or ThingKind.StartLocation, ThingValue.Owner),
            .. When(kind is ThingKind.Unit or ThingKind.Destructable, ThingValue.Drops),
            .. When(byChance, ThingValue.Random),
            .. kind == ThingKind.Unit && !byChance ? CountingOfUnit((UnitData)thing, id) : [],
        ];
    }

    // One picked by chance has none of these. The game takes a unit whose id starts with a capital for a hero.
    private IEnumerable<ThingValue> CountingOfUnit(UnitData unit, string id) =>
    [
        ThingValue.Health, ThingValue.Mana, ThingValue.Acquisition, ThingValue.Items, ThingValue.Abilities,
        .. When(id is [>= 'A' and <= 'Z', ..], ThingValue.Level, ThingValue.Strength, ThingValue.Agility, ThingValue.Intelligence),
        .. When(Rules.HasGold(unit), ThingValue.Gold),
        .. When(Rules.TakesColor(unit), ThingValue.Color),
        .. When(Rules.IsWaygate(unit), ThingValue.Waygate),
    ];

    private static ThingValue[] When(bool has, params ThingValue[] values) => has ? values : [];

    // What hovers, floats or flies does so over the water where there is some, and what both walks and swims, as a naga, where only ships
    // go, however deep it is there (seen in 3.0.1).
    private Floating FloatingOf(WidgetData thing) => KindOf(thing) switch
    {
        ThingKind.Unit => looks.Find(ObjectKind.Unit, thing.TypeId.ToRawcode())?.Text("umvt") switch
        {
            "hover" or "float" or "fly" => Floating.Always,
            "amph" => Floating.WhereShipsGo,
            _ => Floating.Never,
        },
        ThingKind.Doodad when SkinOf(thing, ObjectKind.Doodad)?.Number("dflt", 0f) == 1f => Floating.Always,
        _ => Floating.Never,
    };

    // Of the 16,199 in the 466 maps of the install that are not uprooted all but three face the way that World Editor gives a new unit, and
    // the uprooted ones any way (3.0.1, counted 2026-12-30).
    private bool IsRootedBuilding(WidgetData thing)
    {
        var id = thing.TypeId.ToRawcode();
        return KindOf(thing) == ThingKind.Unit && !IsUprooted(thing)
            && (looks.Find(ObjectKind.Unit, id)?.Text("ubdg") == "1" || id == ThingRules.RandomBuilding);
    }

    private static bool IsUprooted(WidgetData thing) => thing is UnitData unit && UnitOwner.IsUprooted(unit);

    // The ground that World Editor does not put a thing on (tried in 3.0.1, 2026-12-30). A start location goes anywhere, and so does a
    // building picked by chance, but not in the boundary.
    private int BarsOf(WidgetData thing)
    {
        var kind = KindOf(thing);
        if (kind is ThingKind.Item or ThingKind.StartLocation)
        {
            return kind == ThingKind.Item ? PathingRules.NotWalkable : 0;
        }

        var id = thing.TypeId.ToRawcode();
        return (kind, looks.Find(kind.ObjectKind(), id)) switch
        {
            (ThingKind.Unit, null) => id == ThingRules.RandomUnit ? PathingRules.NotWalkable
                : id == ThingRules.RandomBuilding ? PathingRules.NotFlyable
                : 0,
            (ThingKind.Unit, { } look) => IsRootedBuilding(thing) ? BarsOfBuilding(look) : BarsOfUnit(look),
            (ThingKind.Destructable, { } look) => BarsBy(look, "bonc", "bonw"),
            (_, { } look) => BarsBy(look, "donc", "donw"),
            _ => 0,
        };
    }

    // One that hovers, or does not move at all, stands only where one walks.
    private static int BarsOfUnit(TypeLook look) => look.Text("umvt") switch
    {
        "fly" => PathingRules.NotFlyable,
        "float" => PathingRules.NotFloatable,
        "amph" => PathingRules.NotSwimmable,
        _ => PathingRules.NotWalkable,
    };

    // A building goes by what prevents its placement, and anywhere without that but in the boundary, the one ground that nothing flies over.
    // That it needs blight counts for nothing here.
    private static int BarsOfBuilding(TypeLook look) =>
        (look.Text("upap") ?? "").Split(',', StringSplitOptions.TrimEntries).Aggregate(
            PathingRules.NotFlyable | (look.Text("umvt") == "float" ? PathingRules.NotFloatable : 0),
            (bars, prevents) => bars | prevents switch
            {
                "unwalkable" => PathingRules.NotWalkable,
                "unflyable" => PathingRules.NotFlyable,
                "unbuildable" => PathingRules.NotBuildable,
                "blighted" => PathingRules.Blighted,
                "unfloat" => PathingRules.NotFloatable,
                "unamph" => PathingRules.NotSwimmable,
                _ => 0,
            });

    // Whether a doodad or destructable can be placed on cliffs and on water.
    private static int BarsBy(TypeLook look, string onCliffs, string onWater) =>
        (look.Number(onCliffs, 1f) == 0f ? PathingRules.Cliff : 0) | (look.Number(onWater, 1f) == 0f ? PathingRules.Water : 0);

    // A unit leans with the ground around it, but no further than its type does (seen in 3.0.1). One that samples the ground at four points,
    // as buildings do, stands on the highest of them (measured in 3.0.1).
    private Footing? FootingOf(WidgetData thing)
    {
        const float Points = 4f;
        if (KindOf(thing) != ThingKind.Unit || SkinOf(thing, ObjectKind.Unit) is not { } look)
        {
            return null;
        }

        var highest = look.Number("uept", 0f) >= Points;
        var (pitch, roll) = (MathF.Max(look.Number("umxp", 0f), 0f), MathF.Max(look.Number("umxr", 0f), 0f));
        return highest || pitch > 0 || roll > 0
            ? new Footing(look.Number("uerd", 0f), highest, pitch * ThingEdits.Degree, roll * ThingEdits.Degree)
            : null;
    }

    // What a thing looks like: its skin, which can be another type, else its type.
    private TypeLook? SkinOf(WidgetData thing, ObjectKind kind) =>
        (thing.SkinId == 0 ? null : looks.Find(kind, thing.SkinId.ToRawcode())) ?? looks.Find(kind, thing.TypeId.ToRawcode());

    // What the game makes of a doodad's scale, or of that of a destructable which it makes like one: the file's kept between the type's least
    // and most, times its default scale in the mode. Null for any other destructable, whose scale is the file's (measured in 3.0.1).
    private ScaleLimits? ScalesOf(DoodadData thing)
    {
        if (!IsPlain(thing))
        {
            return null;
        }

        var kind = KindOf(thing).ObjectKind();
        var look = SkinOf(thing, kind);
        var prefix = kind == ObjectKind.Destructable ? "b" : "d";
        return new ScaleLimits(
            look?.Number(prefix + "mis", 0f) ?? 0f,
            look?.Number(prefix + "mas", float.MaxValue) ?? float.MaxValue,
            look?.Number(prefix + "des", 1f) ?? 1f,
            look?.Number(prefix + "des", 1f, mode: GraphicsMode.Sd) ?? 1f);
    }

    // What a type keeps its things to, the facing that it has of its own, and the values that its things have.
    private sealed record Keeping(TypeLimits Limits, float? Facing, IReadOnlySet<ThingValue> Values);
}
