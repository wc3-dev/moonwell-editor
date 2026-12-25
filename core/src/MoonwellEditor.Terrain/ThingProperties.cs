namespace MoonwellEditor.Terrain;

/// <summary>A type of unit or item, and how likely it is.</summary>
/// <param name="Id">The type's id; one that stands for an item of a level (<c>YkI1</c>) is picked further. Empty for none.</param>
/// <param name="Percent">Its chance, in percent.</param>
public sealed record Chance(string Id, int Percent);

/// <summary>A set of what a thing drops: the game drops one item of each.</summary>
/// <param name="Items">The items and their chances.</param>
public sealed record DropSet(IReadOnlyList<Chance> Items);

/// <summary>An item a placed unit carries.</summary>
/// <param name="Slot">Its slot, from 0.</param>
/// <param name="Id">The item's type.</param>
public sealed record HeldItem(int Slot, string Id);

/// <summary>An ability a placed unit has another way than its type does.</summary>
/// <param name="Id">The ability's id.</param>
/// <param name="Autocast">Whether its autocast is on.</param>
/// <param name="Level">Its level, for a hero's; 0 for one the hero has not learnt.</param>
public sealed record HeldAbility(string Id, bool Autocast, int Level);

/// <summary>What a unit, building or item picked by chance is picked from.</summary>
public enum PickFrom
{
    /// <summary>All types of a level.</summary>
    Any,

    /// <summary>One of the map's random groups.</summary>
    Group,

    /// <summary>A list of its own.</summary>
    List,
}

/// <summary>What a unit, building or item picked by chance turns into when the game starts.</summary>
/// <param name="From">What it is picked from.</param>
/// <param name="Level">Of any: the level; -1 for all.</param>
/// <param name="Class">Of any, for an item: the number of its class; 8 for all. A placed one cannot have 6.</param>
/// <param name="Group">Of a group: its number.</param>
/// <param name="Position">Of a group: which of its positions, from 0.</param>
/// <param name="List">Of a list: the types and their chances.</param>
public sealed record RandomPick(PickFrom From, int Level, int Class, int Group, int Position, IReadOnlyList<Chance> List);

/// <summary>Everything World Editor's dialog for a placed thing shows.</summary>
/// <param name="Number">Its number.</param>
/// <param name="Kind">What it is.</param>
/// <param name="TypeId">Its type's id.</param>
/// <param name="Name">Its type's name.</param>
/// <param name="Ref">The name triggers use for it; null for a doodad and a start location.</param>
/// <param name="X">Where its file has it.</param>
/// <param name="Y">Where its file has it.</param>
/// <param name="Z">How high its file has it.</param>
/// <param name="Facing">Its facing, in degrees counter-clockwise from east.</param>
/// <param name="ScaleX">A doodad's or destructable's scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Variation">Its variation, from 0.</param>
/// <param name="Variations">How many variations its type has.</param>
/// <param name="Skin">The type whose looks it has.</param>
/// <param name="FixedHeight">Whether a doodad or destructable keeps its height when the ground moves.</param>
/// <param name="Life">A destructable's life, in percent.</param>
/// <param name="Owner">A unit's player, from 0; -1 for what belongs to nobody.</param>
/// <param name="Health">A unit's life in percent; -1 for its type's.</param>
/// <param name="Mana">A unit's mana; -1 for its type's.</param>
/// <param name="Gold">A gold mine's gold.</param>
/// <param name="Acquisition">How far a unit sees enemies to fight: -1 as its type, -2 as a camp, else a distance.</param>
/// <param name="Level">A hero's level.</param>
/// <param name="Strength">A hero's strength; 0 for its type's.</param>
/// <param name="Agility">A hero's agility; 0 for its type's.</param>
/// <param name="Intelligence">A hero's intelligence; 0 for its type's.</param>
/// <param name="Color">The player whose colour a unit has; -1 for its owner's.</param>
/// <param name="Waygate">The creation number of the region a waygate leads to; -1 for none.</param>
/// <param name="Items">What a unit carries.</param>
/// <param name="Abilities">The abilities a unit has another way than its type does.</param>
/// <param name="DropTable">The number of the map's item table it drops from; -1 for its own <paramref name="Drops"/>.</param>
/// <param name="Drops">What it drops, one item of each set.</param>
/// <param name="Random">What one picked by chance turns into; null for any other thing.</param>
public sealed record ThingProperties(
    int Number,
    ThingKind Kind,
    string TypeId,
    string Name,
    string? Ref,
    float X,
    float Y,
    float Z,
    float Facing,
    float ScaleX,
    float ScaleY,
    float ScaleZ,
    int Variation,
    int Variations,
    string Skin,
    bool FixedHeight,
    int Life,
    int Owner,
    int Health,
    int Mana,
    int Gold,
    float Acquisition,
    int Level,
    int Strength,
    int Agility,
    int Intelligence,
    int Color,
    int Waygate,
    IReadOnlyList<HeldItem> Items,
    IReadOnlyList<HeldAbility> Abilities,
    int DropTable,
    IReadOnlyList<DropSet> Drops,
    RandomPick? Random);

