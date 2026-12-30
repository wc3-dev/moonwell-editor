using System.Collections.Immutable;
using War3Net.Build.Script;

namespace MoonwellEditor.Ai;

/// <summary>
/// An AI, as World Editor's AI Editor keeps it in a <c>.wai</c> file. Neither it nor anything in it ever changes: an edit makes
/// another one, so undo only has to put the one before back.
/// </summary>
public sealed record AiData
{
    /// <summary>How many heroes an AI has.</summary>
    public const int HeroCount = 3;

    /// <summary>How many skills are chosen for a hero, one for each level.</summary>
    public const int SkillCount = 10;

    /// <summary>In how many orders the heroes can come (<see cref="Chances"/>).</summary>
    public const int OrderCount = 6;

    /// <summary>
    /// The orders, as <see cref="Chances"/> has them: which hero is trained first, second and third. A hero is its place in
    /// <see cref="Heroes"/>.
    /// </summary>
    public static IReadOnlyList<int[]> Orders { get; } = [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]];

    /// <summary>Its name.</summary>
    public string Name { get; init; } = "";

    /// <summary>The race it plays.</summary>
    public AiRace Race { get; init; }

    /// <summary>What it does and does not do.</summary>
    public AiOptions Options { get; init; }

    /// <summary>The type that harvests gold; empty for none.</summary>
    public string GoldWorker { get; init; } = "";

    /// <summary>The type that harvests lumber.</summary>
    public string LumberWorker { get; init; } = "";

    /// <summary>The type of a town hall, which an expansion is.</summary>
    public string Hall { get; init; } = "";

    /// <summary>The type on a gold mine that an expansion needs, as Undead have it; the town hall for a race without.</summary>
    public string Mine { get; init; } = "";

    /// <summary>The conditions that its lists can name, in the file's order.</summary>
    public ImmutableList<AiCondition> Conditions { get; init; } = [];

    /// <summary>The types of its heroes, <see cref="HeroCount"/> of them; empty for none.</summary>
    public ImmutableList<string> Heroes { get; init; } = [];

    /// <summary>How often of 100 times the heroes are trained in each of the <see cref="Orders"/>.</summary>
    public ImmutableList<int> Chances { get; init; } = [];

    /// <summary>
    /// The skills, for each hero <see cref="HeroCount"/> lists of <see cref="SkillCount"/>: as the first one trained, the second and
    /// the third.
    /// </summary>
    public ImmutableList<ImmutableList<string>> Skills { get; init; } = [];

    /// <summary>What it builds, trains and researches; what comes first matters most.</summary>
    public ImmutableList<AiBuild> Builds { get; init; } = [];

    /// <summary>What its workers harvest; what comes first matters most.</summary>
    public ImmutableList<AiHarvest> Harvests { get; init; } = [];

    /// <summary>What it attacks; the first there is.</summary>
    public ImmutableList<AiTarget> Targets { get; init; } = [];

    /// <summary>How many of the last waves come again after the last one.</summary>
    public int RepeatedWaves { get; init; }

    /// <summary>
    /// What has to be there before it attacks: the number of a group, or <see cref="AiCodes.FirstHeroOnly"/>'s.
    /// </summary>
    public int MinimumForces { get; init; }

    /// <summary>How many seconds pass before the first wave.</summary>
    public int InitialDelay { get; init; }

    /// <summary>The groups that attack.</summary>
    public ImmutableList<AiGroup> Groups { get; init; } = [];

    /// <summary>The attacks, in order.</summary>
    public ImmutableList<AiWave> Waves { get; init; } = [];

    /// <summary>The game that World Editor's Test AI starts.</summary>
    public AiTest Test { get; init; } = new();

    /// <summary>The object data an AI outside a map knows its custom units from; null for none.</summary>
    public AiObjects? Objects { get; init; }
}

/// <summary>The race of an AI, by its number in the file.</summary>
public enum AiRace
{
    /// <summary>One that says itself what its workers and buildings are.</summary>
    Custom,

    /// <summary>Human.</summary>
    Human,

    /// <summary>Orc.</summary>
    Orc,

    /// <summary>Undead.</summary>
    Undead,

    /// <summary>Night Elf.</summary>
    NightElf,
}

