namespace MoonwellEditor.Files.Game;

/// <summary>The kind of value a field holds.</summary>
public enum FieldType
{
    /// <summary>A whole number.</summary>
    Int,

    /// <summary>A number with decimals.</summary>
    Float,

    /// <summary>Yes or no, written 1 and 0.</summary>
    Bool,

    /// <summary>Text.</summary>
    String,

    /// <summary>A list of objects' ids, split by commas.</summary>
    ObjectList,

    /// <summary>One object's id.</summary>
    ObjectRef,

    /// <summary>One of a list's values, or several of them.</summary>
    Choice,
}

/// <summary>How an object file stores a field's value.</summary>
public enum FieldStore
{
    /// <summary>A whole number.</summary>
    Int,

    /// <summary>A number.</summary>
    Real,

    /// <summary>A number the game keeps between 0 and 1, or above 0.</summary>
    Unreal,

    /// <summary>Text.</summary>
    String,
}

/// <summary>What an object list or reference holds.</summary>
public enum ListOf
{
    /// <summary>Abilities.</summary>
    Ability,

    /// <summary>Units.</summary>
    Unit,

    /// <summary>Items.</summary>
    Item,

    /// <summary>Upgrades.</summary>
    Upgrade,

    /// <summary>Buffs and effects.</summary>
    Buff,

    /// <summary>Units and upgrades together (a requirement list).</summary>
    Object,
}

/// <summary>What game file a field names.</summary>
public enum AssetKind
{
    /// <summary>An icon.</summary>
    Icon,

    /// <summary>A model.</summary>
    Model,

    /// <summary>Another texture.</summary>
    Texture,
}

/// <summary>One field of one kind of object, as World Editor's metadata and Moonwell's game-data reader give it.</summary>
/// <param name="Id">The field id (<c>uhpm</c>).</param>
/// <param name="Label">
/// World Editor's English label (<c>Hit Points Maximum (Base)</c>), or the field's Moonwell name when the tables
/// have none.
/// </param>
/// <param name="Category">The metadata's <c>category</c> as written (<c>stats</c>, <c>art</c>); empty for none.</param>
/// <param name="Sort">The metadata's <c>sort</c> (<c>c4a00</c>), World Editor's order; empty for none.</param>
/// <param name="Type">The kind of value.</param>
/// <param name="Store">How an object file stores it.</param>
/// <param name="ListOf">For an object list or reference, what it holds; null for other types.</param>
/// <param name="PerLevel">True when the field has a value for each level (each variation for a doodad).</param>
/// <param name="Pointer">An ability's data field letter as a number (<c>DataA</c> is 1), else 0.</param>
/// <param name="Skin">True when the game keeps the value in the skin files, which every player sees.</param>
/// <param name="Specific">The ability codes the field belongs to; empty for a field of every ability.</param>
/// <param name="NotSpecific">
/// The ability codes a field of every ability does not belong to (the metadata's <c>notSpecific</c>).
/// </param>
/// <param name="ForUnit">True when the metadata's <c>useUnit</c> is 1: the field is a plain unit's.</param>
/// <param name="ForHero">True when the metadata's <c>useHero</c> is 1: the field is a hero's.</param>
/// <param name="ForBuilding">True when the metadata's <c>useBuilding</c> is 1: the field is a building's.</param>
/// <param name="Min">The lowest value World Editor allows; null for none.</param>
/// <param name="Max">The highest value World Editor allows; null for none.</param>
/// <param name="MaxLength">For a text, the most characters allowed; null for none.</param>
/// <param name="MaxEntries">For a list, the most entries allowed; null for none.</param>
/// <param name="Required">True for a name, which may not be empty.</param>
/// <param name="NoNegative">True when a number below 0 is never allowed, not even past the limits.</param>
/// <param name="Choice">
/// The key of the field's list in <see cref="GameData.Choices"/>, its metadata type: a <c>choice</c> field's, or that of a text
/// World Editor offers a list for (a building's shadow), which may be any other text too. Null for a field without one.
/// </param>
/// <param name="Asset">
/// For a field that names a game file, what it names, from the metadata's type (a model, or a list of them); null for
/// any other field.
/// </param>
/// <param name="Meta">
/// The metadata's <c>type</c> as written (<c>int</c>, <c>model</c>, <c>soundLabel</c>, <c>abilitySkinList</c>), which
/// says how World Editor shows the field, an empty one included.
/// </param>
public sealed record FieldInfo(
    string Id,
    string Label,
    string Category,
    string Sort,
    FieldType Type,
    FieldStore Store,
    ListOf? ListOf,
    bool PerLevel,
    int Pointer,
    bool Skin,
    IReadOnlyList<string> Specific,
    IReadOnlyList<string> NotSpecific,
    bool ForUnit,
    bool ForHero,
    bool ForBuilding,
    double? Min,
    double? Max,
    int? MaxLength,
    int? MaxEntries,
    bool Required,
    bool NoNegative,
    string? Choice,
    AssetKind? Asset = null,
    string Meta = "");

/// <summary>
/// One value an upgrade effect uses, from <c>units/upgradeeffectmetadata.slk</c>: World Editor shows an upgrade's
/// Effect N - Base, Mod and Code fields by the effect the upgrade's Effect N names, and only those its effect has.
/// </summary>
/// <param name="DataType">Which of the effect's fields it is: <c>Base</c>, <c>Mod</c> or <c>Code</c>.</param>
/// <param name="Label">World Editor's label (<c>Attack Dice Bonus - Base</c>).</param>
/// <param name="Type">How it is shown and typed: a whole number, a number, a choice or an object.</param>
/// <param name="Choice">For a <c>choice</c>, the key of its list; null for other types.</param>
/// <param name="ListOf">For an object, what it is (an ability, a unit); null for others.</param>
public sealed record UpgradeEffectField(string DataType, string Label, FieldType Type, string? Choice, ListOf? ListOf);
