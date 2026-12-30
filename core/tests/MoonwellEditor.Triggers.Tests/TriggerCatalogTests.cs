using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Triggers.Tests;

public sealed class TriggerCatalogTests
{
    private static TriggerCatalog Catalog => InstallCatalog.Catalog;

    [InstallFact]
    public void The_games_file_is_read_with_its_repeated_line()
    {
        Assert.NotEmpty(Catalog.Functions);
        Assert.Single(Catalog.Presets, preset => preset.Key == "UnitOrderChallengingCall");
    }

    // Some strings of the game name another one.
    [InstallFact]
    public void No_name_is_the_key_of_a_string()
    {
        Assert.Equal(("Attack Type", "Combat Sound"), (Catalog.Type("attacktype")!.Title, Catalog.Type("weapontype")!.Title));

        var names = Catalog.Types.Select(type => type.Title)
            .Concat(Catalog.Presets.Select(preset => preset.Title))
            .Concat(Catalog.Functions.SelectMany(function => new[] { function.Title, function.Category?.Title ?? "" }));
        Assert.DoesNotContain(names, name => name.StartsWith("WESTRING_", StringComparison.Ordinal));
    }

    [Fact]
    public void A_game_without_the_list_is_refused()
    {
        var refused = Assert.Throws<RefusedException>(() => new TriggerCatalog(_ => null));

        Assert.Equal(TriggersError.NoCatalog, refused.Code);
    }

    [InstallFact]
    public void A_sentence_is_its_text_and_arguments_in_order()
    {
        var periodic = Catalog.Function(FunctionKind.Event, "TriggerRegisterTimerEventPeriodic")!;

        Assert.Equal("Periodic Event", periodic.Title);
        Assert.Equal(["real"], periodic.Arguments);
        Assert.Equal(
            [new SentencePart("Every "), new SentencePart("Time", 0), new SentencePart(" seconds of game time")],
            periodic.Sentence);
        Assert.Equal("TC_TIME", periodic.Category!.Key);
    }

    [InstallFact]
    public void A_sentence_that_starts_with_its_title_drops_it()
    {
        var set = Catalog.Function(FunctionKind.Action, "SetVariable")!;

        Assert.Equal("Set ", set.Sentence[0].Text);
        Assert.Equal(0, set.Sentence[1].Argument);
    }

    [InstallFact]
    public void A_sentence_that_starts_with_its_title_before_an_argument_drops_it()
    {
        const string key = "_TriggerRegisterTimerEventPeriodic_Parameters=";
        var text = Encoding.UTF8.GetString(InstallCatalog.File(@"UI\TriggerData.txt")!);
        var changed = Regex.Replace(text, "(?m)^" + key + @"[^\r\n]*", key + "\"Periodic Event\",~Time");
        Assert.NotEqual(text, changed);

        var catalog = new TriggerCatalog(path =>
            path == @"UI\TriggerData.txt" ? Encoding.UTF8.GetBytes(changed) : InstallCatalog.File(path));

        Assert.Equal(
            [new SentencePart("Time", 0)],
            catalog.Function(FunctionKind.Event, "TriggerRegisterTimerEventPeriodic")!.Sentence);
    }

    [InstallFact]
    public void Each_argument_shows_once_in_its_sentence()
    {
        var wrong = Catalog.Functions
            .Where(function => function.Sentence.Count(part => part.Argument != null) != function.Arguments.Count)
            .Select(function => $"{function.Kind} {function.Name}: {function.Arguments.Count}");

        Assert.Empty(wrong);
    }

    // The script writes a condition of three arguments as "( a op b )" and any other by its own name.
    [InstallFact]
    public void Every_condition_of_three_arguments_is_a_comparison_and_none_has_another_name_in_the_script()
    {
        var conditions = Catalog.Functions.Where(function => function.Kind == FunctionKind.Condition).ToList();
        var wrong = conditions
            .Where(function => function.ScriptName != function.Name || (function.Arguments.Count == 3
                ? !function.Name.StartsWith("OperatorCompare", StringComparison.Ordinal)
                    || !function.Arguments[1].EndsWith("Operator", StringComparison.Ordinal)
                : function.Name is not ("GetBooleanAnd" or "GetBooleanOr" or "AndMultiple" or "OrMultiple")))
            .Select(function => $"{function.Name}: {string.Join(", ", function.Arguments)}");

        Assert.NotEmpty(conditions);
        Assert.Empty(wrong);
    }

    [InstallFact]
    public void A_function_can_have_another_name_in_the_script()
    {
        Assert.Equal("BlzIsItemInBag", Catalog.Function(FunctionKind.Call, "IsItemInBag")!.ScriptName);
        Assert.Equal("ForForce", Catalog.Function(FunctionKind.Action, "ForForceMultiple")!.ScriptName);
        Assert.Equal("CreateNUnitsAtLoc", Catalog.Function(FunctionKind.Action, "CreateNUnitsAtLoc")!.ScriptName);
    }

    [InstallFact]
    public void A_presets_title_is_World_Editors()
    {
        var red = Catalog.Preset("Player00")!;

        Assert.Equal("player", red.Type);
        Assert.Equal("Player 1 (Red)", red.Title);
    }

    [InstallFact]
    public void Types_keep_the_order_of_the_variables_dialog()
    {
        var names = Catalog.Types.Select(type => type.Key).ToList();

        Assert.True(names.IndexOf("abilcode") < names.IndexOf("ability"));
        Assert.True(names.IndexOf("ability") < names.IndexOf("attacktype"));
        Assert.Equal("integer", Catalog.Type("unitcode")!.Base);
    }

    [InstallFact]
    public void A_category_gives_its_title_and_icon()
    {
        var unit = Catalog.Categories.Single(category => category.Key == "TC_UNIT");

        Assert.Equal("Unit", unit.Title);
        Assert.EndsWith("Actions-Unit.blp", unit.Icon);
        Assert.NotNull(InstallCatalog.File(unit.Icon));
        Assert.True(unit.Shown);
    }

    [InstallFact]
    public void Every_function_is_in_a_category()
    {
        Assert.DoesNotContain(Catalog.Functions, function => function.Category == null && function.Kind != FunctionKind.Call);
    }

    [InstallFact]
    public void A_hint_comes_from_the_trigger_strings()
    {
        Assert.StartsWith(
            "The facing angle is expected in degrees", Catalog.Function(FunctionKind.Action, "CreateNUnitsAtLoc")!.Hint);
    }

    // As "Random Item-Type Of Class With Filter" has it.
    [Fact]
    public void A_text_of_a_comma_between_two_arguments_is_part_of_the_sentence()
    {
        var catalog = MadeCatalog.Of(
            """
            [TriggerTypes]
            integer=0,1,1,Integer
            [TriggerCalls]
            RandomItem=1,1,integer,integer,integer
            _RandomItem_Parameters="Random level ",~Level,", ",~Class,",",~Kind," item-type"
            """);

        Assert.Equal(
            [
                new SentencePart("Random level "), new SentencePart("Level", 0), new SentencePart(", "), new SentencePart("Class", 1),
                new SentencePart(","), new SentencePart("Kind", 2), new SentencePart(" item-type"),
            ],
            catalog.Function(FunctionKind.Call, "RandomItem")!.Sentence);
    }
}
