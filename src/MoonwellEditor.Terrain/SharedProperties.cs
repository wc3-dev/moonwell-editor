namespace MoonwellEditor.Terrain;

/// <summary>A value of a placed thing that can be set (<see cref="ThingValues"/>).</summary>
public enum ThingValue
{
    /// <summary>Where it stands.</summary>
    X,

    /// <summary>Where it stands.</summary>
    Y,

    /// <summary>How high it stands.</summary>
    Z,

    /// <summary>Its facing.</summary>
    Facing,

    /// <summary>Its scale along x.</summary>
    ScaleX,

    /// <summary>Its scale along y.</summary>
    ScaleY,

    /// <summary>Its scale along z.</summary>
    ScaleZ,

    /// <summary>Its variation.</summary>
    Variation,

    /// <summary>Whether it keeps its height.</summary>
    FixedHeight,

    /// <summary>A destructable's life.</summary>
    Life,

    /// <summary>Its player.</summary>
    Owner,

    /// <summary>A unit's life.</summary>
    Health,

    /// <summary>A unit's mana.</summary>
    Mana,

    /// <summary>A gold mine's gold.</summary>
    Gold,

    /// <summary>How far a unit sees enemies to fight.</summary>
    Acquisition,

    /// <summary>A hero's level.</summary>
    Level,

    /// <summary>A hero's strength.</summary>
    Strength,

    /// <summary>A hero's agility.</summary>
    Agility,

    /// <summary>A hero's intelligence.</summary>
    Intelligence,

    /// <summary>The player whose colour it has.</summary>
    Color,

    /// <summary>The region a waygate leads to.</summary>
    Waygate,

    /// <summary>What a unit carries.</summary>
    Items,

    /// <summary>The abilities a unit has another way than its type does.</summary>
    Abilities,

    /// <summary>What it drops, from a table of the map's or of its own.</summary>
    Drops,

    /// <summary>What one picked by chance turns into.</summary>
    Random,
}

