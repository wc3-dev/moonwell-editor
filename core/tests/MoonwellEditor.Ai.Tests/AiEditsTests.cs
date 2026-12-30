namespace MoonwellEditor.Ai.Tests;

/// <summary>What a user does to an AI.</summary>
public sealed class AiEditsTests
{
    private static readonly AiPlace Builds = new(AiList.Builds);
    private static readonly AiPlace Groups = new(AiList.Groups);

    // What World Editor gives a new Human AI: a town hall and five peasants, one group and one wave.
    private readonly AiData _human = New(AiRace.Human);

    [Fact]
    public void A_new_AI_is_World_Editors()
    {
        Assert.Equal(Enum.GetValues<AiRace>(), Enum.GetValues<AiRace>().Select(race => New(race).Race));
        Assert.Equal(["Ekee", "Emoo", "Edem"], New(AiRace.NightElf).Heroes);
        Assert.Equal(("uaco", "ugho", "unpl", "ugol"), Roles(New(AiRace.Undead)));
    }

    [Fact]
    public void Each_line_of_the_building_list_asks_for_one_more_where_it_is()
    {
        var ai = _human with { Builds = [] };
        foreach (var (code, town) in new[] { ("htow", 0), ("htow", -1), ("", -1), ("htow", -1), ("htow", 0), ("hpea", 1), ("hpea", -3) })
        {
            var kind = code == "" ? AiBuildKind.Expansion : AiBuildKind.Unit;
            ai = AiEdits.Build(ai, ai.Builds.Count, new AiBuildLine(kind, code, town), add: true);
        }

        Assert.Equal([1, 2, 3, 4, 2, 1, 1], AiCounts.Of(ai)); // as World Editor's script has it
        Assert.Equal(AiCodes.Expansion, ai.Builds[2].Code);
    }

    [Fact]
    public void Lines_go_together_before_another_one()
    {
        var ai = _human with { Builds = [.. "abcde".Select(letter => new AiBuild(AiBuildKind.Unit, $"{letter}000", -1, AiWhen.Any))] };
        string Moved(int[] lines, int to) => string.Concat(AiEdits.Move(ai, Builds, lines, to).Builds.Select(line => line.Code[0]));

        Assert.Equal("bcade", Moved([0], 3));
        Assert.Equal("dabce", Moved([3], 0));
        Assert.Equal("bdace", Moved([1, 3], 0));
        Assert.Equal("acebd", Moved([3, 1], 5));
        Assert.Equal("abcde", Moved([1], 1));
        Assert.Equal(AiError.NoLine, Refused(() => AiEdits.Move(ai, Builds, [5], 0)));
        Assert.Equal("bde", string.Concat(AiEdits.Remove(ai, Builds, [0, 2]).Builds.Select(line => line.Code[0])));
    }

    [Fact]
    public void Copies_come_after_the_last_of_the_lines()
    {
        var ai = AiEdits.When(_human with { Conditions = [new AiCondition(4, "Rich", null)] }, Builds, 0, 4);

        Assert.Equal(["htow", "hpea", "hpea", "htow", "hpea"], AiEdits.Copy(ai, Builds, [2, 0]).Builds.Take(5).Select(line => line.Code));
        Assert.Equal(4, AiEdits.Copy(ai, Builds, [2, 0]).Builds[3].When.Condition);

        // A group's copy is another group.
        ai = AiEdits.Copy(AiEdits.NewGroupAt(ai, 1), Groups, [0]);
        Assert.Equal([0, 2, 1], ai.Groups.Select(group => group.Id));
        Assert.Equal(ai.Groups[0].Units, ai.Groups[1].Units);
    }

    [Fact]
    public void A_line_that_is_named_twice_is_copied_once()
    {
        var ai = AiEdits.NewGroupAt(_human, 1);

        var copied = AiEdits.Copy(ai, Groups, [0, 0]);

        Assert.Equal([ai.Groups[0].Id, 2, ai.Groups[1].Id], copied.Groups.Select(group => group.Id));
        Assert.Equal(3, AiEdits.Copy(ai, Groups, [1, 1]).Groups.Count);
    }