/// <summary>What an AI does and does not do, by World Editor's names for it.</summary>
[Flags]
public enum AiOptions
{
    /// <summary>It is one for melee games.</summary>
    Melee = 1 << 0,

    /// <summary>It would rather attack heroes.</summary>
    TargetHeroes = 1 << 1,

    /// <summary>Its workers repair.</summary>
    RepairStructures = 1 << 2,

    /// <summary>Its heroes flee when they are badly hurt.</summary>
    HeroesFlee = 1 << 3,

    /// <summary>Its other units flee when they are badly hurt.</summary>
    UnitsFlee = 1 << 4,

    /// <summary>A group retreats when it loses.</summary>
    GroupsFlee = 1 << 5,

    /// <summary>It looks for a weakened enemy.</summary>
    HaveNoMercy = 1 << 6,

    /// <summary>Units with less than half of their life stay out of an attack.</summary>
    IgnoreInjured = 1 << 7,

    /// <summary>Its heroes pick up items.</summary>
    TakeItems = 1 << 8,

    /// <summary>Its workers bring one gold or lumber at a time.</summary>
    SlowHarvesting = 1 << 9,

    /// <summary>It may gather its forces elsewhere.</summary>
    AllowHomeChanges = 1 << 10,

    /// <summary>Its artillery goes ahead to siege a town.</summary>
    SmartArtillery = 1 << 11,

    /// <summary>The injured go home before each attack.</summary>
    RemoveInjuries = 1 << 12,

    /// <summary>The player gets the AI's name.</summary>
    SetPlayerName = 1 << 13,

    /// <summary>It chooses its ways more by chance.</summary>
    RandomPaths = 1 << 14,

    /// <summary>It helps allied users who are attacked.</summary>
    DefendUsers = 1 << 15,

    /// <summary>Its heroes buy items.</summary>
    BuyItems = 1 << 16,
}

/// <summary>The codes in a <c>.wai</c> file that are no object's.</summary>
public static class AiCodes
{
    /// <summary>The first hero trained.</summary>
    public const string FirstHero = "1HIA";

    /// <summary>The second hero trained.</summary>
    public const string SecondHero = "2HIA";

    /// <summary>The third hero trained.</summary>
    public const string ThirdHero = "3HIA";

    /// <summary>An expansion.</summary>
    public const string Expansion = "XEIA";

    /// <summary>What <see cref="AiData.MinimumForces"/> is for the first hero alone, with no group: the letters <c>HAIA</c>.</summary>
    public const int FirstHeroOnly = 'H' | ('A' << 8) | ('I' << 16) | ('A' << 24);
}

/// <summary>A condition with a name, which the lists use.</summary>
/// <param name="Id">Its number, by which they name it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Function">What it asks; null when it asks nothing yet.</param>
public sealed record AiCondition(int Id, string Name, TriggerFunction? Function);

/// <summary>When a line of a list counts.</summary>
/// <param name="Condition">The number of one of <see cref="AiData.Conditions"/>, or <see cref="Always"/> or <see cref="Own"/>.</param>
/// <param name="Function">What a line's own condition asks; null when it has none.</param>
/// <param name="Name">A name of its own, which World Editor leaves empty.</param>
public sealed record AiWhen(int Condition, TriggerFunction? Function = null, string Name = "")
{
    /// <summary>What <see cref="Condition"/> is for a line that always counts.</summary>
    public const int Always = -1;

    /// <summary>What it is for a line with a condition of its own.</summary>
    public const int Own = -2;

    /// <summary>Always.</summary>
    public static AiWhen Any { get; } = new(Always);
}

/// <summary>What an entry of the building list makes.</summary>
public enum AiBuildKind
{
    /// <summary>A unit or a building.</summary>
    Unit,

    /// <summary>The next level of an upgrade.</summary>
    Upgrade,

    /// <summary>A town hall at a new gold mine.</summary>
    Expansion,
}

/// <summary>Something to build, train or research.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Code">Its type, or one of <see cref="AiCodes"/>.</param>
/// <param name="Town">Where (<see cref="AiTowns"/>).</param>
/// <param name="When">When.</param>
public sealed record AiBuild(AiBuildKind Kind, string Code, int Town, AiWhen When);

/// <summary>The numbers of towns: from 0 the main one and the expansions, and those of the mines in use.</summary>
public static class AiTowns
{
    /// <summary>Any town.</summary>
    public const int Any = -1;