/// <summary>What some placed things have in common.</summary>
/// <param name="Shown">
/// The first of them; what it does not have itself, such as a unit a scale, is of the first that has it.
/// </param>
/// <param name="Has">The values that any of them has.</param>
/// <param name="Differ">Those that are not the same for all that have them.</param>
/// <param name="OneType">Whether they are all of one type.</param>
public sealed record SharedProperties(
    ThingProperties Shown, IReadOnlyList<ThingValue> Has, IReadOnlyList<ThingValue> Differ, bool OneType)
{
    private static readonly IReadOnlyList<Kept> Values =
    [
        new(ThingValue.X, _ => true, of => of.X, (to, of) => to with { X = of.X }),
        new(ThingValue.Y, _ => true, of => of.Y, (to, of) => to with { Y = of.Y }),
        new(ThingValue.Z, IsDoodad, of => of.Z, (to, of) => to with { Z = of.Z }),
        new(ThingValue.Facing, Turns, FacingOf, (to, of) => to with { Facing = of.Facing }),
        new(ThingValue.ScaleX, IsDoodad, of => of.ScaleX, (to, of) => to with { ScaleX = of.ScaleX }),
        new(ThingValue.ScaleY, IsDoodad, of => of.ScaleY, (to, of) => to with { ScaleY = of.ScaleY }),
        new(ThingValue.ScaleZ, IsDoodad, of => of.ScaleZ, (to, of) => to with { ScaleZ = of.ScaleZ }),
        new(
            ThingValue.Variation,
            thing => IsDoodad(thing) && thing.Variations > 1,
            of => of.Variation,
            (to, of) => to with { Variation = of.Variation, Variations = of.Variations }),
        new(ThingValue.FixedHeight, IsDoodad, of => of.FixedHeight, (to, of) => to with { FixedHeight = of.FixedHeight }),
        new(ThingValue.Life, thing => thing.Kind == ThingKind.Destructable, of => of.Life, (to, of) => to with { Life = of.Life }),
        new(ThingValue.Owner, HasOwner, of => of.Owner, (to, of) => to with { Owner = of.Owner }),
        new(ThingValue.Health, IsUnit, of => of.Health, (to, of) => to with { Health = of.Health }),
        new(ThingValue.Mana, IsUnit, of => of.Mana, (to, of) => to with { Mana = of.Mana }),
        new(ThingValue.Gold, IsUnit, of => of.Gold, (to, of) => to with { Gold = of.Gold }),
        new(ThingValue.Acquisition, IsUnit, of => of.Acquisition, (to, of) => to with { Acquisition = of.Acquisition }),
        new(ThingValue.Level, IsHero, of => of.Level, (to, of) => to with { Level = of.Level }),
        new(ThingValue.Strength, IsHero, of => of.Strength, (to, of) => to with { Strength = of.Strength }),
        new(ThingValue.Agility, IsHero, of => of.Agility, (to, of) => to with { Agility = of.Agility }),
        new(ThingValue.Intelligence, IsHero, of => of.Intelligence, (to, of) => to with { Intelligence = of.Intelligence }),
        new(ThingValue.Color, IsUnit, of => of.Color, (to, of) => to with { Color = of.Color }),
        new(ThingValue.Waygate, IsUnit, of => of.Waygate, (to, of) => to with { Waygate = of.Waygate }),
        new(ThingValue.Items, IsUnit, of => Text(of.Items), (to, of) => to with { Items = of.Items }),
        new(ThingValue.Abilities, IsUnit, of => Text(of.Abilities), (to, of) => to with { Abilities = of.Abilities }),
        new(ThingValue.Drops, CanDrop, DropsOf, (to, of) => to with { DropTable = of.DropTable, Drops = of.Drops }),
        new(ThingValue.Random, thing => thing.Random != null, RandomOf, (to, of) => to with { Random = of.Random }),
    ];

    /// <summary>What some things have in common; there is at least one.</summary>
    internal static SharedProperties Of(IReadOnlyList<ThingProperties> things)
    {
        var shown = things[0];
        List<ThingValue> has = [];
        List<ThingValue> differ = [];
        foreach (var value in Values)
        {
            object? first = null;
            foreach (var thing in things.Where(value.Has))
            {
                if (first == null)
                {
                    first = value.Read(thing);
                    has.Add(value.Value);
                    shown = value.Put(shown, thing);
                }
                else if (!first.Equals(value.Read(thing)))
                {
                    differ.Add(value.Value);
                    break;
                }
            }
        }

        return new SharedProperties(
            shown, has, differ, things.All(thing => thing.Kind == shown.Kind && thing.TypeId == shown.TypeId));
    }

    private static bool IsDoodad(ThingProperties thing) => thing.Kind is ThingKind.Doodad or ThingKind.Destructable;

    // One picked by chance has no life, items or abilities of its own.
    private static bool IsUnit(ThingProperties thing) => thing is { Kind: ThingKind.Unit, Random: null };

    // The game takes a unit whose id starts with a capital for a hero.
    private static bool IsHero(ThingProperties thing) => IsUnit(thing) && thing.TypeId.Length > 0 && char.IsAsciiLetterUpper(thing.TypeId[0]);

    private static bool Turns(ThingProperties thing) => thing.Kind != ThingKind.StartLocation;

    // One turned by an edit and one that was placed so are a little apart. 360 degrees is 0.
    private static object FacingOf(ThingProperties thing) => MathF.Round(thing.Facing, 2) % 360f;

    private static bool HasOwner(ThingProperties thing) => thing.Kind is ThingKind.Unit or ThingKind.StartLocation;

    private static bool CanDrop(ThingProperties thing) => thing.Kind is ThingKind.Unit or ThingKind.Destructable;

    // Two lists are the same when what they hold is, so what is compared is their text.
    private static string DropsOf(ThingProperties thing) =>
        $"{thing.DropTable}\n{Text(thing.Drops.Select(set => $"{set.Items.Count}\n{Text(set.Items)}"))}";

    private static string RandomOf(ThingProperties thing) =>
        $"{thing.Kind} {thing.Random! with { List = [] }}\n{Text(thing.Random.List)}";

    private static string Text<T>(IEnumerable<T> all) => string.Join('\n', all);

    /// <summary>A value: which things have it, what it is for one of them, and how one takes it from another.</summary>
    private sealed record Kept(
        ThingValue Value,
        Func<ThingProperties, bool> Has,
        Func<ThingProperties, object> Read,
        Func<ThingProperties, ThingProperties, ThingProperties> Put);
}
