using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Info;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

/// <summary>
/// The user's own JASS in a script that the game can read. What World Editor's JassHelper does with it was seen in the one of 3.0.1
/// (2026-12-27).
/// </summary>
public sealed class OwnJassTests
{
    private const string List = """
        [TriggerTypes]
        scriptcode=0,0,0,Script,string
        [TriggerActions]
        CustomScriptCode=0,scriptcode
        """;

    private const string Function = "function Twice takes integer n returns integer\n    return n * 2\nendfunction";
    private const string Native = "native UnitAlive takes unit id returns boolean";

    private readonly TriggerDocument _document = TriggerDocument.Read(_ => null, MadeCatalog.Of(List));

    // JassHelper takes the call out. World Editor writes it all the same, and JASS does not compile with it.
    [Theory]
    [InlineData("", false)]
    [InlineData(Function, false)]
    [InlineData("// function InitTrig_Untitled_Trigger_001 takes nothing returns nothing", false)]
    [InlineData("function InitTrig_Untitled_Trigger_0012 takes nothing returns nothing\nendfunction", false)]
    [InlineData("function InitTrig_Untitled_Trigger_001 takes nothing returns nothing\nendfunction", true)]
    public void A_trigger_that_is_text_is_started_only_when_its_function_for_that_is_there(string text, bool starts)
    {
        AddText(text);

        var code = Code();

        Assert.Equal(starts, code.Functions.Contains("    call InitTrig_Untitled_Trigger_001(  )"));
        Assert.Contains("function InitCustomTriggers takes nothing returns nothing", code.Functions);
        Assert.True(code.Starts);
    }

    // World Editor takes none, but a map of another tool can have one.
    [Fact]
    public void The_name_of_a_trigger_with_a_line_break_is_one_line()
    {
        AddText("");
        _document.State.Items.OfType<TriggerDefinition>().Single().Name = "One\r\nTwo";

        Assert.Contains("// Trigger: One Two", Code().Functions);
    }

    // World Editor refuses only the very same name, and another tool none. JASS does not compile with a function that is there twice.
    [Theory]
    [InlineData("Kill it", "Kill_it", null, true)]
    [InlineData("Kill it", "Kill it", null, true)]
    [InlineData("Kill it", "Kill It", null, false)]
    [InlineData("Kill it", "Kill_it", "function InitTrig_Kill_it takes nothing returns nothing\nendfunction", true)]
    [InlineData("Kill it", "Kill_it", Function, false)]
    public void Two_triggers_with_one_name_in_the_script_do_not_both_go_into_it(string one, string other, string? text, bool twins)
    {
        foreach (var name in new[] { one, other })
        {
            var id = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
            var trigger = _document.State.Items.OfType<TriggerDefinition>().Single(trigger => trigger.Id == id);
            (trigger.Name, trigger.IsCustomTextTrigger) = (name, name == other && text != null);
        }

        if (text != null)
        {
            _document.Edit(edits => edits.SetCode(_document.State.Items[^1].Id, text));
        }

        Assert.Equal(twins ? Texts.Get("trigger.twins", ("one", one), ("other", other)) : null, Problem());

        // What is switched off is in no script.
        _document.Edit(edits => edits.SetOptions(_document.State.Items[^1].Id, new TriggerOptions(Enabled: false)));
        Assert.Null(Problem());
    }

    [Fact]
    public void Another_text_can_have_the_function_that_starts_a_trigger()
    {
        AddText("");
        _document.Edit(edits => edits.SetHeader(null, "function InitTrig_Untitled_Trigger_001 takes nothing returns nothing\nendfunction"));

        Assert.Contains("    call InitTrig_Untitled_Trigger_001(  )", Code().Functions);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("//\n")]
    public void Many_lines_without_code_are_read_in_a_time_that_grows_with_them(string line)
    {
        AddText(string.Concat(Enumerable.Repeat(line, 30_000)));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        Assert.DoesNotContain("    call InitTrig_Untitled_Trigger_001(  )", Code().Functions);
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
    }

    // World Editor writes the map's own script as a format, and the custom scripts as they are (seen in 3.0.1).
    [Theory]
    [InlineData(ScriptLanguage.Jass)]
    [InlineData(ScriptLanguage.Lua)]
    public void Two_percent_signs_in_the_maps_own_script_give_one(ScriptLanguage language)
    {
        const string text = "// 100%% done, 50% left";
        _document.Edit(edits =>
        {
            edits.SetHeader(null, text);
            edits.SetCode(edits.Add(TriggerItemKind.Script, 0), text);
        });

        var code = Code(language);

        Assert.Equal("// 100% done, 50% left", code.Header[0]);
        Assert.Equal(text, code.Scripts.Single().Lines[0]);
        Assert.Equal(text, _document.HeaderCode);
    }

