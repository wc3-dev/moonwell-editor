using System.Collections.Immutable;

namespace MoonwellEditor.Ai;

/// <summary>What a user does to the lines of its lists.</summary>
internal static partial class AiEdits
{
    /// <summary>What World Editor calls a group until it gets a name.</summary>
    private const string NewGroup = "Untitled Attack Group";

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

    /// <summary>Adds a wave, or changes one. One of a group that is not there, as a file can have it, keeps that until it gets another.</summary>
    public static AiData Wave(AiData ai, int index, AiWaveLine line, bool add)
    {
        Number(line.Delay, 0, AiRules.MostSeconds);
        return ai with
        {
            Waves = Put(ai.Waves, index, add, old =>
            {
                if (old?.Group != line.Group)
                {
                    Group(ai, line.Group);
                }

                return new AiWave(line.Group, line.Delay);
            }),
        };
    }

    /// <summary>
    /// Takes lines out of a list. The waves of a group go with it, and one that the AI waits for before it attacks is then no more than
    /// its first hero. No more waves come again than are left. A line whose condition goes counts always.
    /// </summary>
    public static AiData Remove(AiData ai, AiPlace place, IReadOnlyCollection<int> indexes)
    {
        var after = InList(ai, place, new Without(indexes));
        return place.List switch
        {
            AiList.Groups => Repeating(after with
            {
                Waves = after.Waves.RemoveAll(wave => IsGone(wave.Group)),
                MinimumForces = IsGone(after.MinimumForces) ? AiCodes.FirstHeroOnly : after.MinimumForces,
            }),
            AiList.Waves => Repeating(after),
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

        static AiData Repeating(AiData ai) => ai with { RepeatedWaves = Math.Min(ai.RepeatedWaves, ai.Waves.Count) };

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

        var first = indexes.Max() + 1;
        for (var index = first; index < first + indexes.Distinct().Count(); index++)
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

    private static int NextGroup(AiData ai) =>
        Next(ai.Groups.Select(group => group.Id), [ai.MinimumForces, .. ai.Waves.Select(wave => wave.Group)]);

    // The number after the highest there is, but none that the file names although nothing has it: that would come to mean the new one.
    private static int Next(IEnumerable<int> there, IReadOnlyCollection<int> named)
    {
        var next = there.DefaultIfEmpty(-1).Max() + 1;
        while (named.Contains(next))
        {
            next++;
        }

        return next;
    }

    private static ImmutableList<T> Put<T>(ImmutableList<T> list, int index, bool add, Func<T?, T> make)
        where T : class
    {
        Line(index, add ? list.Count + 1 : list.Count);
        return add ? list.Insert(index, make(null)) : list.SetItem(index, make(list[index]));
    }

    private static AiData InList(AiData ai, AiPlace place, ListChange change) => place.List switch
    {
        AiList.Builds => ai with { Builds = change.Of(ai.Builds) },
        AiList.Harvests => ai with { Harvests = change.Of(ai.Harvests) },
        AiList.Targets => ai with { Targets = change.Of(ai.Targets) },
        AiList.Groups => ai with { Groups = change.Of(ai.Groups) },
        AiList.Waves => ai with { Waves = change.Of(ai.Waves) },
        AiList.Conditions => ai with { Conditions = change.Of(ai.Conditions) },
        _ => ai with { Groups = Put(ai.Groups, place.Group, false, group => group! with { Units = change.Of(group.Units) }) },
    };
}
