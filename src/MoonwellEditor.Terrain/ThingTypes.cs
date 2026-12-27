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

    // By the type; for a doodad or destructable the skin too, and whether it has the state's first flag; for others what they are.
    private readonly Dictionary<(int Type, int Skin, bool Marked, ThingKind? Kind), Keeping> _kept = [];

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

    /// <summary>What its type keeps a thing to; null when it stands anywhere, any way and as large as its file says.</summary>
    public TypeLimits? LimitsOf(WidgetData thing) => KeepingOf(thing).Limits is var limits && limits == Free ? null : limits;

    /// <summary>How a doodad or destructable turns, by its type.</summary>
    public Turning TurningOf(DoodadData thing) => KeepingOf(thing).Limits.Turns;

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
        // A texture lies turned a quarter at 0 and 180 degrees, but for a building's, which never turns.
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
            ? (thing.TypeId, 0, false, KindOf(thing))
            : (thing.TypeId, doodad.SkinId, doodad.State.HasFlag(DoodadState.NonSolidVisible), (ThingKind?)null);
        if (_kept.TryGetValue(key, out var keeping))
        {
            return keeping;
        }

        var footprint = FootprintOf(KindOf(thing), thing.TypeId.ToRawcode());
        var facing = doodad == null ? null : looks.FixedFacingOf(doodad);
        var turns = facing != null ? Turning.Never : doodad != null && footprint is { Even: false } ? Turning.Quarters : Turning.Freely;
        var limits = new TypeLimits(footprint?.Width ?? 0, footprint?.Height ?? 0, turns, doodad == null ? null : ScalesOf(doodad));
        return _kept[key] = new Keeping(limits, facing);
    }

    // What the game makes of a doodad's scale, or of that of a destructable which it makes like one: the file's kept between the type's least
    // and most, times its default scale in the mode. Null for any other destructable, whose scale is the file's (measured in 3.0.1).
    private ScaleLimits? ScalesOf(DoodadData thing)
    {
        if (!IsPlain(thing))
        {
            return null;
        }

        var kind = KindOf(thing).ObjectKind();
        var look = (thing.SkinId == 0 ? null : looks.Find(kind, thing.SkinId.ToRawcode())) ?? looks.Find(kind, thing.TypeId.ToRawcode());
        var prefix = kind == ObjectKind.Destructable ? "b" : "d";
        return new ScaleLimits(
            look?.Number(prefix + "mis", 0f) ?? 0f,
            look?.Number(prefix + "mas", float.MaxValue) ?? float.MaxValue,
            look?.Number(prefix + "des", 1f) ?? 1f,
            look?.Number(prefix + "des", 1f, mode: GraphicsMode.Sd) ?? 1f);
    }

    // What a type keeps its things to, and the facing that it has of its own.
    private sealed record Keeping(TypeLimits Limits, float? Facing);
}