    /// <summary>The main one.</summary>
    public const int Main = 0;

    /// <summary>The number of the town of the first mine in use; that of the next one is one lower.</summary>
    public const int FirstMine = -3;
}

/// <summary>What workers harvest.</summary>
public enum AiResource
{
    /// <summary>Gold.</summary>
    Gold,

    /// <summary>Lumber.</summary>
    Lumber,
}

/// <summary>Workers at a town.</summary>
/// <param name="Resource">What they harvest.</param>
/// <param name="Town">Where (<see cref="AiTowns"/>).</param>
/// <param name="Workers">How many, or <see cref="All"/> or <see cref="AllNotAttacking"/>.</param>
/// <param name="When">When.</param>
public sealed record AiHarvest(AiResource Resource, int Town, int Workers, AiWhen When)
{
    /// <summary>All of them.</summary>
    public const int All = -1;

    /// <summary>All that are in no attack.</summary>
    public const int AllNotAttacking = -2;
}

/// <summary>What an AI can attack.</summary>
public enum AiTargetKind
{
    /// <summary>What an ally attacks.</summary>
    Alliance,

    /// <summary>What stands where it wants to expand.</summary>
    Expansion,

    /// <summary>An enemy that is weak now.</summary>
    MajorAssault,

    /// <summary>An enemy's expansion.</summary>
    EnemyExpansion,

    /// <summary>Any town of an enemy.</summary>
    AnyTown,

    /// <summary>A camp of creeps.</summary>
    CreepCamp,

    /// <summary>Nothing: it buys a zeppelin.</summary>
    PurchaseZeppelin,
}

/// <summary>Something to attack.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="When">When.</param>
/// <param name="From">The least strength of a creep camp.</param>
/// <param name="To">The most.</param>
/// <param name="Flyers">Whether it can have flying creeps.</param>
public sealed record AiTarget(AiTargetKind Kind, AiWhen When, int From = 0, int To = 0, bool Flyers = false);

/// <summary>Units that attack together.</summary>
/// <param name="Id">Its number, by which the waves name it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Units">What is in it.</param>
public sealed record AiGroup(int Id, string Name, ImmutableList<AiGroupUnit> Units);

/// <summary>Some units of a group.</summary>
/// <param name="Code">Their type, or a hero of <see cref="AiCodes"/>.</param>
/// <param name="Min">How many there have to be: with <see cref="All"/> all of them are in it, but for <paramref name="Max"/>.</param>
/// <param name="Max">How many there can be; <see cref="All"/> for all.</param>
/// <param name="When">When.</param>
public sealed record AiGroupUnit(string Code, int Min, int Max, AiWhen When)
{
    /// <summary>All of them.</summary>
    public const int All = -1;
}

/// <summary>An attack.</summary>
/// <param name="Group">The number of the group that makes it.</param>
/// <param name="Delay">How many seconds pass after it.</param>
public sealed record AiWave(int Group, int Delay);

/// <summary>The game World Editor's Test AI starts.</summary>
public sealed record AiTest
{
    /// <summary>What is off in it.</summary>
    public AiTestOptions Options { get; init; }

    /// <summary>How many times as fast as usual it is.</summary>
    public int Speed { get; init; } = 1;

    /// <summary>The path of its map; empty for none.</summary>
    public string Map { get; init; } = "";

    /// <summary>Who plays.</summary>
    public ImmutableList<AiSlot> Slots { get; init; } = [];
}

/// <summary>What is off in the game that Test AI starts.</summary>
[Flags]
public enum AiTestOptions
{
    /// <summary>The fog of war.</summary>
    NoFog = 1,

    /// <summary>Victory and defeat.</summary>
    NoVictory = 2,
}

/// <summary>A player of the game that Test AI starts.</summary>
public sealed record AiSlot(int Slot, int Team, int Race, int Color, int Handicap, int Flags, int Difficulty, string Script);

/// <summary>Object data that was imported into an AI.</summary>
/// <param name="Path">The file it came from.</param>
/// <param name="Time">When, as World Editor writes it.</param>
/// <param name="Data">The data, as in a <c>.w3o</c> file.</param>
public sealed record AiObjects(string Path, string Time, ImmutableArray<byte> Data);
