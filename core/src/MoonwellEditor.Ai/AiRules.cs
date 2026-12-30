namespace MoonwellEditor.Ai;

/// <summary>What the page has to know of an AI's numbers and codes.</summary>
public static class AiRules
{
    /// <summary>How many heroes an AI has.</summary>
    public static int Heroes => AiData.HeroCount;

    /// <summary>The highest level a hero has a skill chosen for.</summary>
    public static int HeroLevels => AiData.SkillCount;

    /// <summary>The first hero trained, as a type to build or to attack with.</summary>
    public static string FirstHero => AiCodes.FirstHero;

    /// <summary>The second hero trained.</summary>
    public static string SecondHero => AiCodes.SecondHero;

    /// <summary>The third hero trained.</summary>
    public static string ThirdHero => AiCodes.ThirdHero;

    /// <summary>The town of a line that is for any town.</summary>
    public static int AnyTown => AiTowns.Any;

    /// <summary>The main town. The expansions follow it.</summary>
    public static int MainTown => AiTowns.Main;

    /// <summary>The town of the first mine in use. The next mines go down from it.</summary>
    public static int FirstMine => AiTowns.FirstMine;

    /// <summary>The highest number of an expansion or a mine.</summary>
    public static int MostTowns => 11;

    /// <summary>What the workers of a line are for all of them.</summary>
    public static int AllWorkers => AiHarvest.All;

    /// <summary>What they are for all that are in no attack.</summary>
    public static int WorkersNotAttacking => AiHarvest.AllNotAttacking;

    /// <summary>What a number of units is for all of them.</summary>
    public static int AllUnits => AiGroupUnit.All;

    /// <summary>What the minimum forces are for the first hero alone.</summary>
    public static int FirstHeroOnly => AiCodes.FirstHeroOnly;

    /// <summary>What the condition of a line is when it always counts.</summary>
    public static int Always => AiWhen.Always;

    /// <summary>What it is for a line with a condition of its own.</summary>
    public static int OwnCondition => AiWhen.Own;

    /// <summary>The highest number that a quantity, a strength or a number of workers can be.</summary>
    public static int MostUnits => 999;

    /// <summary>The highest number of seconds that a delay can be.</summary>
    public static int MostSeconds => 99999;
}
