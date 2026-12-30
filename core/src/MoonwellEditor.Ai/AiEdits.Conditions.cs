using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;

namespace MoonwellEditor.Ai;

/// <summary>What a user does to its conditions, and to when a line counts.</summary>
internal static partial class AiEdits
{
    /// <summary>What World Editor calls a condition until it gets a name.</summary>
    private const string NewCondition = "Untitled Condition";

    /// <summary>Adds a condition.</summary>
    /// <param name="ai">The AI.</param>
    /// <param name="index">The place it gets.</param>
    /// <param name="asks">What it asks; null for nothing yet.</param>
    public static AiData NewConditionAt(AiData ai, int index, TriggerFunction? asks) => ai with
    {
        Conditions = Put(ai.Conditions, index, true, _ => new AiCondition(NextCondition(ai), FreeName(ai, NewCondition), asks)),
    };

    /// <summary>Gives a condition another name.</summary>
    public static AiData ConditionName(AiData ai, int index, string name)
    {
        Line(index, ai.Conditions.Count);
        return ai.Conditions.Index().Any(other => other.Index != index && SameInScript(other.Item.Name, name))
            ? throw Bad(Texts.Get("ai.conditionTaken", ("name", name)))
            : ai with { Conditions = Put(ai.Conditions, index, false, old => old! with { Name = OneLine(name) }) };
    }

    /// <summary>
    /// Has a line count always, while a condition with a name holds, or while one of its own does. That one first asks what the line's
    /// condition asked before.
    /// </summary>
    public static AiData When(AiData ai, AiPlace place, int index, int condition)
    {
        if (condition is not (AiWhen.Always or AiWhen.Own) && !ai.Conditions.Exists(each => each.Id == condition))
        {
            throw Bad(Texts.Get("ai.noCondition"));
        }

        return SetWhen(ai, place, index, old => condition != AiWhen.Own ? new AiWhen(condition)
            : old.Condition == AiWhen.Own ? old
            : new AiWhen(AiWhen.Own, ai.Conditions.Find(each => each.Id == old.Condition)?.Function));
    }

    /// <summary>What a condition asks.</summary>
    /// <param name="ai">The AI.</param>
    /// <param name="place">The list of conditions, or the list of a line that has one of its own.</param>
    /// <param name="index">The condition or the line.</param>
    /// <exception cref="RefusedException">It asks nothing, or the line has none of its own.</exception>
    public static TriggerFunction Asked(AiData ai, AiPlace place, int index)
    {
        TriggerFunction? asked = null;
        Ask(ai, place, index, old => asked = old);
        return asked ?? throw Bad(Texts.Get("ai.asksNothing"));
    }

    /// <summary>Has a condition ask something else.</summary>
    /// <param name="ai">The AI.</param>
    /// <param name="place">The list of conditions, or the list of a line that has one of its own.</param>
    /// <param name="index">The condition or the line.</param>
    /// <param name="ask">Gives what it asks then, from what it asked; null for nothing.</param>
    public static AiData Ask(AiData ai, AiPlace place, int index, Func<TriggerFunction?, TriggerFunction?> ask) =>
        place.List == AiList.Conditions
            ? ai with { Conditions = Put(ai.Conditions, index, false, old => old! with { Function = ask(old.Function) }) }
            : SetWhen(ai, place, index, old => old.Condition == AiWhen.Own
                ? old with { Function = ask(old.Function) }
                : throw Bad(Texts.Get("ai.noCondition")));

    private static int NextCondition(AiData ai) => Next(ai.Conditions.Select(condition => condition.Id),
    [
        .. ai.Builds.Select(line => line.When).Concat(ai.Harvests.Select(line => line.When)).Concat(ai.Targets.Select(line => line.When))
            .Concat(ai.Groups.SelectMany(group => group.Units).Select(unit => unit.When)).Select(when => when.Condition),
    ]);

    // The script has a variable for each condition, so two cannot be the same there.
    private static bool SameInScript(string one, string other) => TriggerNames.Identifier(one) == TriggerNames.Identifier(other);

    // The name, or else the first free one with a number after it.
    private static string FreeName(AiData ai, string name)
    {
        for (var number = 1; ; number++)
        {
            var free = number == 1 ? name : $"{name} {number}";
            if (!ai.Conditions.Exists(each => SameInScript(each.Name, free)))
            {
                return free;
            }
        }
    }

    private static AiData SetWhen(AiData ai, AiPlace place, int index, Func<AiWhen, AiWhen> make) => place.List switch
    {
        AiList.Builds => ai with { Builds = Put(ai.Builds, index, false, line => line! with { When = make(line.When) }) },
        AiList.Harvests => ai with { Harvests = Put(ai.Harvests, index, false, line => line! with { When = make(line.When) }) },
        AiList.Targets => ai with { Targets = Put(ai.Targets, index, false, line => line! with { When = make(line.When) }) },
        AiList.Units => ai with
        {
            Groups = Put(ai.Groups, place.Group, false, group => group! with
            {
                Units = Put(group.Units, index, false, unit => unit! with { When = make(unit.When) }),
            }),
        },
        _ => throw Bad(Texts.Get("ai.noCondition")),
    };
}
