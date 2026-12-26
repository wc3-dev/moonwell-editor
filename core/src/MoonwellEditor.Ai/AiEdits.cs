using System.Collections.Immutable;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using MoonwellEditor.Triggers;
using War3Net.Build.Script;

namespace MoonwellEditor.Ai;

/// <summary>What a user does to an AI. Each gives another AI, and refuses what an AI cannot have.</summary>
internal static class AiEdits
{
    /// <summary>What World Editor calls a group until it gets a name.</summary>
    private const string NewGroup = "Untitled Attack Group";

    /// <summary>What World Editor calls a condition until it gets a name.</summary>
    private const string NewCondition = "Untitled Condition";

    /// <summary>Gives it another name.</summary>
    public static AiData Name(AiData ai, string name) => ai with { Name = OneLine(name) };

    /// <summary>Has it do something, or not.</summary>
    public static AiData Option(AiData ai, AiOptions option, bool on) =>
        ai with { Options = on ? ai.Options | option : ai.Options & ~option };

    /// <summary>
    /// Has it play another race: it starts over from what a new AI of that race has, but for its name, its options, its conditions and
    /// what does not depend on a race.
    /// </summary>
    public static AiData Race(AiData ai, AiData fresh) => fresh.Race == ai.Race ? ai : fresh with
    {
        Name = ai.Name,
        Options = ai.Options,
        Conditions = ai.Conditions,
        Test = ai.Test,
        Objects = ai.Objects,
    };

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

    /// <summary>
    /// Changes one of its heroes. A hero that it has already changes places with the one that goes; any other gets
    /// <paramref name="abilities"/> as its skills, in turn.
    /// </summary>
    /// <param name="ai">The AI.</param>
    /// <param name="hero">Which hero, by its place.</param>
    /// <param name="code">Its type; empty for none.</param>
    /// <param name="abilities">What such a hero can learn.</param>
    public static AiData Hero(AiData ai, int hero, string code, IReadOnlyList<string> abilities)
    {
        Line(hero, AiData.HeroCount);
        if (ai.Heroes[hero] == code)
        {
            return ai;
        }

        var other = code.Length == 0 ? -1 : ai.Heroes.IndexOf(code);
        var skills = ai.Skills.ToBuilder();
        for (var place = 0; place < AiData.HeroCount; place++)
        {
            var (here, there) = (SkillsAt(hero, place), SkillsAt(other, place));
            if (other >= 0)
            {
                (skills[here], skills[there]) = (skills[there], skills[here]);
            }
            else
            {
                skills[here] = InTurn(abilities);
            }
        }

        var heroes = other >= 0 ? ai.Heroes.SetItem(other, ai.Heroes[hero]) : ai.Heroes;
        return ai with { Heroes = heroes.SetItem(hero, code.Length == 0 ? "" : Code(code)), Skills = skills.ToImmutable() };
    }

    /// <summary>Says how often an order of the heroes comes. The others share what is left as they did.</summary>
    public static AiData Chance(AiData ai, int order, int chance)
    {
        Line(order, AiData.OrderCount);
        Number(chance, 0, 100);
        if (ai.Chances[order] == chance)
        {
            return ai;
        }

        var left = 100 - chance;
        var others = Enumerable.Range(0, AiData.OrderCount).Where(each => each != order).ToList();
        var before = others.Sum(each => ai.Chances[each]);

        // None of them came at all: the first one does now.
        var chances = ai.Chances.ToBuilder();
        chances[order] = chance;
        foreach (var each in others)
        {
            chances[each] = before == 0 ? 0 : ai.Chances[each] * left / before;
        }

        var most = others.MaxBy(each => ai.Chances[each]);
        chances[most] += 100 - chances.Sum();
        return ai with { Chances = chances.ToImmutable() };
    }

    /// <summary>Says what a hero learns at a level.</summary>
    public static AiData Skill(AiData ai, int hero, int place, int level, string code)
    {
        Line(hero, AiData.HeroCount);
        Line(place, AiData.HeroCount);
        Line(level, AiData.SkillCount);
        var at = SkillsAt(hero, place);
        return ai with { Skills = ai.Skills.SetItem(at, ai.Skills[at].SetItem(level, code.Length == 0 ? "" : Code(code))) };
    }

