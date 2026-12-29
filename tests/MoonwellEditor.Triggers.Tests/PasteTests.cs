using MoonwellEditor.MapScript;
using War3Net.Build.Info;

namespace MoonwellEditor.Triggers.Tests;

/// <summary>What is pasted when a variable or a trigger it uses has changed since it was copied.</summary>
public sealed class PasteTests
{
    private const string List = """
        [TriggerTypes]
        AnyGlobal=0,0,0,X
        Null=0,0,0,X
        VarAsString_Real=0,0,0,X,string
        LimitOp=0,0,0,X,limitop
        integer=0,1,1,X
        rect=0,1,1,X
        real=0,1,1,X
        string=0,1,1,X
        trigger=0,1,1,X
        eventcall=0,0,0,X
        [TriggerParams]
        LimitOpLessThan=0,LimitOp,LESS_THAN,X
        [TriggerEvents]
        TriggerRegisterVariableEvent=0,VarAsString_Real,LimitOp,real
        [TriggerActions]
        SetVariable=0,AnyGlobal,Null
        TriggerExecute=0,trigger
        RemoveRect=0,rect
        AddTriggerEvent=0,trigger,eventcall
        """;

    private const string Library = """
        globals
            constant limitop LESS_THAN = ConvertLimitOp(0)
        endglobals
        native CreateTrigger takes nothing returns trigger
        native TriggerAddAction takes trigger t, code c returns triggeraction
        native TriggerExecute takes trigger t returns nothing
        native RemoveRect takes rect r returns nothing
        native TriggerRegisterVariableEvent takes trigger t, string name, limitop o, real limit returns event
        """;

    private readonly TriggerDocument _document = TriggerDocument.Read(_ => null, MadeCatalog.Of(List, Library));
    private readonly int _trigger;

    public PasteTests() => _trigger = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

    // "Set Count = 5" is copied, and then the variable changes.
    [Theory]
    [InlineData("Count", "integer", false, "set udg_Count = 5")]
    [InlineData("Count", "integer", true, "set udg_Count[0] = 5")]
    [InlineData("Count", "string", false, null)]
    [InlineData("Count", "string", true, null)]
    [InlineData("Total", "integer", false, "set udg_Total = 5")]
    [InlineData("Total", "integer", true, "set udg_Total[0] = 5")]
    [InlineData("Total", "string", false, null)]
    public void A_variable_is_used_as_it_is_now(string name, string type, bool isArray, string? expected)
    {
        var variable = AddVariable("Count", "integer");
        CopySet("Count");

        _document.Edit(edits => edits.SetVariable(variable, new VariableInput(name, type, isArray, 1, "")));

        Assert.Equal(expected ?? "a parameter has no value", Pasted("set udg_"));
    }

    [Fact]
    public void One_that_is_no_array_any_more_has_no_index()
    {
        var variable = AddVariable("Count", "integer", isArray: true);
        CopySet("Count");
        Assert.Equal("set udg_Count[0] = 5", Pasted("set udg_"));

        _document.Edit(edits => edits.SetVariable(variable, new VariableInput("Count", "integer", false, 1, "")));

        Assert.Equal("set udg_Count = 5", Pasted("set udg_"));
    }

    [Fact]
    public void One_that_was_deleted_is_used_again_once_it_is_back()
    {
        var variable = AddVariable("Count", "integer");
        CopySet("Count");
        var before = _document.State;

        _document.Edit(edits => edits.Delete(variable));
        Assert.Equal("a parameter has no value", Pasted("set udg_"));
        _document.State = before;

        Assert.Equal("set udg_Count = 5", Pasted("set udg_"));
    }

    // What gets the name that something had is not the same thing.
    [Fact]
    public void One_that_has_the_name_of_another_now_is_not_taken_for_it()
    {
        var variable = AddVariable("Count", "integer");
        CopySet("Count");
        _document.Edit(edits => edits.Rename(variable, "Total"));
        AddVariable("Count", "integer");

        Assert.Equal("set udg_Total = 5", Pasted("set udg_"));
    }