    // World Editor's Lua has an empty one for every trigger that is text.
    [Fact]
    public void In_lua_every_trigger_is_started()
    {
        AddText("");

        Assert.Contains("InitTrig_Untitled_Trigger_001()", Code(ScriptLanguage.Lua).Functions);
    }

    [Theory]
    [InlineData("/* Tools */", 1, "/* Tools */")]
    [InlineData("function interface Done takes nothing returns nothing", 1, "function interface Done takes nothing returns nothing")]
    [InlineData("// Tools\nhook KillUnit Killed", 2, "hook KillUnit Killed")]
    [InlineData("type Path extends integer array [8]", 1, "type Path extends integer array [8]")]
    [InlineData(Function + "\nfunction B takes nothing returns nothing\n    call Twice.execute(2)\nendfunction", 5, "call Twice.execute(2)")]
    [InlineData("function A takes nothing returns nothing\n    if true then\nendfunction", 3, "endfunction")]
    [InlineData(Function + "\n\n// B\nfunction B takes nothing returns nothing\n    // once\n    local string s = \"a\nb\"\n\n    call DoNothing()\n    local integer z = 1\nendfunction", 12, "local integer z = 1")]
    [InlineData("function A takes nothing returns nothing\n    loop\n        local integer z\n    endloop\nendfunction", 3, "local integer z")]
    [InlineData("function A takes nothing returns nothing\n    if true then\n        return 5\n    endif\nendfunction", 3, "return 5")]
    public void Own_code_that_the_game_cannot_read_keeps_the_triggers_out(string text, int line, string shown)
    {
        var why = Texts.Get("trigger.notJass", ("line", line), ("code", shown));
        var before = _document.State;

        _document.Edit(edits => edits.SetHeader(null, text));
        Assert.Equal(Named(Texts.Get("trigger.mapScript"), why), Problem());
        _document.State = before;

        _document.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), text));
        Assert.Equal(Named("Untitled Script 001", why), Problem());
        _document.State = before;

        AddText(text);
        Assert.Equal(Named("Untitled Trigger 001", why), Problem());
    }

    // War3Net's parser calls itself for each, and a stack that overflows ends the program.
    [Theory]
    [InlineData("    return ", "(", "1", ")", "")]
    [InlineData("    return 1", " + 1", "", "", "")]
    [InlineData("", "if true then\n", "", "endif\n", "    return 1")]
    public void Own_code_with_too_much_inside_each_other_keeps_the_triggers_out(string start, string open, string inner, string close, string end)
    {
        string Text(int count) => "function Deep takes nothing returns integer\n" + start + string.Concat(Enumerable.Repeat(open, count)) + inner
            + string.Concat(Enumerable.Repeat(close, count)) + end + "\nendfunction";
        var before = _document.State;
        _document.Edit(edits => edits.SetHeader(null, Text(100)));
        Assert.Null(Problem());

        _document.Edit(edits => edits.SetHeader(null, Text(30_000)));
        Assert.Equal(Named(Texts.Get("trigger.mapScript"), Texts.Get("script.tooDeep")), Problem());
        _document.State = before;

        AddText(Text(30_000));
        Assert.Equal(Named("Untitled Trigger 001", Texts.Get("script.tooDeep")), Problem());
    }

    // A value is in the JASS as it was typed, and that is read to be Lua, which itself takes no more than 200.
    [Theory]
    [InlineData(ScriptLanguage.Jass, 30_000, true)]
    [InlineData(ScriptLanguage.Lua, 170, true)]
    [InlineData(ScriptLanguage.Lua, 190, false)]
    [InlineData(ScriptLanguage.Lua, 30_000, false)]
    public void A_value_with_too_much_inside_each_other_keeps_the_triggers_out_of_lua(ScriptLanguage language, int brackets, bool written)
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of("""
            [TriggerTypes]
            real=0,1,1,X
            [TriggerActions]
            Wait=0,real
            """, "native Wait takes real r returns nothing\nnative CreateTrigger takes nothing returns trigger"));
        document.Edit(edits => edits.AddFunction(edits.Add(TriggerItemKind.Trigger, 0), new FunctionPlace(), FunctionKind.Action, "Wait"));
        document.State.Items.OfType<TriggerDefinition>().Single().Functions[0].Parameters[0] =
            Functions.Typed(new string('(', brackets) + "1" + new string(')', brackets));

        document.Code(new MapInfo(MapInfoFormatVersion.v31) { ScriptLanguage = language }, out var problem);

        Assert.Equal(written ? null : Named("Untitled Trigger 001", Texts.Get("script.tooDeep")), problem);
    }

    [Fact]
    public void Custom_script_actions_are_read_together()
    {
        var trigger = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        AddAction("if true then");
        Assert.Equal(Named("Untitled Trigger 001", Texts.Get("trigger.actionNotJass", ("code", "endfunction"))), Problem());

        AddAction("endif");
        Assert.Contains("    endif", Code().Functions);

        foreach (var code in new[] { "local integer z = 1", "return 5", "/* once */ call DoNothing()" })
        {
            var before = _document.State;
            AddAction(code);
            Assert.Equal(Named("Untitled Trigger 001", Texts.Get("trigger.actionNotJass", ("code", code))), Problem());
            _document.State = before;
        }

        void AddAction(string code) => _document.Edit(edits => edits.SetParameter(
            trigger, edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "CustomScriptCode") + "/p0", ParameterKind.Value, code));
    }

    // War3Net does not know the operator.
    [Fact]
    public void What_is_left_of_a_division_can_be_in_own_code()
    {
        const string Text = "function A takes nothing returns nothing\n    local integer x = 7 % 3 // 50% of it\n    call BJDebugMsg(\"5 % 2\")\nendfunction";
        _document.Edit(edits => edits.SetHeader(null, Text));
        AddText(Text.Replace(" A ", " B "));

        var code = Code();

        Assert.Equal(Text.Split('\n'), code.Header);
        Assert.Contains("    local integer x = 7 % 3 // 50% of it", code.Functions);

        _document.Edit(edits => edits.SetHeader(null, "function A takes nothing returns nothing\n    set x = % 3\nendfunction"));
        Assert.Equal(
            Named(Texts.Get("trigger.mapScript"), Texts.Get("trigger.notJass", ("line", 2), ("code", "set x = % 3"))), Problem());
    }

    // JassHelper takes a //! without a space after it for a comment.
    [Theory]
    [InlineData("//!!! keep this last", false)]
    [InlineData("//!\n", false)]
    [InlineData("//!runtextmacro Foo()", false)]
    [InlineData("//! runtextmacro Foo()", true)]
    [InlineData("  //!\tnovjass", true)]
    [InlineData("library Tools\nendlibrary", true)]
    public void Only_a_line_for_JassHelper_counts_as_vjass(string text, bool vjass)
    {
        _document.Edit(edits => edits.SetHeader(null, text));

        Assert.Equal(vjass ? Texts.Get("trigger.vJass") : null, Problem());
    }

    [Fact]
    public void Natives_are_taken_out_of_the_users_code_each_once()
    {
        _document.Edit(edits =>
        {
            edits.SetCode(edits.Add(TriggerItemKind.Script, 0), $"{Function}\n{Native}");
            edits.SetHeader(null, "native UnitAlive takes unit u returns boolean\n  constant native Other takes nothing returns integer // mine");
        });
        AddText($"{Native}\n// native text");

        var code = Code();

        Assert.Equal([Native, "constant native Other takes nothing returns integer // mine"], code.Natives);
        Assert.Equal(Function.Split('\n'), Assert.Single(code.Scripts).Lines);
        Assert.Empty(code.Header);
        Assert.DoesNotContain(code.Functions, line => line.Contains("native ", StringComparison.Ordinal) && !line.StartsWith("//", StringComparison.Ordinal));
        Assert.Contains("// native text", code.Functions);
    }

    [Fact]
    public void A_name_native_in_lua_is_no_line_of_jass()
    {
        _document.Edit(edits => edits.SetHeader(null, "native = 1\nnative Foo()"));

        var code = Code(ScriptLanguage.Lua);

        Assert.Empty(code.Natives);
        Assert.Equal(["native = 1", "native Foo()"], code.Header);
    }

    private static string Named(string name, string why) => Texts.Get("trigger.notWritten", ("trigger", name), ("reason", why));

    // Adds a trigger that is text, as World Editor's "Convert to Custom Text" leaves it.
    private void AddText(string text)
    {
        var id = _document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        _document.State.Items.OfType<TriggerDefinition>().Single(trigger => trigger.Id == id).IsCustomTextTrigger = true;
        _document.Edit(edits => edits.SetCode(id, text));
    }

    private TriggerCode Code(ScriptLanguage language = ScriptLanguage.Jass)
    {
        var code = _document.Code(new MapInfo(MapInfoFormatVersion.v31) { ScriptLanguage = language }, out var problem);
        Assert.Null(problem);
        return code!;
    }

    private string? Problem()
    {
        _document.Code(new MapInfo(MapInfoFormatVersion.v31), out var problem);
        return problem;
    }
}
