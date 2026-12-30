namespace MoonwellEditor.Ai;

/// <summary>The functions for the heroes: which are trained, and what they learn.</summary>
internal sealed partial class AiScript
{
    private const string ChooseHeroSkill = $"""
        {AiLines.Rule}
        // Returns the hero skill for the given hero and level
        {AiLines.Rule}
        function ChooseHeroSkill takes nothing returns integer
            local integer curHero = GetHeroId()
            local integer level = GetHeroLevelAI()

            if (level > max_hero_level) then
                set max_hero_level = level
            endif

            if (curHero == hero_id) then
                return skills1[level]
            elseif (curHero == hero_id2) then
                return skills2[level]
            elseif (curHero == hero_id3) then
                return skills3[level]
            endif
            return 0
        endfunction

        """;

    private void SetHero()
    {
        Function("SetHero takes integer order, integer heroid returns nothing", "Stores hero ID and skills");

        // It stops at the first hero that is missing, as World Editor does: one that is trained at a later place is then none.
        var places = _ai.Heroes.TakeWhile(hero => hero.Length > 0).Count();
        for (var place = 0; place < places; place++)
        {
            _lines.Add($"    {IfAt(place)} (order == {place + 1}) then");
            _lines.Add($"        set {HeroVariable(place)} = heroid");
            SkillsOfEach(place);
        }

        if (places > 0)
        {
            _lines.Add("    endif");
        }

        EndFunction();
    }

    // What each hero learns when it is the one trained at a place.
    private void SkillsOfEach(int place)
    {
        var heroes = Enumerable.Range(0, AiData.HeroCount).Where(hero => _ai.Heroes[hero].Length > 0);
        foreach (var (index, hero) in heroes.Index())
        {
            _lines.Add($"        {IfAt(index)} (heroid == {TypeOf(_ai.Heroes[hero])}) then");
            foreach (var (level, skill) in _ai.Skills[(hero * AiData.HeroCount) + place].Index())
            {
                _lines.Add($"            set skills{place + 1}[{level + 1,2}] = {TypeOf(skill)}");
            }
        }

        _lines.Add("        endif");
    }

    private void SelectHeroes()
    {
        const int Always = 100;
        Function("SelectHeroes takes nothing returns nothing", "Selects hero IDs for three possible heroes");
        _lines.Add("    local integer roll = GetRandomInt(1,100)");
        var sum = 0;
        foreach (var (heroes, chance) in AiData.Orders.Zip(_ai.Chances).Where(order => order.Second > 0))
        {
            // The one that makes a hundred full needs no question.
            var first = sum == 0;
            sum += chance;
            var indent = "    ";
            if (!first || sum < Always)
            {
                _lines.Add(sum >= Always ? "    else" : $"    {(first ? "if" : "elseif")} (roll <= {sum}) then");
                indent += "    ";
            }

            foreach (var (place, hero) in heroes.Index().Where(each => _ai.Heroes[each.Item].Length > 0))
            {
                _lines.Add($"{indent}call SetHero( {place + 1}, {TypeOf(_ai.Heroes[hero])} )");
            }
        }

        if (sum > 0 && !_ai.Chances.Contains(Always))
        {
            _lines.Add("    endif");
        }

        EndFunction();
    }
}