    [Theory]
    [InlineData("Count")]
    [InlineData("Lives")]
    public void One_that_was_deleted_is_not_taken_for_a_new_one_of_its_name(string name)
    {
        var variable = AddVariable("Count", "integer");
        CopySet("Count");
        _document.Edit(edits => edits.Delete(variable));
        var other = AddVariable("Count", "integer");
        _document.Edit(edits => edits.Rename(other, name));

        Assert.Equal("a parameter has no value", Pasted("set udg_"));
    }

    // New triggers all get the same names.
    [Fact]
    public void A_trigger_that_was_deleted_is_not_taken_for_a_new_one_of_its_name()
    {
        var other = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        var name = TriggerNames.Trigger(_document.State.Live.Single(item => item.Id == other).Name);
        var run = _document.Edit(edits => edits.AddFunction(_trigger, new FunctionPlace(), FunctionKind.Action, "TriggerExecute"));
        Set(run + "/p0", ParameterKind.Variable, name);
        _document.Copy(_trigger, run);

        _document.Edit(edits => edits.Delete(other));
        var again = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        Assert.Equal(name, TriggerNames.Trigger(_document.State.Live.Single(item => item.Id == again).Name));

        Assert.Equal("a parameter has no value", Pasted("call TriggerExecute"));
    }

    // Also when the file was moved before the copy and that is undone, and when nothing but the copy has the path.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_file_goes_by_the_path_it_has_now(bool isCut)
    {
        const string Old = @"war3mapImported\a.mdx";
        const string New = @"Models\b.mdx";
        AddVariable("Text", "string");
        var set = _document.Edit(edits => edits.AddFunction(_trigger, new FunctionPlace(), FunctionKind.Action, "SetVariable"));
        Set(set + "/p0", ParameterKind.Variable, "Text");
        Set(set + "/p1", ParameterKind.Value, Old);
        _document.Copy(_trigger, set);
        if (isCut)
        {
            _document.Edit(edits => edits.DeleteFunction(_trigger, set));
        }

        var before = _document.State;
        _document.Edit(edits => edits.FollowFiles(path => path == @"war3mapImported\c.mdx" ? "c.mdx" : null));
        Assert.Same(before, _document.State);
        Move(Old, "a.mdx");
        Move("a.mdx", New);
        Assert.Equal(@"set udg_Text = ""Models\\b.mdx""", Pasted("set udg_"));

        _document.Edit(edits => edits.Paste(_trigger, new FunctionPlace()));
        _document.Copy(_trigger, _document.State.Live.OfType<War3Net.Build.Script.TriggerDefinition>().Single().Functions[^1].Path());
        _document.State = before;
        Assert.Equal(@"set udg_Text = ""war3mapImported\\a.mdx""", Pasted("set udg_"));

        void Move(string from, string to) => _document.Edit(edits => edits.FollowFiles(path => path == from ? to : null));
    }

    // An undo puts the state from before a rename back.
    [Fact]
    public void What_is_on_the_map_goes_by_the_name_it_has_now()
    {
        var remove = _document.Edit(edits => edits.AddFunction(_trigger, new FunctionPlace(), FunctionKind.Action, "RemoveRect"));
        Set(remove + "/p0", ParameterKind.Variable, "gg_rct_Old");
        _document.Copy(_trigger, remove);
        var before = _document.State;

        Follow("gg_rct_Old", "gg_rct_New");
        Follow("gg_rct_New", "gg_rct_Newer");

        Assert.Equal("call RemoveRect( gg_rct_Newer )", Pasted("call RemoveRect"));

        _document.State = before;
        Assert.Equal("call RemoveRect( gg_rct_Old )", Pasted("call RemoveRect"));

        Follow("gg_rct_Old", "gg_rct_Other");
        _document.Copy(_trigger, remove);
        Assert.Equal("call RemoveRect( gg_rct_Other )", Pasted("call RemoveRect"));

        _document.State = before;
        Assert.Equal("call RemoveRect( gg_rct_Old )", Pasted("call RemoveRect"));
    }