    /// <summary>Has a hero learn the same as when it is trained at another place.</summary>
    public static AiData SameSkills(AiData ai, int hero, int place, int from)
    {
        Line(hero, AiData.HeroCount);
        Line(place, AiData.HeroCount);
        Line(from, AiData.HeroCount);
        return ai with { Skills = ai.Skills.SetItem(SkillsAt(hero, place), ai.Skills[SkillsAt(hero, from)]) };
    }

    /// <summary>Adds a line to the building list, or changes one.</summary>
    public static AiData Build(AiData ai, int index, AiBuildLine line, bool add)
    {
        Town(line.Town);
        var code = line.Kind == AiBuildKind.Expansion ? AiCodes.Expansion : Code(line.Code);
        return ai with { Builds = Put(ai.Builds, index, add, old => new AiBuild(line.Kind, code, line.Town, old?.When ?? AiWhen.Any)) };
    }

    /// <summary>Adds a line to the harvesting list, or changes one.</summary>
    public static AiData Harvest(AiData ai, int index, AiHarvestLine line, bool add)
    {
        Town(line.Town);
        Number(line.Workers, AiHarvest.AllNotAttacking, AiRules.MostUnits);
        return ai with
        {
            Harvests = Put(ai.Harvests, index, add, old => new AiHarvest(line.Resource, line.Town, line.Workers, old?.When ?? AiWhen.Any)),
        };
    }

    /// <summary>Adds a line to the target list, or changes one.</summary>
    public static AiData Target(AiData ai, int index, AiTargetLine line, bool add)
    {
        var camp = line.Kind == AiTargetKind.CreepCamp;
        if (camp)
        {
            Number(line.From, 0, AiRules.MostUnits);
            Number(line.To, line.From, AiRules.MostUnits);
        }

        return ai with
        {
            Targets = Put(ai.Targets, index, add, old => new AiTarget(
                line.Kind, old?.When ?? AiWhen.Any, camp ? line.From : 0, camp ? line.To : 0, camp && line.Flyers)),
        };
    }

    /// <summary>Adds a group with nothing in it.</summary>
    public static AiData NewGroupAt(AiData ai, int index) => ai with
    {
        Groups = Put(ai.Groups, index, true, _ => new AiGroup(NextGroup(ai), NewGroup, [])),
    };

    /// <summary>Gives a group another name.</summary>
    public static AiData GroupName(AiData ai, int index, string name) =>
        ai with { Groups = Put(ai.Groups, index, false, old => old! with { Name = OneLine(name) }) };

    /// <summary>Adds units to a group, or changes some.</summary>
    public static AiData Unit(AiData ai, int group, int index, AiUnitLine line, bool add)
    {
        Code(line.Code);
        Number(line.Min, AiGroupUnit.All, AiRules.MostUnits);
        Number(line.Max, AiGroupUnit.All, AiRules.MostUnits);
        if (line is { Min: >= 0, Max: >= 0 })
        {
            Number(line.Max, line.Min, AiRules.MostUnits);
        }

        return ai with
        {
            Groups = Put(ai.Groups, group, false, old => old! with
            {
                Units = Put(old.Units, index, add, unit => new AiGroupUnit(line.Code, line.Min, line.Max, unit?.When ?? AiWhen.Any)),
            }),
        };
    }