    [Fact]
    public void No_more_waves_come_again_than_there_are()
    {
        var waves = new AiPlace(AiList.Waves);
        var ai = AiEdits.NewGroupAt(_human with { Waves = [], RepeatedWaves = 0 }, 0);
        var (one, other) = (ai.Groups[0].Id, ai.Groups[1].Id);
        ai = AiEdits.Wave(ai, 0, new AiWaveLine(one, 10), add: true);
        ai = AiEdits.Wave(ai, 1, new AiWaveLine(other, 10), add: true);

        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Attack(ai, 3, null, null)));
        ai = AiEdits.Attack(ai, 2, null, null);

        Assert.Equal(1, AiEdits.Remove(ai, waves, [0]).RepeatedWaves);
        Assert.Equal(1, AiEdits.Remove(ai, Groups, [0]).RepeatedWaves);
        Assert.Equal(2, AiEdits.Remove(ai, Builds, [0]).RepeatedWaves);
    }

    [Fact]
    public void A_hero_with_many_skills_learns_its_ultimate()
    {
        var ai = AiEdits.Hero(_human with { Heroes = ["", "", ""] }, 0, "Hpal", new(["A001", "A002", "A003", "A004"], ["AUlt"]));

        Assert.Equal(["A001", "A002", "A003", "A001", "A002", "AUlt", "A003"], ai.Skills[AiEdits.SkillsAt(0, 0)].Take(7));
    }

    [Theory]
    [InlineData("A,B,C", "", "A,B,C,A,B,C,A,B,C,A")]
    [InlineData("A,B", "", "A,B,A,B,A,B,A,B,A,B")]
    [InlineData("A,B", "U,V", "A,B,A,B,A,V,B,A,B,A")]
    [InlineData("", "U", "U,U,U,U,U,U,U,U,U,U")]
    [InlineData("", "", ",,,,,,,,,")]
    public void A_hero_without_an_ultimate_or_with_two_learns_them_when_it_can(string normal, string ultimates, string learns)
    {
        var ai = AiEdits.Hero(_human, 0, "Hblm", new(Codes(normal), Codes(ultimates)));

        Assert.Equal(learns.Split(','), ai.Skills[0].Select(code => code.TrimStart('0')));

        static string[] Codes(string names) => [.. names.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(name => name.PadLeft(4, '0'))];
    }

    [Theory]
    [InlineData("a'b\n")]
    [InlineData("\0\0\0\0")]
    [InlineData("ab\"c")]
    [InlineData("ab c")]
    public void A_type_is_four_letters_that_a_script_can_have(string code) =>
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Build(_human, 0, new AiBuildLine(AiBuildKind.Unit, code, 0), add: true)));

    [Fact]
    public void A_name_has_whole_letters()
    {
        Assert.Equal("Zug \U0001F600 \uFFFD", AiEdits.Name(_human, "Zug \U0001F600 \uFFFD").Name);
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Name(_human, "\uD83D")));
    }

    [Fact]
    public void A_line_that_changes_keeps_its_condition()
    {
        var ai = _human with { Conditions = [new AiCondition(4, "Rich", null)] };
        ai = AiEdits.When(ai, Builds, 1, 4);
        ai = AiEdits.Build(ai, 1, new AiBuildLine(AiBuildKind.Upgrade, "Rhme", 0), add: false);

        Assert.Equal(new AiBuild(AiBuildKind.Upgrade, "Rhme", 0, new AiWhen(4)), ai.Builds[1]);
        Assert.Equal(AiWhen.Any, AiEdits.When(ai, Builds, 1, AiWhen.Always).Builds[1].When);
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.When(ai, Builds, 1, 5)));
        Assert.Equal(new AiWhen(4), AiEdits.When(ai, new AiPlace(AiList.Units, 0), 2, 4).Groups[0].Units[2].When);
    }

    [Fact]
    public void The_chances_of_the_orders_are_always_a_hundred()
    {
        var ai = _human with { Chances = [50, 10, 10, 10, 10, 10] };

        Assert.Equal([20, 16, 16, 16, 16, 16], AiEdits.Chance(ai, 0, 20).Chances);
        Assert.Equal([100, 0, 0, 0, 0, 0], AiEdits.Chance(ai, 0, 100).Chances);
        Assert.Equal([60, 0, 0, 0, 0, 40], AiEdits.Chance(AiEdits.Chance(ai, 0, 100), 5, 40).Chances);
        for (var chance = 0; chance <= 100; chance++)
        {
            Assert.All(Enumerable.Range(0, 6), order =>
            {
                var after = AiEdits.Chance(ai, order, chance).Chances;
                Assert.Equal((chance, 100, true), (after[order], after.Sum(), after.All(each => each >= 0)));
            });
        }

        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Chance(ai, 0, 101)));
    }

    [Fact]
    public void A_new_hero_learns_its_skills_in_turn_and_its_ultimate_at_the_sixth_level()
    {
        var ai = AiEdits.Hero(_human, 1, "Hblm", new(["AHfs", "AHbn", "AHdr"], ["AHpx"]));

        Assert.Equal(["Hpal", "Hblm", "Hmkg"], ai.Heroes);
        Assert.Equal(
            ["AHfs", "AHbn", "AHdr", "AHfs", "AHbn", "AHpx", "AHdr", "AHfs", "AHbn", "AHdr"], ai.Skills[AiEdits.SkillsAt(1, 2)]);

        // World Editor gives a new AI's heroes the same.
        var paladin = AiEdits.Hero(AiEdits.Hero(_human, 0, "", HeroAbilities.None), 0, "Hpal", new(["AHhb", "AHds", "AHad"], ["AHre"]));
        Assert.Equal(_human.Skills[0], paladin.Skills[0]);
    }

    [Fact]
    public void A_hero_that_is_there_already_changes_places()
    {
        var ai = AiEdits.Hero(_human, 0, "Hmkg", HeroAbilities.None);

        Assert.Equal(["Hmkg", "Hamg", "Hpal"], ai.Heroes);
        Assert.Equal(_human.Skills[AiEdits.SkillsAt(2, 1)], ai.Skills[AiEdits.SkillsAt(0, 1)]);
        Assert.Equal(_human.Skills[AiEdits.SkillsAt(0, 1)], ai.Skills[AiEdits.SkillsAt(2, 1)]);
    }

    [Fact]
    public void The_waves_of_a_group_go_with_it()
    {
        var ai = AiEdits.NewGroupAt(_human, 1);
        Assert.Equal([0, 1], ai.Groups.Select(group => group.Id));
        ai = AiEdits.Unit(ai, 1, 0, new AiUnitLine("hfoo", 2, AiGroupUnit.All), add: true);
        ai = AiEdits.Wave(ai, 1, new AiWaveLine(1, 90), add: true);
        ai = AiEdits.Attack(ai, 2, 1, null);

        var after = AiEdits.Remove(ai, Groups, [1]);

        Assert.Equal([new AiWave(0, 0)], after.Waves);
        Assert.Equal(AiCodes.FirstHeroOnly, after.MinimumForces);
        Assert.Equal(0, AiEdits.Remove(AiEdits.Attack(ai, null, 0, null), Groups, [1]).MinimumForces);
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Wave(after, 0, new AiWaveLine(1, 0), add: true)));
    }

    [Fact]
    public void A_wave_of_a_group_that_is_not_there_can_get_another_delay()
    {
        var ai = _human with { Waves = [new AiWave(9, 5)] };

        Assert.Equal([new AiWave(9, 30)], AiEdits.Wave(ai, 0, new AiWaveLine(9, 30), add: false).Waves);
        Assert.Equal([new AiWave(0, 5)], AiEdits.Wave(ai, 0, new AiWaveLine(0, 5), add: false).Waves);
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Wave(ai, 0, new AiWaveLine(8, 5), add: false)));
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Wave(ai, 0, new AiWaveLine(9, 5), add: true)));
    }

    [Fact]
    public void Another_race_starts_over_but_keeps_what_does_not_depend_on_it()
    {
        var ai = _human with { Name = "Mine", Options = AiOptions.Melee, Conditions = [new AiCondition(0, "Rich", null)] };

        var orc = AiEdits.Race(ai, New(AiRace.Orc));

        Assert.Equal(("Mine", AiOptions.Melee, 1), (orc.Name, orc.Options, orc.Conditions.Count));
        Assert.Equal(["Obla", "Ofar", "Otch"], orc.Heroes);
        Assert.Same(ai, AiEdits.Race(ai, _human));
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Role(orc, AiRole.Hall, "htow")));
        Assert.Equal("ogre", AiEdits.Role(New(AiRace.Custom), AiRole.Hall, "ogre").Hall);
    }

    // World Editor saved each after it had changed the race of the one before.
    [InstallTheory]
    [InlineData("11", "12", AiRace.Custom)]
    [InlineData("12", "13", AiRace.Undead)]
    [InlineData("13", "14", AiRace.Orc)]
    public void Another_race_leaves_the_same_as_in_World_Editor(string before, string after, AiRace race)
    {
        var ai = AiFile.Read(Fixtures.Bytes($"we-ai/{before}.wai"), InstallAis.Catalog);

        var other = AiEdits.Race(ai, NewAi.Of(race, InstallAis.Catalog));

        Assert.Equal(Fixtures.Bytes($"we-ai/{after}.wai"), AiFile.Write(other));
    }

    [Fact]
    public void The_targets_stay_with_another_race_and_the_attacks_with_a_custom_one()
    {
        var ai = AiEdits.Attack(AiEdits.NewGroupAt(_human, 1) with { Waves = [new AiWave(1, 5), new AiWave(0, 9)] }, 1, 1, 45) with
        {
            Targets = [new AiTarget(AiTargetKind.AnyTown, AiWhen.Any)],
        };

        var orc = AiEdits.Race(ai, New(AiRace.Orc));
        var custom = AiEdits.Race(ai, New(AiRace.Custom));

        Assert.Equal((ai.Targets, New(AiRace.Orc).Waves.Count, 0), (orc.Targets, orc.Waves.Count, orc.InitialDelay));
        Assert.Equal((ai.Targets, ai.Groups, ai.Waves), (custom.Targets, custom.Groups, custom.Waves));
        Assert.Equal((1, 1, 45), (custom.RepeatedWaves, custom.MinimumForces, custom.InitialDelay));
    }

    // A file can name a group or a condition that it does not have.
    [Fact]
    public void A_new_group_or_condition_is_none_that_something_names_already()
    {
        var ai = _human with { Waves = [new AiWave(0, 0), new AiWave(1, 5)], MinimumForces = 2 };
        Assert.Equal([0, 3], AiEdits.NewGroupAt(ai, 1).Groups.Select(group => group.Id));
        Assert.Equal([0, 3], AiEdits.Copy(ai, Groups, [0]).Groups.Select(group => group.Id));
        Assert.Equal([0, 1], AiEdits.NewGroupAt(_human, 1).Groups.Select(group => group.Id));

        var line = _human.Builds[0];
        var asks = _human with { Builds = [line with { When = new AiWhen(0, null) }], Targets = [new AiTarget(AiTargetKind.AnyTown, new AiWhen(1, null))] };
        Assert.Equal(2, Assert.Single(AiEdits.NewConditionAt(asks, 0, null).Conditions).Id);
        Assert.Equal(0, Assert.Single(AiEdits.NewConditionAt(_human, 0, null).Conditions).Id);
    }

    [Fact]
    public void What_an_AI_cannot_have_is_refused()
    {
        Assert.All(
            new Action[]
            {
                () => AiEdits.Name(_human, "Two\nlines"),
                () => AiEdits.Build(_human, 0, new AiBuildLine(AiBuildKind.Unit, "hf", 0), add: true),
                () => AiEdits.Build(_human, 0, new AiBuildLine(AiBuildKind.Unit, "hfoo", 12), add: true),
                () => AiEdits.Harvest(_human, 0, new AiHarvestLine(AiResource.Gold, 0, -3), add: true),
                () => AiEdits.Target(_human, 0, new AiTargetLine(AiTargetKind.CreepCamp, 5, 4, false), add: true),
                () => AiEdits.Unit(_human, 0, 0, new AiUnitLine("hfoo", 3, 2), add: true),
                () => AiEdits.Attack(_human, null, 7, null),
            },
            edit => Assert.Equal(AiError.BadAiValue, Refused(edit)));
        Assert.Equal(AiError.NoLine, Refused(() => AiEdits.Build(_human, 6, new AiBuildLine(AiBuildKind.Unit, "hfoo", 0), add: false)));

        // A target that is no camp has no strength.
        Assert.Equal(
            new AiTarget(AiTargetKind.AnyTown, AiWhen.Any),
            AiEdits.Target(_human, 0, new AiTargetLine(AiTargetKind.AnyTown, 1, 2, true), add: true).Targets[0]);
    }

    private static AiData New(AiRace race) => NewAi.Of(race, NoFunctions.Catalog);

    private static (string Gold, string Lumber, string Hall, string Mine) Roles(AiData ai) => (ai.GoldWorker, ai.LumberWorker, ai.Hall, ai.Mine);

    private static AiError Refused(Action edit) => (AiError)Assert.Throws<RefusedException>(edit).Code;
}
