using War3Net.Build.Script;

namespace MoonwellEditor.Ai.Tests;

/// <summary>The conditions of an AI, those with a name and those of a line's own.</summary>
public sealed class AiConditionsTests
{
    private static readonly AiPlace Conditions = new(AiList.Conditions);
    private static readonly AiPlace Builds = new(AiList.Builds);

    private readonly AiData _ai = NewAi.Of(AiRace.Human, NoFunctions.Catalog);

    [Fact]
    public void Each_condition_has_a_name_that_no_other_has_in_the_script()
    {
        var ai = AiEdits.NewConditionAt(AiEdits.NewConditionAt(_ai, 0, null), 1, null);
        Assert.Equal(["Untitled Condition", "Untitled Condition 2"], Names(ai));
        Assert.Equal([0, 1], ai.Conditions.Select(condition => condition.Id));

        ai = AiEdits.ConditionName(ai, 0, "Much gold");
        Assert.Equal(["Much gold", "Untitled Condition 2"], Names(ai));
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.ConditionName(ai, 1, "Much_gold")));
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.ConditionName(ai, 1, "Two\nlines")));
        Assert.Equal(AiError.NoLine, Refused(() => AiEdits.ConditionName(ai, 2, "x")));

        ai = AiEdits.Copy(ai, Conditions, [0, 1]);
        Assert.Equal(["Much gold", "Untitled Condition 2", "Much gold 2", "Untitled Condition 2 2"], Names(ai));
        Assert.Equal([0, 1, 2, 3], ai.Conditions.Select(condition => condition.Id));
        Assert.Equal(["Untitled Condition 2 2", "Much gold"], Names(AiEdits.Remove(AiEdits.Move(ai, Conditions, [3], 0), Conditions, [2, 3])));
    }

    [Fact]
    public void A_line_whose_condition_goes_counts_always()
    {
        var units = new AiPlace(AiList.Units, 0);
        var ai = AiEdits.NewConditionAt(AiEdits.NewConditionAt(_ai, 0, null), 1, null);
        ai = AiEdits.When(AiEdits.When(AiEdits.When(ai, Builds, 0, 0), Builds, 1, 1), units, 2, 0);

        // A file can name a condition that it never had.
        ai = ai with { Harvests = ai.Harvests.SetItem(0, ai.Harvests[0] with { When = new AiWhen(9) }) };

        var after = AiEdits.Remove(ai, Conditions, [0]);

        Assert.Equal((AiWhen.Any, new AiWhen(1)), (after.Builds[0].When, after.Builds[1].When));
        Assert.Equal(AiWhen.Any, after.Groups[0].Units[2].When);
        Assert.Equal(new AiWhen(9), after.Harvests[0].When);
    }

    [Fact]
    public void A_condition_of_a_lines_own_starts_with_what_its_condition_asked()
    {
        var asked = new TriggerFunction();
        var ai = _ai with { Conditions = [new AiCondition(4, "Rich", asked)] };

        ai = AiEdits.When(AiEdits.When(ai, Builds, 0, 4), Builds, 0, AiWhen.Own);
        Assert.Equal(new AiWhen(AiWhen.Own, asked), ai.Builds[0].When);
        Assert.Same(ai.Builds[0].When, AiEdits.When(ai, Builds, 0, AiWhen.Own).Builds[0].When);

        Assert.Equal(new AiWhen(AiWhen.Own), AiEdits.When(ai, Builds, 1, AiWhen.Own).Builds[1].When);
        Assert.Equal(AiWhen.Any, AiEdits.When(ai, Builds, 0, AiWhen.Always).Builds[0].When);
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Ask(ai, Builds, 2, _ => asked)));
        Assert.Equal(AiError.BadAiValue, Refused(() => AiEdits.Asked(AiEdits.When(ai, Builds, 1, AiWhen.Own), Builds, 1)));
    }

    [InstallFact]
    public void A_condition_asks_what_World_Editors_AI_Editor_offers()
    {
        var ai = AiEdits.NewConditionAt(_ai, 0, null);
        Assert.Equal(
            ["And", "Boolean Comparison", "Integer Comparison", "Or"], InstallAis.Catalog.View.Functions.Select(function => function.Title));

        ai = Ask(ai, "OperatorCompareInteger");
        Assert.Equal("0 Equal to 0", Text(ai));
        var numbers = LoneCondition.Choices(Asked(ai), "0/p0", InstallAis.Catalog, Nameless.Names);
        Assert.Equal(27, numbers.Functions.Count);
        Assert.Contains(numbers.Functions, function => (function.Value, function.Text) == ("GetGold", "Resources - Current Gold Amount"));
        Assert.DoesNotContain(numbers.Functions, function => function.Value == "CountUnitsInGroup");
        Assert.True(numbers is { Value: true, Presets: [], Variables: [] });

        ai = Ask(ai, "OperatorCompareBoolean");
        Assert.Equal("True Equal to True", Text(ai));
        Assert.Equal(11, LoneCondition.Choices(Asked(ai), "0/p0", InstallAis.Catalog, Nameless.Names).Functions.Count);

        // And and Or start with nothing, of which no script can be made.
        ai = Ask(ai, "GetBooleanAnd");
        Assert.Equal("Condition 1 and Condition 2", Text(ai));
        Assert.Equal(
            "in the condition Untitled Condition, a parameter has no value",
            Assert.Throws<InvalidDataException>(() => AiScript.Of(ai, InstallAis.Catalog)).Message);
        Assert.Equal(
            TriggersError.NotThere, Assert.Throws<RefusedException>(() => LoneCondition.New("GetGold", InstallAis.Catalog)).Code);
    }

    [InstallFact]
    public void What_is_put_together_is_in_the_file_and_in_the_script()
    {
        var ai = AiEdits.NewConditionAt(_ai, 0, null);
        ai = Ask(ai, "GetBooleanAnd");
        ai = Set(ai, "0/p0", ParameterKind.Function, "OperatorCompareInteger");
        ai = Set(ai, "0/p0/p0", ParameterKind.Function, "GetUnitCount");
        ai = Set(ai, "0/p0/p0/p0", ParameterKind.Value, "hfoo");
        ai = Set(ai, "0/p0/p1", ParameterKind.Preset, "OperatorGreaterEq");
        ai = Set(ai, "0/p0/p2", ParameterKind.Value, "007");
        ai = Set(ai, "0/p1", ParameterKind.Function, "OperatorCompareBoolean");
        var before = Asked(ai);
        ai = Set(ai, "0/p1/p0", ParameterKind.Function, "ExpansionNeeded");

        // An edit leaves what undo puts back as it was.
        Assert.Equal("true", before.Parameters[1].Function!.Parameters[0].Value);
        Assert.Equal(TriggersError.BadTriggerValue, Assert.Throws<RefusedException>(() => Set(ai, "0/p0/p2", ParameterKind.Value, "x")).Code);

        var read = AiFile.Read(AiFile.Write(ai), InstallAis.Catalog);

        Assert.Equal(
            "((Total number of hfoo units) Greater than or equal to 7) and ((Expansion spot needed) Equal to True)", Text(read));
        Assert.Contains(
            """set gCond_Untitled_Condition = ( ( GetUnitCount( 'hfoo' ) >= 7 ) and ( ExpansionNeeded(  ) == true ) )""",
            AiScript.Of(read, InstallAis.Catalog),
            StringComparison.Ordinal);
    }

    [InstallFact]
    public void The_file_is_the_one_that_World_Editor_makes_of_the_same_conditions()
    {
        var ai = _ai;
        foreach (var (name, function) in new[]
        {
            ("Zero", "OperatorCompareInteger"), ("Truth", "OperatorCompareBoolean"), ("Rich", "OperatorCompareInteger"),
            ("Both", "GetBooleanAnd"),
        })
        {
            ai = AiEdits.NewConditionAt(ai, ai.Conditions.Count, LoneCondition.New(function, InstallAis.Catalog));
            ai = AiEdits.ConditionName(ai, ai.Conditions.Count - 1, name);
        }

        ai = Set(ai, "0/p0", ParameterKind.Function, "GetGold", 2);
        ai = Set(ai, "0/p1", ParameterKind.Preset, "OperatorGreaterEq", 2);
        ai = Set(ai, "0/p2", ParameterKind.Value, "500", 2);
        ai = Set(ai, "0/p0", ParameterKind.Function, "OperatorCompareBoolean", 3);
        ai = Set(ai, "0/p1", ParameterKind.Function, "OperatorCompareInteger", 3);

        Assert.Equal(File.ReadAllBytes(Fixtures.PathOf("we-ai/made/conditions.wai")), AiFile.Write(ai));
    }

    private static IEnumerable<string> Names(AiData ai) => ai.Conditions.Select(condition => condition.Name);

    private static TriggerFunction Asked(AiData ai) => AiEdits.Asked(ai, Conditions, 0);

    private static AiData Ask(AiData ai, string function) =>
        AiEdits.Ask(ai, Conditions, 0, _ => LoneCondition.New(function, InstallAis.Catalog));

    private static AiData Set(AiData ai, string path, ParameterKind kind, string value, int index = 0) =>
        AiEdits.Ask(ai, Conditions, index, asked => LoneCondition.With(asked!, path, kind, value, InstallAis.Catalog));

    private static string Text(AiData ai) =>
        string.Concat(LoneCondition.View(Asked(ai), InstallAis.Catalog, Nameless.Names).Sentence.Select(part => part.Text));

    private static AiError Refused(Action edit) => (AiError)Assert.Throws<RefusedException>(edit).Code;

    // A map without objects.
    private sealed class Nameless : IMapNames
    {
        public static Nameless Names { get; } = new();

        public IReadOnlyList<MapThing> Things => [];

        public string? ObjectName(ObjectKind kind, string id) => null;

        public string Text(string text) => text;
    }
}
