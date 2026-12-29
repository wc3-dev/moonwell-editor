using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Ai;

/// <summary>What a user does to an AI. Each gives another AI, and refuses what an AI cannot have.</summary>
internal static partial class AiEdits
{
    /// <summary>Gives it another name.</summary>
    public static AiData Name(AiData ai, string name) => ai with { Name = OneLine(name) };

    /// <summary>Has it do something, or not.</summary>
    public static AiData Option(AiData ai, AiOptions option, bool on) =>
        ai with { Options = on ? ai.Options | option : ai.Options & ~option };

    /// <summary>
    /// Has it play another race: it starts over from what a new AI of that race has, but for its name, its options, its conditions and
    /// what does not depend on a race. One that becomes a custom one keeps its attacks too, as in World Editor: it can use any units.
    /// </summary>
    public static AiData Race(AiData ai, AiData fresh)
    {
        if (fresh.Race == ai.Race)
        {
            return ai;
        }

        var other = fresh with
        {
            Name = ai.Name,
            Options = ai.Options,
            Conditions = ai.Conditions,
            Targets = ai.Targets,
            Test = ai.Test,
            Objects = ai.Objects,
        };
        return other.Race != AiRace.Custom ? other : other with
        {
            Groups = ai.Groups,
            Waves = ai.Waves,
            RepeatedWaves = ai.RepeatedWaves,
            MinimumForces = ai.MinimumForces,
            InitialDelay = ai.InitialDelay,
        };
    }

    /// <summary>Says which type one of its workers or buildings is.</summary>
    public static AiData Role(AiData ai, AiRole role, string code)
    {
        if (ai.Race != AiRace.Custom)
        {
            throw Bad(Texts.Get("ai.notCustom"));
        }

        if (code.Length > 0)
        {
            Code(code);
        }

        return role switch
        {
            AiRole.GoldWorker => ai with { GoldWorker = code },
            AiRole.LumberWorker => ai with { LumberWorker = code },
            AiRole.Hall => ai with { Hall = code },
            _ => ai with { Mine = code },
        };
    }

    /// <summary>Says what else there is about its attacks; what is null stays.</summary>
    public static AiData Attack(AiData ai, int? repeatedWaves, int? minimumForces, int? initialDelay)
    {
        if (minimumForces is { } group && group != AiCodes.FirstHeroOnly)
        {
            Group(ai, group);
        }

        return ai with
        {
            RepeatedWaves = repeatedWaves is { } waves ? Number(waves, 0, ai.Waves.Count) : ai.RepeatedWaves,
            MinimumForces = minimumForces ?? ai.MinimumForces,
            InitialDelay = Number(initialDelay ?? ai.InitialDelay, 0, AiRules.MostSeconds),
        };
    }

    // A type is kept by its four letters, which the script has between quotes.
    private static string Code(string code) => IsCode(code) ? code : throw Bad(Texts.Get("ai.badCode", ("code", code)));

    /// <summary>Whether an AI can have a type.</summary>
    internal static bool IsCode(string code) =>
        code.Length == 4 && code.All(letter => letter is > ' ' and <= '~' and not ('\'' or '"' or '\\'));

    // Half of a letter of two parts is none that a file can have.
    private static string OneLine(string name) => name.AsSpan().ContainsAny('\r', '\n', '\0') || string.Concat(name.EnumerateRunes()) != name
        ? throw Bad(Texts.Get("ai.badName"))
        : name;

    private static void Town(int town) => Number(town, AiTowns.FirstMine - AiRules.MostTowns + 1, AiRules.MostTowns);

    private static void Group(AiData ai, int id)
    {
        if (!ai.Groups.Exists(group => group.Id == id))
        {
            throw Bad(Texts.Get("ai.noGroup"));
        }
    }

    private static int Number(int number, int least, int most) => number >= least && number <= most
        ? number
        : throw Bad(Texts.Get("ai.badNumber", ("number", number), ("least", least), ("most", most)));

    /// <summary>Refuses a place that is none of a list's.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoLine"/>.</exception>
    internal static void Line(int index, int count)
    {
        if (index < 0 || index >= count)
        {
            throw new RefusedException(AiError.NoLine, Texts.Get("ai.noLine"));
        }
    }

    private static RefusedException Bad(string text) => new(AiError.BadAiValue, text);
}

/// <summary>What the workers and the buildings of an AI are for.</summary>
public enum AiRole
{
    /// <summary>It harvests gold.</summary>
    GoldWorker,

    /// <summary>It harvests lumber.</summary>
    LumberWorker,

    /// <summary>It is a town hall.</summary>
    Hall,

    /// <summary>It is built on a gold mine.</summary>
    Mine,
}
