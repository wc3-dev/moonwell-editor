using System.Numerics;
using MoonwellEditor.MapScript;
using MoonwellEditor.Triggers;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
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

    // Lua has those in a call at its end.
    [InstallFact]
    public void A_map_with_an_event_of_a_variable_can_go_back()
    {
        using var map = EditedMap.Of("Campaign/Classic/ROC/Orc08.w3m");

        map.Info(Switch);
        map.Save();

        Assert.Contains("globals(function(_ENV)", map.Script, StringComparison.Ordinal);
        Assert.Null(map.Triggers.AgainstOtherLanguage());
    }

    // World Editor takes none, but a map of another tool can have one.
    [Fact]
    public void A_name_with_a_line_break_is_no_code()
    {
        using var map = EditedMap.Small();
        map.Info(info =>
        {
            Switch(info);
            info.Forces[0].Name = "One\r\nTwo";
            info.RandomUnitTables!.Add(new RandomUnitTable
            {
                Name = "Three\nFour", Types = { WidgetType.Unit }, UnitSets = { new RandomUnitSet { Chance = 100, UnitIds = ["hfoo".FromRawcode()] } },
            });
        });
        map.Save();

        Assert.Contains("// Force: One Two\n", map.Script, StringComparison.Ordinal);
        Assert.Contains("// Group 0 - Three Four\n", map.Script, StringComparison.Ordinal);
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

    // The game reads one there only from an archive.
    [Fact]
    public void A_folder_keeps_a_script_that_is_in_a_folder_of_its_own()
    {
        using var map = EditedMap.Small();
        map.Map.Store.Write([(@"scripts\war3map.lua", "-- mine"u8.ToArray())]);

        map.Info(Switch);
        map.Save();

        Assert.False(map.Lua);
        Assert.Equal("-- mine"u8.ToArray(), map.OnDisk(@"scripts\war3map.lua"));
    }

    [Fact]
    public void A_map_saves_without_switching_when_the_trigger_catalog_is_missing()
    {
        using var map = EditedMap.Small(functions: _ => null);
        var script = map.Script;

        map.Info(Switch);
        var note = map.Save();

        Assert.Contains("could not be written in the other language", note, StringComparison.Ordinal);
        Assert.Contains("no list of trigger functions", note, StringComparison.Ordinal);
        Assert.True(map.Lua);
        Assert.Equal(script, map.Script);
    }

    // The next save has to know whose triggers the script has.
    [Fact]
    public void Such_a_script_is_not_taken_for_the_one_that_stays()
    {
        using var map = EditedMap.Small();
        map.Map.Store.Write([(@"scripts\war3map.j", "// mine"u8.ToArray())]);
        map.Rewrite(script => script + "\nfunction Mine()\nend\n");
        map.Info(Switch);
        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        map.Save();
        map.Reopen();
        Assert.DoesNotContain("gg_trg_", map.Script, StringComparison.Ordinal);

        map.Info(Switch);
        map.Save();

        Assert.Contains("gg_trg_Untitled_Trigger_001", map.Script, StringComparison.Ordinal);
    }

    // As another tool leaves one, or a save that stopped halfway.
    [Fact]
    public void One_in_the_other_language_that_lies_there_already_is_not_taken_for_the_maps()
    {
        using var map = EditedMap.Small();
        map.Map.Store.Write([("war3map.j", "// an old one\nfunction main takes nothing returns nothing\nendfunction\n"u8.ToArray())]);

        map.Info(Switch);
        var note = map.Save();

        Assert.Contains("war3map.j was in the map already", note, StringComparison.Ordinal);
        Assert.False(map.Lua);
        Assert.Contains("call InitBlizzard(  )", map.Script, StringComparison.Ordinal);

        map.Info(Switch);
        note = map.Save();

        Assert.DoesNotContain("already", note, StringComparison.Ordinal);
        Assert.True(map.Lua);
        Assert.Null(map.OnDisk("war3map.j"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_that_a_failed_save_left_is_written_again_without_a_word_or_stays_out_of_it(bool back)
    {
        using var map = EditedMap.Small();
        var script = map.Script;
        map.Info(Switch);
        map.SaveHalf("war3map.w3i");
        Assert.NotNull(map.OnDisk("war3map.j"));
        Assert.NotNull(map.OnDisk("war3map.lua"));
        if (back)
        {
            map.Info(Switch);
        }

        Assert.DoesNotContain("already", map.Save(), StringComparison.Ordinal);

        Assert.Equal(back, map.Lua);
        Assert.Contains(back ? script : "call InitBlizzard(  )", map.Script, StringComparison.Ordinal);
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

    // It has its triggers in the script alone.
    [Fact]
    public void A_protected_map_says_that_it_cannot()
    {
        using var map = EditedMap.Protected();

        Assert.Equal(
            "The map's script has code that is in none of its other files, as a protected map's has, and would lose it: Trig_Kill_Actions, InitTrig_Kill, "
            + "InitTrig_Kill()",
            map.Triggers.AgainstOtherLanguage());
    }

    // As when another program has changed the info.
    [Fact]
    public void A_protected_map_keeps_its_script()
    {
        using var map = EditedMap.Protected();
        var script = map.Script;

        map.Info(Switch);
        var note = map.Save();
        map.Reopen();
        var again = map.Save();

        Assert.StartsWith("The script could not be written in the other language, so the game cannot start the map: The map's script has code", note);
        Assert.Equal(note, again);
        Assert.Equal(script, map.Script);
        Assert.Single(ScriptFile.Names, file => map.OnDisk(file) != null);
    }

    // Nobody can tell then what of the script is from a file that War3Net cannot read.
    [Theory]
    [InlineData("war3map.w3r")]
    [InlineData("war3map.w3c")]
    [InlineData("war3mapUnits.doo")]
    public void A_map_keeps_its_script_when_it_cannot_be_compared_with_the_files(string broken)
    {
        using var map = EditedMap.Small();
        map.Map.Store.Write([(broken, [1, 2, 3])]);
        map.Rewrite(script => script + "\nfunction Mine()\nend\n");
        var script = map.Script;

        map.Info(Switch);
        var note = map.Save();

        Assert.Contains("code that is in none of its other files cannot be told", note, StringComparison.Ordinal);
        Assert.StartsWith("Whether the map's script has code", map.Triggers.AgainstOtherLanguage(), StringComparison.Ordinal);
        Assert.Equal(script, map.Script);
        Assert.Null(map.OnDisk("war3map.j"));
    }

    // As when another tool, such as JassHelper, goes over the script between two saves.
    [Fact]
    public void A_save_after_it_leaves_what_was_put_into_the_new_script()
    {
        using var map = EditedMap.Small();
        map.Info(Switch);
        map.Save();
        map.Map.Store.Write([("war3map.j", [.. map.OnDisk("war3map.j")!, .. "\nfunction Mine takes nothing returns nothing\nendfunction\n"u8])]);

        map.Regions(regions => regions.Add(new Region { Name = "New", Left = -256f, Bottom = -128f, Right = 256f, Top = 128f, AmbientSound = "" }));
        map.Save();

        Assert.Contains("gg_rct_New", map.Script, StringComparison.Ordinal);
        Assert.Contains("function Mine takes", map.Script, StringComparison.Ordinal);
    }

    // The game makes each that is not marked, and the script this one.
    [Fact]
    public void A_tree_that_drops_an_item_from_then_on_is_marked_as_the_scripts_to_make()
    {
        using var map = EditedMap.Small();
        var type = "LTlt".FromRawcode();
        map.Doodads(doodads => doodads.Add(new DoodadData
        {
            TypeId = type,
            SkinId = type,
            Scale = Vector3.One,
            Life = 100,
            MapItemTableId = -1,
            State = DoodadState.Normal,
            ItemTableSets = { new RandomItemSet { Items = { new RandomItemSetItem { ItemId = "ratf".FromRawcode(), Chance = 100 } } } },
        }));
        map.Info(Switch);
        map.Save();

        Assert.Contains("CreateDestructable", map.Script, StringComparison.Ordinal);
        using var reader = new BinaryReader(new MemoryStream(map.OnDisk(MapDoodads.FileName)!));
        Assert.True(ScriptMade.Is(Assert.Single(reader.ReadMapDoodads().Doodads)));
    }

    [Theory]
    [InlineData("function Mine()\nend\n")]
    [InlineData("print(\"bundle\")\n")]
    [InlineData("local __main = main\nfunction main()\n  __main()\n  print(\"bundle\")\nend\n")]
    public void A_map_with_code_in_its_script_alone_says_that_it_cannot(string code)
    {
        using var map = EditedMap.Small();
        Assert.Null(map.Triggers.AgainstOtherLanguage());

        map.Rewrite(script => script + "\n" + code);

        Assert.StartsWith("The map's script has code that is in none of its other files", map.Triggers.AgainstOtherLanguage());
    }

    // Their names say more than lines do, of which a protected map's first ones can be the middle of a text.
    [Theory]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void The_functions_that_would_be_lost_are_named_before_the_lines(string end)
    {
        using var map = EditedMap.Small();
        map.Rewrite(script => ("print(\"first\")\n" + script + "\nfunction Mine()\nend\n").ReplaceLineEndings(end));

        Assert.EndsWith(" would lose it: Mine, print(\"first\")", map.Triggers.AgainstOtherLanguage());
    }

    [InstallFact]
    public void A_line_in_a_function_of_World_Editors_counts()
    {
        using var map = EditedMap.Of("Maps/FrozenThrone/(2)EchoIsles.w3x");
        map.Rewrite(script => script.Replace("    call InitBlizzard(  )", "    call InitBlizzard(  )\r\n    call FogEnable( false )", StringComparison.Ordinal));

        Assert.EndsWith(" would lose it: call FogEnable( false )", map.Triggers.AgainstOtherLanguage());
    }

    // As some tools take out the file with the placed units, which the game does not read.
    [InstallFact]
    public void A_map_with_its_units_in_the_script_alone_says_that_it_cannot()
    {
        using var map = EditedMap.Unpacked("Maps/FrozenThrone/(2)EchoIsles.w3x");
        File.Delete(Path.Combine(map.Location, "war3mapUnits.doo"));
        map.Reopen();

        Assert.EndsWith("Unit000007_DropItems, Unit000008_DropItems, …", map.Triggers.AgainstOtherLanguage());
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
        output.WriteLine(map.Save());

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
        output.WriteLine(map.Save());
        Assert.True(map.Lua);
        Assert.Contains("RemoveLocation(nil)", map.Script, StringComparison.Ordinal);
    }

    // What else the save changed is in neither script then.
    [InstallTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void What_was_saved_while_the_script_stayed_is_in_it_later(bool back)
    {
        using var map = EditedMap.Of("Maps/FrozenThrone/(2)EchoIsles.w3x");
        var (trigger, _) = AddAction(map, "call RemoveLocation(null)");
        map.Triggers.Edit(edits => edits.SetOptions(trigger, new TriggerOptions(Enabled: false)));
        map.Save();
        map.Info(Switch);
        map.Triggers.Edit(edits => edits.SetOptions(trigger, new TriggerOptions(Enabled: true)));
        map.Regions(regions => regions.Add(new Region { Name = "New", Left = -256f, Bottom = -128f, Right = 256f, Top = 128f, AmbientSound = "" }));
        map.Save();
        Assert.DoesNotContain("gg_rct_New", map.Script, StringComparison.Ordinal);

        if (back)
        {
            map.Info(Switch);
        }
        else
        {
            map.Triggers.Edit(edits => edits.Delete(trigger));
        }

        map.Save();

        Assert.Equal(!back, map.Lua);
        Assert.Contains("gg_rct_New", map.Script, StringComparison.Ordinal);
        Assert.Equal(back, map.Script.Contains("call RemoveLocation(null)", StringComparison.Ordinal));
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