    /// <summary>Adds a wave, or changes one.</summary>
    public static AiData Wave(AiData ai, int index, AiWaveLine line, bool add)
    {
        Group(ai, line.Group);
        Number(line.Delay, 0, AiRules.MostSeconds);
        return ai with { Waves = Put(ai.Waves, index, add, _ => new AiWave(line.Group, line.Delay)) };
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
            RepeatedWaves = Number(repeatedWaves ?? ai.RepeatedWaves, 0, AiRules.MostUnits),
            MinimumForces = minimumForces ?? ai.MinimumForces,
            InitialDelay = Number(initialDelay ?? ai.InitialDelay, 0, AiRules.MostSeconds),
        };
    }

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

    /// <summary>
    /// Takes lines out of a list. The waves of a group go with it, and one that the AI waits for before it attacks is then no more than
    /// its first hero. A line whose condition goes counts always.
    /// </summary>
    public static AiData Remove(AiData ai, AiPlace place, IReadOnlyCollection<int> indexes)
    {
        var after = InList(ai, place, new Without(indexes));
        return place.List switch
        {
            AiList.Groups => after with
            {
                Waves = after.Waves.RemoveAll(wave => IsGone(wave.Group)),
                MinimumForces = IsGone(after.MinimumForces) ? AiCodes.FirstHeroOnly : after.MinimumForces,
            },
            AiList.Conditions => after with
            {
                Builds = [.. after.Builds.Select(line => line with { When = Kept(line.When) })],
                Harvests = [.. after.Harvests.Select(line => line with { When = Kept(line.When) })],
                Targets = [.. after.Targets.Select(line => line with { When = Kept(line.When) })],
                Groups =
                [
                    .. after.Groups.Select(group =>
                        group with { Units = [.. group.Units.Select(unit => unit with { When = Kept(unit.When) })] }),
                ],
            },
            _ => after,
        };

        // A file can have waves of a group that it never had: those stay.
        bool IsGone(int group) => ai.Groups.Exists(each => each.Id == group) && !after.Groups.Exists(each => each.Id == group);

        AiWhen Kept(AiWhen when) =>
            ai.Conditions.Exists(each => each.Id == when.Condition) && !after.Conditions.Exists(each => each.Id == when.Condition)
                ? AiWhen.Any
                : when;
    }

    /// <summary>Puts lines of a list together before another one, in the order they have.</summary>
    /// <param name="ai">The AI.</param>
    /// <param name="place">The list.</param>
    /// <param name="indexes">The lines.</param>
    /// <param name="to">The place they go to, counted with the lines where they are now.</param>
    public static AiData Move(AiData ai, AiPlace place, IReadOnlyCollection<int> indexes, int to) =>
        InList(ai, place, new Moved(indexes, to));

    /// <summary>
    /// Puts copies of lines after the last of them. A group's copy is another group, with no waves, and a condition's another condition,
    /// with a name of its own, that no line has.
    /// </summary>
    public static AiData Copy(AiData ai, AiPlace place, IReadOnlyCollection<int> indexes)
    {
        var after = InList(ai, place, new Copied(indexes));
        if (place.List is not (AiList.Groups or AiList.Conditions) || indexes.Count == 0)
        {
            return after;
        }

        for (var index = indexes.Max() + 1; index <= indexes.Max() + indexes.Count; index++)
        {
            after = place.List == AiList.Groups
                ? after with { Groups = Put(after.Groups, index, false, group => group! with { Id = NextGroup(after) }) }
                : after with
                {
                    Conditions = Put(after.Conditions, index, false, condition =>
                        condition! with { Id = NextCondition(after), Name = FreeName(after, condition.Name) }),
                };
        }

        return after;
    }

    /// <summary>The place in <see cref="AiData.Skills"/> of what a hero learns when it is trained first, second or third.</summary>
    public static int SkillsAt(int hero, int place) => (hero * AiData.HeroCount) + place;

    private static int NextGroup(AiData ai) => ai.Groups.Select(group => group.Id).DefaultIfEmpty(-1).Max() + 1;

    private static int NextCondition(AiData ai) => ai.Conditions.Select(condition => condition.Id).DefaultIfEmpty(-1).Max() + 1;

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

    // The three normal skills in turn, and the ultimate at the first level it can be learned at.
    private static ImmutableList<string> InTurn(IReadOnlyList<string> abilities)
    {
        const int Ultimate = 5;
        if (abilities.Count == 0)
        {
            return [.. Enumerable.Repeat("", AiData.SkillCount)];
        }

        var normal = abilities.Take(Math.Max(1, Math.Min(3, abilities.Count - 1))).ToList();
        return [.. Enumerable.Range(0, AiData.SkillCount).Select(level => level == Ultimate && abilities.Count > normal.Count
            ? abilities[normal.Count]
            : normal[(level > Ultimate ? level - 1 : level) % normal.Count])];
    }

    private static ImmutableList<T> Put<T>(ImmutableList<T> list, int index, bool add, Func<T?, T> make)
        where T : class
    {
        Line(index, add ? list.Count + 1 : list.Count);
        return add ? list.Insert(index, make(null)) : list.SetItem(index, make(list[index]));
    }

    private static AiData InList(AiData ai, AiPlace place, IChange change) => place.List switch
    {
        AiList.Builds => ai with { Builds = change.Of(ai.Builds) },
        AiList.Harvests => ai with { Harvests = change.Of(ai.Harvests) },
        AiList.Targets => ai with { Targets = change.Of(ai.Targets) },
        AiList.Groups => ai with { Groups = change.Of(ai.Groups) },
        AiList.Waves => ai with { Waves = change.Of(ai.Waves) },
        AiList.Conditions => ai with { Conditions = change.Of(ai.Conditions) },
        _ => ai with { Groups = Put(ai.Groups, place.Group, false, group => group! with { Units = change.Of(group.Units) }) },
    };

    // A type is kept by its four letters.
    private static string Code(string code) => code.Length == 4 && code.All(char.IsAscii)
        ? code
        : throw Bad(Texts.Get("ai.badCode", ("code", code)));

    private static string OneLine(string name) =>
        name.AsSpan().ContainsAny('\r', '\n', '\0') ? throw Bad(Texts.Get("ai.badName")) : name;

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

    private static void Line(int index, int count)
    {
        if (index < 0 || index >= count)
        {
            throw new RefusedException(AiError.NoLine, Texts.Get("ai.noLine"));
        }
    }

    private static RefusedException Bad(string text) => new(AiError.BadAiValue, text);

    // What can be done to a list of any lines.
    private interface IChange
    {
        ImmutableList<T> Of<T>(ImmutableList<T> list);
    }

    private sealed record Without(IReadOnlyCollection<int> Indexes) : IChange
    {
        public ImmutableList<T> Of<T>(ImmutableList<T> list)
        {
            foreach (var index in Indexes)
            {
                Line(index, list.Count);
            }

            return [.. list.Index().Where(line => !Indexes.Contains(line.Index)).Select(line => line.Item)];
        }
    }

    private sealed record Copied(IReadOnlyCollection<int> Indexes) : IChange
    {
        public ImmutableList<T> Of<T>(ImmutableList<T> list)
        {
            foreach (var index in Indexes)
            {
                Line(index, list.Count);
            }

            return Indexes.Count == 0 ? list : list.InsertRange(Indexes.Max() + 1, Indexes.Distinct().Order().Select(index => list[index]));
        }
    }

    private sealed record Moved(IReadOnlyCollection<int> Indexes, int To) : IChange
    {
        public ImmutableList<T> Of<T>(ImmutableList<T> list)
        {
            Line(To, list.Count + 1);
            foreach (var index in Indexes)
            {
                Line(index, list.Count);
            }

            var (moved, before, after) = (new List<T>(), new List<T>(), new List<T>());
            foreach (var (index, line) in list.Index())
            {
                (Indexes.Contains(index) ? moved : index < To ? before : after).Add(line);
            }

            return [.. before, .. moved, .. after];
        }
    }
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

/// <summary>The lists of an AI.</summary>
public enum AiList
{
    /// <summary>What it builds.</summary>
    Builds,

    /// <summary>What its workers harvest.</summary>
    Harvests,

    /// <summary>What it attacks.</summary>
    Targets,

    /// <summary>The groups that attack.</summary>
    Groups,

    /// <summary>The units of one group.</summary>
    Units,

    /// <summary>The attacks.</summary>
    Waves,

    /// <summary>The conditions with a name.</summary>
    Conditions,
}

/// <summary>A list of an AI.</summary>
/// <param name="List">Which one.</param>
/// <param name="Group">The place of the group whose units it has, for <see cref="AiList.Units"/>.</param>
public sealed record AiPlace(AiList List, int Group = 0);
