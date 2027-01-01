using MoonwellEditor.MapScript;
using MoonwellEditor.Triggers;
using War3Net.Build.Info;
using Xunit.Abstractions;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>What a save makes of the script when the map's info says the other language.</summary>
public sealed class OtherLanguageTests(ITestOutputHelper output)
{
    [InstallTheory]
    [InlineData("Maps/FrozenThrone/Community/2023Season2/(2)EchoIsles_S2_v2.2.w3x")]
    [InlineData("Maps/FrozenThrone/Community/2023Season2/(4)TwistedMeadows_S2_v1.1.w3x")]
    [InlineData("Maps/FrozenThrone/(2)EchoIsles.w3x")]
    [InlineData("Maps/FrozenThrone/(6)UpperKingdom.w3x")]
    public void A_script_that_goes_to_the_other_language_and_back_is_World_Editors_again(string name)
    {
        using var map = EditedMap.Of(name);
        var (script, lua) = (map.Script, map.Lua);

        map.Info(Switch);
        output.WriteLine(map.Save());

        Assert.NotEqual(lua, map.Lua);
        Assert.Single(ScriptFile.Names, file => map.OnDisk(file) != null);
        if (map.Lua)
        {
            Assert.DoesNotContain("endfunction", map.Script, StringComparison.Ordinal);
        }

        map.Info(Switch);
        output.WriteLine(map.Save());

        Assert.Equal(lua, map.Lua);
        Assert.Equal(script, map.Script);
    }

    [InstallFact]
    public void A_folders_script_changes_its_language_too_and_an_undone_change_leaves_it()
    {
        using var map = EditedMap.Unpacked("Maps/FrozenThrone/(2)EchoIsles.w3x");
        var script = map.Script;

        map.Info(Switch);
        map.Info(Switch);
        map.Save();
        Assert.Equal(script, map.Script);

        map.Info(Switch);
        map.Save();
        Assert.True(map.Lua);
        Assert.Null(map.OnDisk("war3map.j"));
    }

    [InstallFact]
    public void A_map_with_scripts_of_its_own_says_that_it_cannot()
    {
        using var own = EditedMap.Of("Campaign/Classic/ROC/Orc05.w3m");
        using var none = EditedMap.Of("Maps/FrozenThrone/(2)EchoIsles.w3x");

        Assert.Equal(
            "The map has scripts of its own in the triggers. World Editor changes a map's script language only without them.",
            own.Triggers.AgainstOtherLanguage());
        Assert.Null(none.Triggers.AgainstOtherLanguage());
    }

    // World Editor keeps the end of a map's own script, a zero, once there was one and it is emptied again.
    [InstallFact]
    public void A_map_whose_own_script_was_emptied_has_none()
    {
        using var map = EditedMap.Of("Maps/FrozenThrone/Scenario/(4)Monolith.w3x");

        Assert.Equal("", map.Triggers.Document.HeaderCode);
        Assert.Null(map.Triggers.AgainstOtherLanguage());
    }

    [InstallFact]
    public void A_map_with_a_custom_script_action_says_that_it_cannot()
    {
        using var map = EditedMap.Of("Maps/FrozenThrone/(2)EchoIsles.w3x");
        AddAction(map, "call RemoveLocation(null)");

        Assert.Equal(
            "\"Untitled Trigger 001\" has code of its own, which stays in the language that it is written in: call RemoveLocation(null)",
            map.Triggers.AgainstOtherLanguage());
    }

    // Where the game does not read it, it can stay in the other language.
    [InstallFact]
    public void Code_that_is_switched_off_or_a_comment_goes_into_no_script_in_the_other_language()
    {
        using var map = EditedMap.Of("Maps/FrozenThrone/(2)EchoIsles.w3x");
        var off = AddAction(map, "call RemoveLocation(null)");
        var (trigger, action) = AddAction(map, "call DestroyGroup(null)");
        AddAction(map, "// call DestroyForce(null)");
        map.Triggers.Edit(edits =>
        {
            edits.SetOptions(off.Trigger, new TriggerOptions(Enabled: false));
            edits.EnableFunction(trigger, action, false);
        });
        map.Save();
        Assert.Contains("    // call DestroyForce(null)", map.Script, StringComparison.Ordinal);
        Assert.Null(map.Triggers.AgainstOtherLanguage());

        map.Info(Switch);
        Assert.Equal("", map.Save());

        Assert.True(map.Lua);
        Assert.Contains("function Trig_Untitled_Trigger_003_Actions()\nend", map.Script, StringComparison.Ordinal);
        Assert.DoesNotContain("call ", map.Script, StringComparison.Ordinal);
    }

    [InstallFact]
    public void Code_that_was_switched_on_since_then_keeps_the_script_until_it_is_gone()
    {
        using var map = EditedMap.Of("Maps/FrozenThrone/(2)EchoIsles.w3x");
        var (trigger, _) = AddAction(map, "call RemoveLocation(null)");
        map.Triggers.Edit(edits => edits.SetOptions(trigger, new TriggerOptions(Enabled: false)));
        map.Save();
        var script = map.Script;

        map.Info(Switch);
        map.Triggers.Edit(edits => edits.SetOptions(trigger, new TriggerOptions(Enabled: true)));
        Assert.Equal(
            "The script could not be written in the other language, so the game cannot start the map: \"Untitled Trigger 001\" has code of its own, "
            + "which stays in the language that it is written in: call RemoveLocation(null)",
            map.Save());
        Assert.Equal(script, map.Script);

        // What was written meanwhile is in the new language.
        AddAction(map, "RemoveLocation(nil)");
        map.Save();
        map.Triggers.Edit(edits => edits.Delete(trigger));
        Assert.Equal("", map.Save());
        Assert.True(map.Lua);
        Assert.Contains("RemoveLocation(nil)", map.Script, StringComparison.Ordinal);
    }

    // What somebody writes for the new language is in it already.
    [InstallFact]
    public void Code_that_was_written_since_then_is_in_the_script()
    {
        using var map = EditedMap.Of("Maps/FrozenThrone/(2)EchoIsles.w3x");
        map.Info(Switch);
        AddAction(map, "RemoveLocation(nil)");

        map.Save();

        Assert.True(map.Lua);
        Assert.Contains("RemoveLocation(nil)", map.Script, StringComparison.Ordinal);
    }

    // A new trigger with that code as its one action.
    private static (int Trigger, string Action) AddAction(EditedMap map, string code)
    {
        var (trigger, action) = (0, "");
        map.Triggers.Edit(edits =>
        {
            trigger = edits.Add(TriggerItemKind.Trigger, 0);
            action = edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "CustomScriptCode");
            edits.SetParameter(trigger, action + "/p0", ParameterKind.Value, code);
        });
        return (trigger, action);
    }

    private static void Switch(MapInfo info) =>
        info.ScriptLanguage = info.ScriptLanguage == ScriptLanguage.Lua ? ScriptLanguage.Jass : ScriptLanguage.Lua;
}
