namespace MoonwellEditor.MapSettings;

/// <summary>What both sides know of a map's players and forces.</summary>
public static class MapPlayerRules
{
    /// <summary>How many players a map can have, and how many forces.</summary>
    public static int Most => 24;

    /// <summary>How many characters World Editor takes for a player's name.</summary>
    public static int NameLength => 32;
}

/// <summary>Who plays for a player.</summary>
public enum MapPlayerController
{
    /// <summary>Nobody: the map has no such player.</summary>
    None,

    /// <summary>Someone who joins the game.</summary>
    User,

    /// <summary>The computer.</summary>
    Computer,

    /// <summary>The computer, for nobody's side.</summary>
    Neutral,

    /// <summary>The computer, until others come near its units.</summary>
    Rescuable,
}

/// <summary>A player's race.</summary>
public enum MapPlayerRace
{
    /// <summary>The one that the player chooses before the game.</summary>
    Selectable,

    /// <summary>Human.</summary>
    Human,

    /// <summary>Orc.</summary>
    Orc,

    /// <summary>Undead.</summary>
    Undead,

    /// <summary>Night Elf.</summary>
    NightElf,
}

/// <summary>The race that a player's interface looks like.</summary>
public enum MapPlayerSkin
{
    /// <summary>The one that the player has.</summary>
    Selected,

    /// <summary>Human.</summary>
    Human,

    /// <summary>Orc.</summary>
    Orc,

    /// <summary>Undead.</summary>
    Undead,

    /// <summary>Night Elf.</summary>
    NightElf,

    /// <summary>Forsaken.</summary>
    Forsaken,
}

/// <summary>How much a player is to start near another one, or far from an enemy, where the game places them.</summary>
public enum MapPriority
{
    /// <summary>Not at all.</summary>
    None,

    /// <summary>When it can be done.</summary>
    Low,

    /// <summary>Before all others.</summary>
    High,
}

/// <summary>What the forces of a map share among their players.</summary>
public enum MapForceShare
{
    /// <summary>They are allies.</summary>
    Allied,

    /// <summary>They win together.</summary>
    AlliedVictory,

    /// <summary>They see what the others see.</summary>
    Vision,

    /// <summary>They command each other's units.</summary>
    Control,

    /// <summary>They train and build with each other's too.</summary>
    AdvancedControl,
}

/// <summary>The map's players and forces.</summary>
/// <param name="ReadOnly">Why they cannot be edited; null when they can.</param>
/// <param name="CustomForces">Whether the map says who is in which force. Everyone is in the first one otherwise.</param>
/// <param name="Fixed">Whether nobody can change the players before the game, which the map can have with forces of its own only.</param>
/// <param name="Players">Every player that a map can have, by number, also those that this one has not.</param>
/// <param name="Forces">The forces, one at least.</param>
/// <param name="AllyPriorities">Near whom each player is to start.</param>
/// <param name="EnemyPriorities">Far from whom.</param>
public sealed record PlayersView(
    string? ReadOnly,
    bool CustomForces,
    bool Fixed,
    IReadOnlyList<MapPlayer> Players,
    IReadOnlyList<MapForce> Forces,
    IReadOnlyList<StartPriority> AllyPriorities,
    IReadOnlyList<StartPriority> EnemyPriorities);

/// <summary>One player.</summary>
/// <param name="Number">The number, from 0.</param>
/// <param name="Name">The name. One that the map has not has the name it would get.</param>
/// <param name="Controller">Who plays it; none for one that the map has not.</param>
/// <param name="Race">The race.</param>
/// <param name="FixedStart">Whether it always starts at its own start location.</param>
/// <param name="Skin">What its interface looks like.</param>
public sealed record MapPlayer(
    int Number, string Name, MapPlayerController Controller, MapPlayerRace Race, bool FixedStart, MapPlayerSkin Skin);

/// <summary>One force.</summary>
/// <param name="Name">The name.</param>
/// <param name="Players">The numbers of the map's players in it.</param>
/// <param name="Shares">What they share.</param>
public sealed record MapForce(string Name, IReadOnlyList<int> Players, IReadOnlyList<MapForceShare> Shares);

/// <summary>One player's priority to start near another one, or far from it.</summary>
/// <param name="Player">The player's number.</param>
/// <param name="Other">The other one's.</param>
/// <param name="Priority">How much.</param>
public sealed record StartPriority(int Player, int Other, MapPriority Priority);

/// <summary>What <c>mapSettings.setPlayers</c> takes: changes of players, all in one edit.</summary>
/// <param name="Players">The changes.</param>
public sealed record SetPlayersArgs(IReadOnlyList<PlayerChange> Players);

/// <summary>What changes of a player. Null for what stays as it is.</summary>
/// <param name="Number">The player's number.</param>
/// <param name="Name">The name.</param>
/// <param name="Controller">Who plays it. A map without the player gets it, and one with it loses it for none.</param>
/// <param name="Race">The race.</param>
/// <param name="FixedStart">Whether it always starts at its own start location.</param>
/// <param name="Skin">What its interface looks like.</param>
public sealed record PlayerChange(
    int Number,
    string? Name = null,
    MapPlayerController? Controller = null,
    MapPlayerRace? Race = null,
    bool? FixedStart = null,
    MapPlayerSkin? Skin = null);

/// <summary>What <c>mapSettings.useForces</c> takes.</summary>
/// <param name="Custom">Whether the map has forces of its own. Without, it has one with everybody in it; null to leave it.</param>
/// <param name="Fixed">Whether nobody can change the players before the game; null to leave it.</param>
public sealed record UseForcesArgs(bool? Custom = null, bool? Fixed = null);

/// <summary>What <c>mapSettings.setForce</c> takes. Null for what stays as it is.</summary>
/// <param name="Force">The force's place.</param>
/// <param name="Name">The name.</param>
/// <param name="Shares">What its players share. What needs something else brings that along.</param>
public sealed record SetForceArgs(int Force, string? Name = null, IReadOnlyList<MapForceShare>? Shares = null);

/// <summary>What <c>mapSettings.removeForce</c> takes.</summary>
/// <param name="Force">The force's place. Its players go into the one before it, or after it for the first.</param>
public sealed record RemoveForceArgs(int Force);

/// <summary>What <c>mapSettings.movePlayers</c> takes.</summary>
/// <param name="Players">The players' numbers.</param>
/// <param name="Force">The place of the force they go into.</param>
public sealed record MovePlayersArgs(IReadOnlyList<int> Players, int Force);

/// <summary>What <c>mapSettings.setPriorities</c> takes.</summary>
/// <param name="Enemies">Whether they are for enemies, else for allies.</param>
/// <param name="Priorities">The priorities that change; those between users only count for anything.</param>
public sealed record SetPrioritiesArgs(bool Enemies, IReadOnlyList<StartPriority> Priorities);
