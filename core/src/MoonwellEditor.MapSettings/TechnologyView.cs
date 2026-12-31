namespace MoonwellEditor.MapSettings;

/// <summary>What of the game's technology a map can have changed, each of which World Editor turns on by itself.</summary>
public enum TechnologyKind
{
    /// <summary>The units, buildings and items.</summary>
    Techtree,

    /// <summary>The abilities.</summary>
    Abilities,

    /// <summary>The upgrades.</summary>
    Upgrades,
}

/// <summary>What there is of a level of an upgrade.</summary>
public enum UpgradeState
{
    /// <summary>It cannot be had.</summary>
    Unavailable,

    /// <summary>It can be researched, as in the game.</summary>
    Available,

    /// <summary>It is there from the start.</summary>
    Researched,
}

/// <summary>What the map's players do not have, or have from the start.</summary>
/// <param name="ReadOnly">Why it cannot be edited; null when it can.</param>
/// <param name="Custom">What of it the map has changed.</param>
/// <param name="Players">The numbers of the map's players.</param>
/// <param name="Unavailable">The units, buildings, items and abilities that some players do not have.</param>
/// <param name="Upgrades">The levels of upgrades that some do not have, or have from the start.</param>
/// <param name="Levels">How many levels each upgrade has that has more than one, by its id.</param>
public sealed record TechnologyView(
    string? ReadOnly,
    IReadOnlyList<TechnologyKind> Custom,
    IReadOnlyList<int> Players,
    IReadOnlyList<UnavailableTech> Unavailable,
    IReadOnlyList<UpgradeLevel> Upgrades,
    IReadOnlyDictionary<string, int> Levels);

/// <summary>A unit, building, item or ability that some players do not have.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Players">Who.</param>
public sealed record UnavailableTech(string Id, IReadOnlyList<int> Players);

/// <summary>A level of an upgrade that is not as in the game for some players.</summary>
/// <param name="Id">The upgrade's id.</param>
/// <param name="Level">The level, from 1.</param>
/// <param name="State">What it is.</param>
/// <param name="Players">For whom.</param>
public sealed record UpgradeLevel(string Id, int Level, UpgradeState State, IReadOnlyList<int> Players);

/// <summary>What <c>mapSettings.useTechnology</c> takes.</summary>
/// <param name="Kind">What of the technology.</param>
/// <param name="Custom">Whether the map changes it. When not, all that it changed is as in the game again.</param>
public sealed record UseTechnologyArgs(TechnologyKind Kind, bool Custom);

/// <summary>What <c>mapSettings.setTech</c> takes.</summary>
/// <param name="Kind">Whether they are abilities, else units, buildings and items.</param>
/// <param name="Ids">The ids.</param>
/// <param name="Players">For whom.</param>
/// <param name="Available">Whether they can be had.</param>
public sealed record SetTechArgs(TechnologyKind Kind, IReadOnlyList<string> Ids, IReadOnlyList<int> Players, bool Available);

/// <summary>What <c>mapSettings.setUpgrades</c> takes.</summary>
/// <param name="Upgrades">The upgrades, or levels of them.</param>
/// <param name="Players">For whom.</param>
/// <param name="State">
/// What they are. A level that cannot be had takes those above it along, and one that is there from the start those below it. One that can
/// be researched again makes those below it no less than that, and those above it no more.
/// </param>
public sealed record SetUpgradesArgs(IReadOnlyList<UpgradePlace> Upgrades, IReadOnlyList<int> Players, UpgradeState State);

/// <summary>A level of an upgrade, or all of them.</summary>
/// <param name="Id">The upgrade's id.</param>
/// <param name="Level">The level, from 1; null for all.</param>
public sealed record UpgradePlace(string Id, int? Level = null);