    // "Run Other" is copied. A comment has no variable in the script, whatever its name is.
    [Theory]
    [InlineData(true, "call TriggerExecute( gg_trg_Another )")]
    [InlineData(false, "a parameter has no value")]
    public void A_trigger_that_has_gone_is_not_run(bool renamed, string expected)
    {
        var other = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        _document.Edit(edits => edits.Rename(other, "Other"));
        var run = _document.Edit(edits => edits.AddFunction(_trigger, new FunctionPlace(), FunctionKind.Action, "TriggerExecute"));
        Set(run + "/p0", ParameterKind.Variable, "gg_trg_Other");
        _document.Copy(_trigger, run);
        Assert.Equal("call TriggerExecute( gg_trg_Other )", Pasted("call TriggerExecute"));

        _document.Edit(edits =>
        {
            if (renamed)
            {
                edits.Rename(other, "Another");
            }
            else
            {
                edits.Delete(other);
            }
        });
        var comment = _document.Edit(edits => edits.Add(TriggerItemKind.Comment, 0));
        _document.Edit(edits => edits.Rename(comment, "Other"));

        Assert.Equal(expected, Pasted("call TriggerExecute"));
    }

    // The game tells of no change in an array.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_event_does_not_wait_for_a_variable_that_is_an_array_now(bool byAction)
    {
        var variable = AddVariable("Level", "real");
        CopyEvent(byAction);
        const string Waits = "call TriggerRegisterVariableEvent";
        Assert.Contains("\"udg_Level\", LESS_THAN, 5.00 )", Pasted(Waits));

        _document.Edit(edits => edits.SetVariable(variable, new VariableInput("Level", "real", true, 1, "")));

        Assert.Equal("a parameter has no value", Pasted(Waits));
    }

    private void Follow(string before, string now) =>
        _document.Edit(edits => edits.Follow(new Dictionary<string, string> { [before] = now }));

    private int AddVariable(string name, string type, bool isArray = false) =>
        _document.Edit(edits => edits.AddVariable(new VariableInput(name, type, isArray, 1, ""), 0));

    private void Set(string path, ParameterKind kind, string value) =>
        _document.Edit(edits => edits.SetParameter(_trigger, path, kind, value));

    private void CopySet(string variable)
    {
        var set = _document.Edit(edits => edits.AddFunction(_trigger, new FunctionPlace(), FunctionKind.Action, "SetVariable"));
        Set(set + "/p0", ParameterKind.Variable, variable);
        Set(set + "/p1", ParameterKind.Value, "5");
        _document.Copy(_trigger, set);
    }

    // "Level becomes less than 5", as an event of the trigger's own or as one that an action adds to it.
    private void CopyEvent(bool byAction)
    {
        const string Event = "TriggerRegisterVariableEvent";
        var (kind, name) = byAction ? (FunctionKind.Action, "AddTriggerEvent") : (FunctionKind.Event, Event);
        var path = _document.Edit(edits => edits.AddFunction(_trigger, new FunctionPlace(), kind, name));
        var waits = path;
        if (byAction)
        {
            var other = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
            Set(path + "/p0", ParameterKind.Variable, TriggerNames.Trigger(_document.State.Live.Single(item => item.Id == other).Name));
            Set(path + "/p1", ParameterKind.Function, Event);
            waits = path + "/p1";
        }

        Set(waits + "/p0", ParameterKind.Variable, "Level");
        Set(waits + "/p1", ParameterKind.Preset, "LimitOpLessThan");
        Set(waits + "/p2", ParameterKind.Value, "5");
        _document.Copy(_trigger, path);
    }

    // Pastes into a trigger of its own, and gives the line of the script that starts so, or why the triggers are in none.
    private string Pasted(string start)
    {
        var before = _document.State;
        _document.Edit(edits => edits.Delete(_trigger));
        var trigger = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        _document.Edit(edits => edits.Paste(trigger, new FunctionPlace()));
        var code = _document.Code(new MapInfo(MapInfoFormatVersion.v31) { ScriptLanguage = ScriptLanguage.Jass }, out var problem);
        _document.State = before;
        return code?.Functions.Select(line => line.Trim()).Single(line => line.StartsWith(start, StringComparison.Ordinal))
            ?? problem![(problem!.IndexOf(": ", StringComparison.Ordinal) + 2)..];
    }
}
