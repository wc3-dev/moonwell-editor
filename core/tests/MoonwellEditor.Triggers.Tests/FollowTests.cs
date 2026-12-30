using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

/// <summary>What the triggers hold once something on the map has another name in the script.</summary>
public sealed class FollowTests
{
    private const string List = """
        [TriggerTypes]
        AnyGlobal=0,0,0,X
        Null=0,0,0,X
        integer=0,1,1,X
        rect=0,1,1,X
        StringExt=0,0,0,X,string
        [TriggerActions]
        SetVariable=0,AnyGlobal,Null
        RemoveRect=0,rect
        ForLoopAMultiple=0,integer,integer
        CustomScriptCode=0,StringExt
        [TriggerCalls]
        CountIn=0,0,integer,rect
        """;

    private readonly TriggerDocument _document = TriggerDocument.Read(_ => null, MadeCatalog.Of(List));

    [Fact]
    public void Every_parameter_that_names_it_follows()
    {
        var off = Trigger();
        Name(off, Add(off, "RemoveRect") + "/p0");
        _document.Edit(edits => edits.SetOptions(off, new TriggerOptions(Enabled: false)));

        var trigger = Trigger();
        var set = Add(trigger, "SetVariable");
        _document.Edit(edits => edits.AddVariable(new VariableInput("Counts", "integer", true, 1, ""), 0));
        Set(trigger, set + "/p0", ParameterKind.Variable, "Counts");
        Set(trigger, set + "/p0/i", ParameterKind.Function, "CountIn");
        Name(trigger, set + "/p0/i/p0");
        Set(trigger, set + "/p1", ParameterKind.Function, "CountIn");
        Name(trigger, set + "/p1/p0");
        var loop = Add(trigger, "ForLoopAMultiple");
        var inside = _document.Edit(edits => edits.AddFunction(
            trigger, new FunctionPlace(loop), FunctionKind.Action, "RemoveRect"));
        Name(trigger, inside + "/p0");
        _document.Edit(edits => edits.EnableFunction(trigger, inside, false));
        Name(trigger, Add(trigger, "RemoveRect") + "/p0", "gg_rct_Older");
        Assert.Equal(["Old", "Old", "Old", "Old", "Older"], Regions());

        Follow();

        Assert.Equal(["New", "New", "New", "New", "Older"], Regions());
    }

    [Fact]
    public void Code_of_the_users_stays_as_it_is()
    {
        const string Code = "call RemoveRect(gg_rct_Old)";
        var trigger = Trigger();
        Set(trigger, Add(trigger, "CustomScriptCode") + "/p0", ParameterKind.Value, Code);
        var script = _document.Edit(edits => edits.Add(TriggerItemKind.Script, 0));
        _document.Edit(edits => edits.SetCode(script, Code));
        _document.Edit(edits => edits.SetHeader("", Code));
        var before = _document.State;

        Follow();

        Assert.Equal(0, _document.State.DifferencesFrom(before));
    }

    [Fact]
    public void A_custom_script_action_that_names_it_is_among_its_users()
    {
        const string Code = "call RemoveRect(gg_rct_Old)";
        var trigger = Trigger();
        Set(trigger, Add(trigger, "CustomScriptCode") + "/p0", ParameterKind.Value, Code);
        Name(trigger, Add(trigger, "RemoveRect") + "/p0");
        var off = Trigger();
        var line = Add(off, "CustomScriptCode");
        Set(off, line + "/p0", ParameterKind.Value, Code);
        _document.Edit(edits => edits.EnableFunction(off, line, false));
        var other = Trigger();
        Set(other, Add(other, "CustomScriptCode") + "/p0", ParameterKind.Value, "call RemoveRect(gg_rct_Older)");
        Name(other, Add(other, "RemoveRect") + "/p0", "gg_rct_New");

        Assert.Equal([(trigger, true), (off, true)], Users("gg_rct_Old"));
        Assert.Equal([(other, false)], Users("gg_rct_New"));

        IEnumerable<(int, bool)> Users(string name) => _document.Users(new HashSet<string> { name }).Select(user => (user.Id, user.InText));
    }

    // Two that got each other's names in one edit.
    [Fact]
    public void Two_names_can_change_places()
    {
        var trigger = Trigger();
        Name(trigger, Add(trigger, "RemoveRect") + "/p0");
        Name(trigger, Add(trigger, "RemoveRect") + "/p0", "gg_rct_New");

        _document.Edit(edits => edits.Follow(new Dictionary<string, string>
        {
            ["gg_rct_Old"] = "gg_rct_New",
            ["gg_rct_New"] = "gg_rct_Old",
        }));

        Assert.Equal(["New", "Old"], Regions());
    }

    private void Follow() => _document.Edit(edits => edits.Follow(new Dictionary<string, string> { ["gg_rct_Old"] = "gg_rct_New" }));

    // The regions the triggers name, without the front of their names.
    private IEnumerable<string> Regions() => _document.State.Live.OfType<TriggerDefinition>()
        .SelectMany(trigger => trigger.Functions)
        .SelectMany(function => function.AllParameters())
        .Where(parameter => parameter.Value.StartsWith("gg_rct_", StringComparison.Ordinal))
        .Select(parameter => parameter.Value["gg_rct_".Length..]);

    private int Trigger() => _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

    private string Add(int trigger, string action) =>
        _document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, action));

    private void Name(int trigger, string path, string region = "gg_rct_Old") => Set(trigger, path, ParameterKind.Variable, region);

    private void Set(int trigger, string path, ParameterKind kind, string value) =>
        _document.Edit(edits => edits.SetParameter(trigger, path, kind, value));
}