/// <summary>What to change of placed things, as <see cref="ThingProperties"/> has it; what is null stays as each has it.</summary>
/// <param name="X">Where it stands.</param>
/// <param name="Y">Where it stands.</param>
/// <param name="Z">How high a doodad or destructable stands, which it then keeps.</param>
/// <param name="Facing">Its facing, in degrees.</param>
/// <param name="ScaleX">Its scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Variation">Its variation.</param>
/// <param name="Skin">The type whose looks it has; empty for its own.</param>
/// <param name="FixedHeight">Whether it keeps its height; false puts it on the ground.</param>
/// <param name="Life">A destructable's life, in percent.</param>
/// <param name="Owner">A unit's player.</param>
/// <param name="Health">A unit's life, in percent.</param>
/// <param name="Mana">A unit's mana.</param>
/// <param name="Gold">A gold mine's gold.</param>
/// <param name="Acquisition">How far a unit sees enemies to fight.</param>
/// <param name="Level">A hero's level.</param>
/// <param name="Strength">A hero's strength.</param>
/// <param name="Agility">A hero's agility.</param>
/// <param name="Intelligence">A hero's intelligence.</param>
/// <param name="Color">The player whose colour a unit has.</param>
/// <param name="Waygate">The creation number of the region a waygate leads to.</param>
/// <param name="Items">What a unit carries.</param>
/// <param name="Abilities">The abilities a unit has another way than its type does.</param>
/// <param name="DropTable">The number of the map's item table a unit or destructable drops from, instead of its own drops.</param>
/// <param name="Drops">What a unit or destructable drops. No other thing is given any.</param>
/// <param name="Random">What one picked by chance turns into.</param>
public sealed record ThingValues(
    float? X = null,
    float? Y = null,
    float? Z = null,
    float? Facing = null,
    float? ScaleX = null,
    float? ScaleY = null,
    float? ScaleZ = null,
    int? Variation = null,
    string? Skin = null,
    bool? FixedHeight = null,
    int? Life = null,
    int? Owner = null,
    int? Health = null,
    int? Mana = null,
    int? Gold = null,
    float? Acquisition = null,
    int? Level = null,
    int? Strength = null,
    int? Agility = null,
    int? Intelligence = null,
    int? Color = null,
    int? Waygate = null,
    IReadOnlyList<HeldItem>? Items = null,
    IReadOnlyList<HeldAbility>? Abilities = null,
    int? DropTable = null,
    IReadOnlyList<DropSet>? Drops = null,
    RandomPick? Random = null);

/// <summary>A placed thing.</summary>
/// <param name="Number">Its number.</param>
public sealed record ThingArgs(int Number);

/// <summary>New properties for placed things.</summary>
/// <param name="Numbers">Their numbers.</param>
/// <param name="Values">What to change. What a thing of a kind does not have is left out for it.</param>
public sealed record SetPropertiesArgs(IReadOnlyList<int> Numbers, ThingValues Values);
