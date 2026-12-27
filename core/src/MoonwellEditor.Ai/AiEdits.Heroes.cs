using System.Collections.Immutable;

namespace MoonwellEditor.Ai;

/// <summary>What a user does to its heroes.</summary>
internal static partial class AiEdits
{
    /// <summary>
    /// Changes one of its heroes. A hero that it has already changes places with the one that goes; any other gets
    /// <paramref name="abilities"/> as its skills, in turn.
    /// </summary>
    /// <param name="ai">The AI.</param>
    /// <param name="hero">Which hero, by its place.</param>
    /// <param name="code">Its type; empty for none.</param>
    /// <param name="abilities">What such a hero can learn.</param>
    public static AiData Hero(AiData ai, int hero, string code, HeroAbilities abilities)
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

    /// <summary>The place in <see cref="AiData.Skills"/> of what a hero learns when it is trained first, second or third.</summary>
    public static int SkillsAt(int hero, int place) => (hero * AiData.HeroCount) + place;

    // The first three normal skills in turn, and an ultimate at the first level it can be learned at. A hero with nothing but ultimates
    // has those in turn.
    private static ImmutableList<string> InTurn(HeroAbilities abilities)
    {
        var (normal, ultimates) = abilities.Normal.Count > 0 ? (abilities.Normal, abilities.Ultimates) : (abilities.Ultimates, []);
        if (normal.Count == 0)
        {
            return [.. Enumerable.Repeat("", AiData.SkillCount)];
        }

        var skills = Enumerable.Range(0, AiData.SkillCount).Select(turn => normal[turn % Math.Min(3, normal.Count)]);
        return ultimates.Count > 0
            ? [.. skills.Take(HeroAbilities.UltimateLevel - 1), ultimates[^1], .. skills.Skip(HeroAbilities.UltimateLevel - 1).SkipLast(1)]
            : [.. skills];
    }
}
