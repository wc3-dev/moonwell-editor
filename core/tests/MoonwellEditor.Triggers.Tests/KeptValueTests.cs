using MoonwellEditor.Files;

namespace MoonwellEditor.Triggers.Tests;

/// <summary>What stays in a function and its parameters when they are set to what they are, and what an empty text shows.</summary>
public sealed class KeptValueTests
{
    private const string List = """
        [TriggerTypes]
        AnyGlobal=0,0,0,X
        Null=0,0,0,X
        integer=0,1,1,X
        string=0,1,1,X
        location=0,1,1,X
        real=0,1,1,X
        [TriggerActions]
        SetVariable=0,AnyGlobal,Null
        _SetVariable_Parameters="Set ",~Variable," = ",~Value
        Wait=0,integer,integer
        _Wait_Parameters="Wait ",~Time," or ",~Most
        _Wait_Defaults=2,3
        Show=0,string
        _Show_Parameters="Show ",~Text
        DoNothing=0,nothing
        IfThenElseMultiple=1,nothing
        [TriggerConditions]
        Same=0,integer,integer
        _Same_Parameters=~Value," is ",~Value
        [TriggerCalls]
        GetRandomInt=0,0,integer,integer,integer
        _GetRandomInt_Parameters="Random from ",~Minimum," to ",~Maximum
        _GetRandomInt_Defaults=1,10
        Sum=0,0,integer,integer,integer
        _Sum_Parameters=~Value," + ",~Value
        _Sum_Defaults=1,1
        """;

    private readonly TriggerDocument _document = TriggerDocument.Read(_ => null, MadeCatalog.Of(List));
    private readonly int _trigger;

    public KeptValueTests() => _trigger = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

    private FunctionView First => _document.Trigger(_trigger, new NoNames()).Actions[0];

    private string Add(string name, FunctionPlace? place = null) =>
        _document.Edit(edits => edits.AddFunction(_trigger, place ?? new FunctionPlace(), FunctionKind.Action, name));

    [Theory]
    [InlineData("/p1", ParameterKind.Function, "GetRandomInt")]
    [InlineData("/p0", ParameterKind.Variable, "Times")]
    public void A_parameter_that_is_set_to_what_it_holds_keeps_what_is_in_it(string path, ParameterKind kind, string value)
    {
        var set = Add("SetVariable");
        _document.Edit(edits =>
        {
            edits.AddVariable(new VariableInput("Times", "integer", true, 5, ""), 0);
            edits.SetParameter(_trigger, set + "/p0", ParameterKind.Variable, "Times");
            edits.SetParameter(_trigger, set + "/p0/i", ParameterKind.Value, "3");
            edits.SetParameter(_trigger, set + "/p1", ParameterKind.Function, "GetRandomInt");
            edits.SetParameter(_trigger, set + "/p1/p1", ParameterKind.Value, "17");
        });
        var before = _document.State;

        _document.Edit(edits => edits.SetParameter(_trigger, set + path, kind, value));

        Assert.Equal("Set Times[3] = (Random from 1 to 17)", Trial.Sentence(First));
        Assert.Same(before, _document.State);

        // What is said of what is in it counts.
        _document.Edit(edits => edits.SetParameter(
            _trigger, set + "/p1", new GivenValue(ParameterKind.Function, "GetRandomInt", [null, new GivenValue(ParameterKind.Value, "5", null)])));
        Assert.Equal("Set Times[3] = (Random from 1 to 5)", Trial.Sentence(First));
    }

    [Fact]
    public void A_function_that_is_changed_to_itself_keeps_its_values_and_its_blocks()
    {
        var parent = Add("IfThenElseMultiple");
        var wait = Add("Wait", new FunctionPlace(parent, 1));
        _document.Edit(edits => edits.SetParameter(_trigger, wait + "/p0", ParameterKind.Value, "12"));
        var before = _document.State;

        Assert.Equal(parent, _document.Edit(edits => edits.ChangeFunction(_trigger, parent, "IfThenElseMultiple")));
        Assert.Equal(wait, _document.Edit(edits => edits.ChangeFunction(_trigger, wait, "Wait")));
        Assert.Same(before, _document.State);

        // It gets what is said with it, and the rest stays.
        _document.Edit(edits => edits.ChangeFunction(_trigger, wait, "Wait", [null, new GivenValue(ParameterKind.Value, "40", null)]));
        Assert.Equal("Wait 12 or 40", Trial.Sentence(Assert.Single(First.Blocks[1].Functions)));

        Assert.NotEqual(wait, _document.Edit(edits => edits.ChangeFunction(_trigger, wait, "DoNothing")));
    }

    [Fact]
    public void A_condition_of_an_AI_keeps_what_is_in_a_function_that_is_picked_again()
    {
        var catalog = MadeCatalog.Of(List);
        var condition = LoneCondition.New("Same", catalog);
        condition = LoneCondition.With(condition, "0/p0", ParameterKind.Function, "GetRandomInt", catalog);
        condition = LoneCondition.With(condition, "0/p0/p1", ParameterKind.Value, "17", catalog);

        condition = LoneCondition.With(condition, "0/p0", ParameterKind.Function, "GetRandomInt", catalog);

        Assert.StartsWith(
            "(Random from 1 to 17)", Trial.Sentence(LoneCondition.View(condition, catalog, new NoNames())), StringComparison.Ordinal);
    }

    // The page can have been drawn before the function in the parameter was changed for another, as by an undo.
    [Fact]
    public void A_value_goes_to_the_function_that_the_user_saw_or_nowhere()
    {
        var wait = Add("Wait");
        _document.Edit(edits => edits.SetParameter(_trigger, wait + "/p0", ParameterKind.Function, "GetRandomInt"));
        var seen = Trial.Parameters(First)[0].Function!.Id;
        var five = new GivenValue(ParameterKind.Value, "5", null);
        _document.Edit(edits => edits.SetParameter(_trigger, wait + "/p0/p1", five, seen));
        Assert.Equal("Wait (Random from 1 to 5) or 3", Trial.Sentence(First));

        _document.Edit(edits => edits.SetParameter(_trigger, wait + "/p0", ParameterKind.Function, "Sum"));

        var refused = Assert.Throws<Bridge.RefusedException>(
            () => _document.Edit(edits => edits.SetParameter(_trigger, wait + "/p0/p1", five, seen)));
        Assert.Equal(TriggersError.NotThere, refused.Code);
        Assert.Equal("Wait (1 + 1) or 3", Trial.Sentence(First));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_text_has_a_word_to_show_and_to_click(string empty)
    {
        var show = Add("Show");

        _document.Edit(edits => edits.SetParameter(_trigger, show + "/p0", ParameterKind.Value, empty));

        var text = Trial.Parameters(First)[0];
        Assert.Equal((ParameterKind.Value, empty), (text.Kind, text.Typed));
        Assert.Equal("Show <Empty String>", Trial.Sentence(First));
    }
}
