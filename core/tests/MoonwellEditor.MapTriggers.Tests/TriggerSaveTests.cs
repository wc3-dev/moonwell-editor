using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Triggers;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Import;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using War3Net.IO.Mpq;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>Edits of a map's triggers: undo, what a save writes, and what the script has afterwards.</summary>
public sealed class TriggerSaveTests
{
    private const string WarChasers = InstallMaps.WarChasers;
    private const string Hollow = InstallMaps.ForgottenHollow;
    private const string Made = "Untitled Trigger 001";
    private const string Layout = "war3map.triggerlayout.json";
    private const string Imports = "war3map.imp";

    [InstallTheory]
    [InlineData(WarChasers, MapLanguage.Jass)]
    [InlineData(Hollow, MapLanguage.Lua)]
    public void The_tree_says_what_language_the_scripts_are_in(string path, MapLanguage language)
    {
        using var map = EditedMap.Of(path);

        Assert.Equal(language, map.Triggers.Tree.Language);
        Assert.Null(map.Triggers.Tree.Problem);
    }

    [InstallFact]
    public void Music_is_told_from_the_maps_other_sounds()
    {
        using var map = EditedMap.Of(WarChasers);

        var things = map.Triggers.Names.Things;

        Assert.Equal(
            ["HeroicVictory", "Human1", "NightElfVictory", "Undead1", "Undead2"],
            things.Where(thing => thing.Type == MapThing.Music).Select(thing => thing.Name).Order());
        Assert.Contains(new MapThing("sound", "gg_snd_AutoCastButtonClick1", "AutoCastButtonClick1"), things);
    }

    // Its file does not say that it has no local angles, and the name is long enough to be read as three of them.
    [Fact]
    public void A_camera_of_a_map_from_before_1_31_has_its_whole_name()
    {
        using var map = EditedMap.Small();
        map.Info(info => info.FormatVersion = MapInfoFormatVersion.v25);
        map.CamerasFile(file =>
        {
            (file.FormatVersion, file.UseNewFormat) = (MapCamerasFormatVersion.v0, false);
            file.Cameras.Clear();
            file.Cameras.Add(new Camera { Name = "Intro Camera 01" });
        });

        Assert.Contains(new MapThing("camerasetup", "gg_cam_Intro_Camera_01", "Intro Camera 01"), map.Triggers.Names.Things);
    }

    // As when the game was updated beside the editor, which then does not find its files where they were. A save asks for the triggers to
    // tell whether the map is a melee map.
    [Fact]
    public void A_map_is_saved_when_the_games_list_of_functions_cannot_be_read()
    {
        using var map = EditedMap.Small(functions: _ => throw new InvalidDataException("a file is not BLTE-encoded"));
        map.Cameras(cameras => cameras.Add(new Camera { Name = "Intro" }));

        Assert.Equal("", map.Save());

        Assert.Contains("gg_cam_Intro", map.Script);
    }

    [InstallFact]
    public void An_edit_is_unsaved_until_it_is_undone()
    {
        using var map = EditedMap.Of(WarChasers);

        AddTrigger(map);

        Assert.True(map.Map.State().Dirty);
        Assert.Equal(1, map.Triggers.Changes());
        Assert.Contains(map.Triggers.Tree.Items, item => item.Name == Made);
        Assert.True(map.Map.Undo());
        Assert.False(map.Map.State().Dirty);
        Assert.DoesNotContain(map.Triggers.Tree.Items, item => item.Name == Made);
        Assert.True(map.Map.Redo());
        Assert.Contains(map.Triggers.Tree.Items, item => item.Name == Made);
    }

    [InstallFact]
    public void An_edit_that_is_refused_or_changes_nothing_is_no_step_to_undo()
    {
        using var map = EditedMap.Of(WarChasers);
        var trigger = map.Triggers.Tree.Items.First(item => item.Kind == TriggerItemKind.Trigger);

        Assert.Throws<RefusedException>(() => map.Triggers.Edit(edits => edits.Rename(edits.Add(TriggerItemKind.Trigger, 0), "   ")));
        map.Triggers.Edit(edits => edits.Rename(trigger.Id, trigger.Name));

        Assert.False(map.Map.State().CanUndo);
        Assert.Equal(0, map.Triggers.Changes());
    }

    [InstallTheory]
    [InlineData(WarChasers, "war3map.j", "call TriggerRegisterTimerEventPeriodic( gg_trg_Untitled_Trigger_001, 2 )",
        "call CreateNUnitsAtLoc( 1, 'hfoo', Player(0), GetRectCenter(GetPlayableMapRect()), bj_UNIT_FACING )",
        "call InitTrig_Untitled_Trigger_001(  )")]
    [InlineData(Hollow, "war3map.lua", "\nTriggerRegisterTimerEventPeriodic(gg_trg_Untitled_Trigger_001, 2)\n",
        "\nCreateNUnitsAtLoc(1, FourCC(\"hfoo\"), Player(0), GetRectCenter(GetPlayableMapRect()), bj_UNIT_FACING)\n",
        "\nInitTrig_Untitled_Trigger_001()\n")]
    public void A_save_writes_the_script_and_the_trigger_files_and_nothing_else(string path, string script, params string[] lines)
    {
        using var map = EditedMap.Of(path);
        string[] others = ["war3map.w3u", "war3map.doo", "war3mapUnits.doo", "war3map.w3e", "war3map.w3i", "war3map.wts"];
        var kept = others.Select(map.OnDisk).ToList();
        var id = AddTrigger(map);
        map.Triggers.Edit(edits =>
        {
            edits.AddFunction(id, new FunctionPlace(), FunctionKind.Event, "TriggerRegisterTimerEventPeriodic");
            edits.AddFunction(id, new FunctionPlace(), FunctionKind.Action, "CreateNUnitsAtLoc");
        });

        var report = map.Map.Save();

        Assert.Equal([script, "war3map.wtg", "war3map.wct"], report.Written);
        Assert.Equal("", report.Note);
        Assert.False(map.Map.State().Dirty);
        Assert.Equal(kept, others.Select(map.OnDisk));
        Assert.All(lines, line => Assert.Contains(line, map.Script));
        map.Reopen();
        Assert.Null(map.Triggers.Tree.Problem);
        Assert.Contains(map.Triggers.Tree.Items, item => item.Id == id && item.Name == Made);
        Assert.Empty(map.Map.Save().Written);
    }

    // Another version of the editor has the cards on a grid, and puts them there.
    [Fact]
    public void The_cards_places_stay_in_the_map_and_the_imports_list_their_file_once()
    {
        using var map = EditedMap.Small();
        var (one, other) = (AddTrigger(map), AddTrigger(map));
        map.Save();
        PutCards(map, one, other);
        var places = LayoutOf(map);

        map.Triggers.Edit(edits => edits.Rename(one, "Another Name"));
        Assert.DoesNotContain(Layout, map.Map.Save().Written);
        Assert.Equal(places, LayoutOf(map));
        Assert.Single(ImportsOf(map), Layout);

        map.Triggers.Edit(edits => edits.Delete(other));
        Assert.Contains(Layout, map.Map.Save().Written);
        Assert.Contains($"\"{one}\"", LayoutOf(map));
        Assert.DoesNotContain($"\"{other}\"", LayoutOf(map));

        Assert.True(map.Map.Undo());
        map.Map.Save();
        Assert.Contains($"\"{other}\"", LayoutOf(map));
        Assert.Single(ImportsOf(map), Layout);
    }

    [InstallFact]
    public void Without_a_map_info_that_can_be_read_the_triggers_are_saved_and_the_script_stays()
    {
        using var map = EditedMap.Of(WarChasers);
        map.Map.Store.Write([("war3map.w3i", new byte[] { 1, 2, 3 })]);
        map.Reopen();
        var script = map.Script;
        AddTrigger(map);
        map.Map.Part<ObjectsPart>().Set(ObjectKind.Unit, "hfoo", [new NewValue("uhpm", 0, "500")]);

        var report = map.Map.Save();

        Assert.Equal(["war3map.w3u", "war3map.wtg", "war3map.wct", Layout, Imports], report.Written);
        Assert.StartsWith(Texts.Get("script.failed", ("reason", "")), report.Note);
        Assert.Equal(script, map.Script);
        Assert.StartsWith(Texts.Get("script.failed", ("reason", "")), map.Save());
        Assert.False(map.Map.State().Dirty);
        Assert.Equal(MapLanguage.Jass, map.Triggers.Tree.Language);
    }

    [InstallFact]
    public void Triggers_that_cannot_be_written_as_script_are_saved_and_the_script_keeps_the_ones_it_had()
    {
        using var map = EditedMap.Of(WarChasers);
        var script = map.Script;
        var id = AddTrigger(map);
        map.Triggers.Edit(edits => edits.AddFunction(id, new FunctionPlace(), FunctionKind.Action, "KillUnit"));
        map.Triggers.Edit(edits => edits.DeleteFunction(id, "0"));
        map.Triggers.Edit(edits => edits.AddFunction(id, new FunctionPlace(), FunctionKind.Action, "SetVariable"));

        var report = map.Map.Save();

        Assert.Equal(["war3map.wtg", "war3map.wct", Layout, Imports], report.Written);
        Assert.Contains(Made, report.Note);
        Assert.Equal(script, map.Script);
    }

    // World Editor saves such a map with both, which JASS does not compile with.
    [InstallTheory]
    [InlineData("Maps/FrozenThrone/(2)EchoIsles.w3x")]
    [InlineData("Maps/FrozenThrone/Community/2023Season2/(2)EchoIsles_S2_v2.2.w3x")]
    public void Two_triggers_with_one_name_in_the_script_stay_out_until_one_has_another(string path)
    {
        using var map = EditedMap.Of(path);
        var other = 0;
        map.Triggers.Edit(edits =>
        {
            foreach (var name in new[] { "Kill it", "Another" })
            {
                other = edits.Add(TriggerItemKind.Trigger, 0);
                edits.Rename(other, name);
                edits.AddFunction(other, new FunctionPlace(), FunctionKind.Action, "DoNothing");
            }
        });
        map.Save();
        using var reader = new BinaryReader(new MemoryStream(map.OnDisk("war3map.wtg")!));
        var file = reader.ReadMapTriggers(War3Net.Build.Script.TriggerData.Default);
        file.TriggerItems.Single(item => item.Name == "Another").Name = "Kill_it";
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(file);
        map.Map.Store.Write([("war3map.wtg", bytes.ToArray())]);
        map.Reopen();
        var script = map.Script;

        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        Assert.Contains("\"Kill it\" and \"Kill_it\" have the same name in the script", map.Save(), StringComparison.Ordinal);
        Assert.Equal(script, map.Script);

        map.Triggers.Edit(edits => edits.Rename(other, "Kill it too"));
        Assert.Equal("", map.Save());
        Assert.Contains("function InitTrig_Kill_it_too", map.Script, StringComparison.Ordinal);
        Assert.DoesNotContain("InitTrig_Another", map.Script, StringComparison.Ordinal);
    }

    // A protected map's triggers are in its script alone. The first save gives it trigger files with the new ones.
    [InstallFact]
    public void A_map_without_trigger_files_keeps_the_triggers_in_its_script_through_every_save()
    {
        using var map = EditedMap.Unpacked(WarChasers);
        File.Delete(Path.Combine(map.Location, "war3map.wtg"));
        File.Delete(Path.Combine(map.Location, "war3map.wct"));
        map.Reopen();
        var script = map.Script;
        foreach (var others in new string[][] { [Layout, Imports], [] })
        {
            AddTrigger(map);

            var report = map.Map.Save();

            Assert.Equal(["war3map.wtg", "war3map.wct", .. others], report.Written);
            Assert.Contains(Texts.Get("script.triggersLost"), report.Note);
            Assert.Equal(script, map.Script);
        }
    }

    [InstallFact]
    public void Triggers_are_read_only_when_a_file_they_are_saved_in_is_under_another_locale()
    {
        using var source = EditedMap.Of(WarChasers);
        using var map = EditedMap.Made("localized.w3x", path =>
        {
            MpqFile Packed(string name, MpqLocale locale) => MpqFile.New(new MemoryStream(source.OnDisk(name)!), name, locale);

            using var archive = new MemoryStream();
            List<MpqFile> files =
            [
                Packed("war3map.wtg", MpqLocale.Neutral), Packed("war3map.wct", MpqLocale.Neutral), Packed("war3map.j", (MpqLocale)0x407),
            ];
            MpqArchive.Create(archive, files, new MpqArchiveCreateOptions(), leaveOpen: true).Dispose();
            File.WriteAllBytes(path, archive.ToArray());
        });

        Assert.Contains("war3map.j", map.Triggers.Tree.Problem);
        var refused = Assert.Throws<RefusedException>(() => map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0)));
        Assert.Equal(map.Triggers.Tree.Problem, refused.Message);
    }

    // A map is never without a file it once had, so an undo has to write it as it would have been.
    [InstallFact]
    public void An_undo_after_a_save_writes_the_trigger_files_back_on_a_map_that_had_none()
    {
        using var map = EditedMap.Made("map", path =>
        {
            Directory.CreateDirectory(path);
            foreach (var file in Directory.EnumerateFiles(Fixtures.PathOf("we-3.0")))
            {
                File.Copy(file, Path.Combine(path, Path.GetFileName(file)));
            }
        });
        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

        var report = map.Map.Save();

        Assert.Equal(["war3map.wtg", "war3map.wct"], report.Written);
        Assert.StartsWith("The triggers were saved, but the map has no war3map.", report.Note);
        Assert.True(map.Map.Undo());
        Assert.True(map.Map.State().Dirty);
        Assert.Equal(["war3map.wtg", "war3map.wct"], map.Map.Save().Written);
        map.Reopen();
        Assert.Null(map.Triggers.Tree.Problem);
        Assert.Equal(TriggerItemKind.Root, Assert.Single(map.Triggers.Tree.Items).Kind);
    }

    // As when it was copied from another map's script.
    [InstallFact]
    public void A_banner_in_the_users_own_code_starts_no_part_of_the_script()
    {
        const string Rule = "//***************************************************************************";
        using var map = EditedMap.Of(WarChasers);
        var (script, header) = (map.Script, map.Triggers.Tree.HeaderCode);
        var copied = string.Concat(new[] { "Regions", "Triggers", "Items" }.Select(title => $"{Rule}\n//*\n//*  {title}\n//*\n{Rule}\n\n"));

        map.Triggers.Edit(edits => edits.SetHeader(null, copied + "function Mine takes nothing returns nothing\nendfunction"));
        Assert.Equal("", map.Save());
        map.Regions(regions => regions[0].Left -= 32);
        Assert.Equal("", map.Save());
        Assert.Equal(1, Regex.Count(map.Script, "function Mine "));

        map.Triggers.Edit(edits => edits.SetHeader(null, header));
        map.Regions(regions => regions[0].Left += 32);
        Assert.Equal("", map.Save());
        Assert.Equal(Unspaced(script), Unspaced(map.Script));
    }

    // Where World Editor's JassHelper puts it (2026-12-27): the game takes a native only before the first function, and once.
    [InstallFact]
    public void A_native_in_the_users_own_code_goes_right_behind_the_globals()
    {
        const string Rule = "//***************************************************************************";
        const string Banner = $"{Rule}\n//*\n//*  Regions\n//*\n{Rule}\n\n";
        const string Mine = "function Mine takes nothing returns nothing\nendfunction";
        using var map = EditedMap.Of(WarChasers);
        var header = map.Triggers.Tree.HeaderCode;
        var script = map.Script;

        map.Triggers.Edit(edits =>
        {
            edits.SetHeader(null, $"{Banner}{Mine}\nnative UnitAlive takes unit id returns boolean");
            edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "native UnitAlive takes unit u returns boolean");
        });
        Assert.Equal("", map.Save());
        Assert.Contains("\nendglobals\nnative UnitAlive takes unit u returns boolean\n\nfunction ", map.Script);
        Assert.Equal(1, Regex.Count(map.Script, "native "));

        // The user's code is still known as theirs.
        map.Regions(regions => regions[0].Left -= 32);
        Assert.Equal("", map.Save());
        map.Regions(regions => regions[0].Left += 32);
        AddTrigger(map);
        Assert.Equal("", map.Save());
        Assert.Equal(1, Regex.Count(map.Script, "function Mine "));
        Assert.Equal(1, Regex.Count(map.Script, "native "));

        map.Triggers.Edit(edits =>
        {
            edits.SetHeader(null, header);
            foreach (var item in map.Triggers.Tree.Items.Where(item => item.Name is "Untitled Script 001" or Made))
            {
                edits.Delete(item.Id);
            }
        });
        Assert.Equal("", map.Save());
        Assert.Equal(Unspaced(script), Unspaced(map.Script));
    }

    // A script item without the file with its text looks as if it had none.
    [Fact]
    public void Code_that_only_the_script_has_stays_there()
    {
        using var map = EditedMap.Small();
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nreturn 1\nend"));
        Assert.Equal("", map.Save());
        File.Delete(Path.Combine(map.Location, "war3map.wct"));
        map.Reopen();

        Assert.Throws<RefusedException>(() => map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0)));
        map.Regions(regions => regions.Add(new Region { Name = "New one", Left = -64f, Bottom = -32f, Right = 64f, Top = 32f, AmbientSound = "" }));
        map.Save();

        Assert.Contains("function Mine()", map.Script);
    }

    // World Editor's save drops a file that is not in the list.
    [Fact]
    public void The_file_with_the_cards_comes_into_the_imports_after_a_save_that_failed_at_those()
    {
        using var map = EditedMap.Small();
        var (one, other) = (AddTrigger(map), AddTrigger(map));
        map.Save();
        PutCards(map, one, other);
        map.Triggers.Edit(edits => edits.Delete(other));

        map.SaveHalf(Imports);
        Assert.DoesNotContain($"\"{other}\"", LayoutOf(map));
        Assert.DoesNotContain(Layout, ImportsOf(map));

        map.Save();

        Assert.Contains(Layout, ImportsOf(map));
    }

    // World Editor's suffix tells those of one name apart.
    [Fact]
    public void An_object_is_named_with_its_suffix()
    {
        using var map = EditedMap.Small();
        Assert.Equal("Footman", map.Triggers.Names.ObjectName(ObjectKind.Unit, "hfoo"));

        map.Map.Part<ObjectsPart>().Set(ObjectKind.Unit, "hfoo", [new NewValue("unsf", 0, "(Evil)")]);

        Assert.Equal("Footman (Evil)", map.Triggers.Names.ObjectName(ObjectKind.Unit, "hfoo"));
        Assert.Null(map.Triggers.Names.ObjectName(ObjectKind.Unit, "none"));
    }

    // As World Editor 3.0.1 has it (2026-12-24): the part for triggers is only there when one of them is on.
    [InstallTheory]
    [InlineData(InstallMaps.LostTemple)]
    [InlineData(InstallMaps.EkrezemsMaze)]
    public void A_map_whose_triggers_all_went_takes_placed_things_and_triggers_as_before(string path)
    {
        using var map = EditedMap.Of(path);
        var before = map.Script;
        var triggers = map.Triggers.Tree.Items.Where(item => item.Kind == TriggerItemKind.Trigger).Select(item => item.Id).ToList();

        map.Triggers.Edit(edits => triggers.ForEach(trigger => edits.SetOptions(trigger, new TriggerOptions(Enabled: false))));
        Assert.Equal(EditedMap.NoMelee("triggers of its own"), map.Save());
        Assert.DoesNotMatch(@"//\*  Triggers\n|InitTrig_|InitCustomTriggers", map.Script);
        Assert.Contains("gg_trg_", map.Script);

        map.Triggers.Edit(edits => triggers.ForEach(edits.Delete));
        Assert.Equal("", map.Save());
        Assert.DoesNotContain("gg_trg_", map.Script);

        var without = map.Script;
        map.Regions(regions => regions.Add(new Region { Name = "New one", Left = -64f, Bottom = -32f, Right = 64f, Top = 32f, AmbientSound = "" }));
        Assert.Equal("", map.Save());
        Assert.Matches(@"function CreateRegions(?s:.*)gg_rct_New_one = Rect(?s:.*)function InitCustomPlayerSlots", map.Script);

        map.Regions(regions => regions.RemoveAt(regions.Count - 1));
        Assert.Equal("", map.Save());
        Assert.Equal(without, map.Script);

        Assert.True(map.Map.Undo());
        Assert.True(map.Map.Undo());
        Assert.Equal("The map counts as a melee map now.", map.Save());
        Assert.Equal(before, map.Script);
    }

    [InstallFact]
    public void A_script_a_failed_save_did_not_write_is_written_by_the_next_save()
    {
        using var map = EditedMap.Unpacked(WarChasers);
        AddTrigger(map);

        map.FailToSave("war3map.j");

        Assert.True(map.Map.State().Dirty);
        map.Map.Save();
        Assert.Contains("gg_trg_Untitled_Trigger_001", map.Script);
        Assert.False(map.Map.State().Dirty);
    }

    // The script is written before the files it is made from, so it can be ahead of all of them.
    [InstallFact]
    public void A_script_a_failed_save_wrote_is_put_back_when_what_it_was_made_from_is_undone()
    {
        using var map = EditedMap.Unpacked(WarChasers);
        var script = map.Script;
        var trigger = AddTrigger(map);
        map.Map.Part<ObjectsPart>().Set(ObjectKind.Unit, "hfoo", [new NewValue("uhpm", 0, "500")]);
        Name(map, trigger, map.FreeUnit());

        map.SaveHalf("war3map.wtg");
        Assert.Contains("gg_trg_Untitled_Trigger_001", map.Script);
        while (map.Map.Undo())
        {
        }

        Assert.True(map.Map.State().Dirty);
        Assert.Equal("", map.Map.Save().Note);

        Assert.Equal(script, map.Script);
        Assert.False(map.Map.State().Dirty);
    }

    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void A_unit_named_for_the_first_time_gets_its_variable_and_is_set_where_it_is_made(string path)
    {
        using var map = EditedMap.Of(path);
        var name = map.FreeUnit();
        Name(map, AddTrigger(map), name);

        var report = map.Map.Save();

        Assert.Equal("", report.Note);
        Assert.Matches(map.Lua ? $"(?m)^{name} = nil$" : $@"(?m)^\s*unit\s+{name}\s*= null$", map.Script);
        Assert.Matches($@"(?m)^\s*(set )?{name} = \w*CreateUnit\w*\(", map.Script);
        Assert.Matches($@"KillUnit\(\s*{name}\s*\)", map.Script);
        Assert.True(map.Map.Undo());
        Assert.True(map.Map.Undo());
        Assert.Equal("", map.Map.Save().Note);
        Assert.DoesNotContain("KillUnit( " + name, map.Script);
    }

    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void A_destructable_named_for_the_first_time_is_marked_as_the_scripts_and_no_longer_when_nothing_names_it(string path)
    {
        using var map = EditedMap.Of(path);
        var script = map.Script;
        var placed = map.OnDisk(MapDoodads.FileName)!;
        var tree = DoodadsOf(placed).First(each => each.State == DoodadState.Normal && TestGame.Install
            .Kind(ObjectKind.Destructable).Object(each.TypeId.ToRawcode()) != null);
        var name = TriggerNames.Destructable(tree.TypeId.ToRawcode(), tree.CreationNumber);
        var trigger = AddTrigger(map);
        map.Triggers.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "KillDestructable"));
        map.Triggers.Edit(edits => edits.SetParameter(trigger, "0/p0", ParameterKind.Variable, name));

        var report = map.Map.Save();

        Assert.Equal("", report.Note);
        Assert.Equal([map.Lua ? "war3map.lua" : "war3map.j", MapDoodads.FileName, "war3map.wtg", "war3map.wct"], report.Written);
        Assert.Matches($@"(?m)^\s*(set )?{name} = \w*CreateDestructable\w*\(", map.Script);
        Assert.Equal([name], Marked(map.OnDisk(MapDoodads.FileName)!).Except(Marked(placed)));

        while (map.Map.Undo())
        {
        }

        Assert.Equal("", map.Map.Save().Note);
        Assert.Equal(placed, map.OnDisk(MapDoodads.FileName));
        Assert.Equal(Unspaced(script), Unspaced(map.Script));
    }

    [InstallFact]
    public void A_variable_the_users_own_lua_has_by_a_wrong_name_is_told_after_the_save()
    {
        using var map = EditedMap.Of(Hollow);
        var trigger = AddTrigger(map);
        map.Triggers.Edit(edits =>
        {
            edits.AddVariable(new VariableInput("Life", "real", false, 0, ""), 0);
            edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Event, "TriggerRegisterVariableEvent");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Variable, "Life");
            var line = edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "CustomScriptCode");
            edits.SetParameter(trigger, line + "/p0", ParameterKind.Value, "print(udg_Life)");
        });

        Assert.Equal(Texts.Get("trigger.nameInGlobals", ("name", "udg_Life"), ("places", $"\"{Made}\"")), map.Map.Save().Note);
        Assert.Contains("\nglobals(function(_ENV)\nudg_Life = 0.0\nend)\n", map.Script);
    }

    // A list that was read once and kept would not have it.
    [InstallFact]
    public void What_was_just_placed_can_be_chosen_by_its_name_in_the_script()
    {
        using var map = EditedMap.Of(WarChasers);
        var trigger = AddTrigger(map);
        map.Triggers.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Event, "TriggerRegisterEnterRectSimple"));
        Assert.DoesNotContain(Regions(), choice => choice.Text == "Région <gen>");

        map.Regions(regions => regions.Add(new Region { Name = "Région", AmbientSound = "" }));

        Assert.Equal("gg_rct_R__gion", Assert.Single(Regions(), choice => choice.Text == "Région <gen>").Value);

        IReadOnlyList<Choice> Regions() => map.Triggers.Document.Choices(trigger, "0/p0", map.Triggers.Names).Variables;
    }

    // As a map that was released so that nobody can read its triggers. The first save gives it trigger files.
    [Theory]
    [InlineData("function Mine()\nend", "Mine", false)]
    [InlineData("function Mine()\nend", "Mine", true)]
    [InlineData("do\nlocal function Mine() end\nend", "do, local function Mine() end", false)]
    [InlineData("do\nlocal function Mine() end\nend", "do, local function Mine() end", true)]
    public void A_map_without_trigger_files_keeps_its_own_code_too(string code, string named, bool opensAgain)
    {
        using var map = EditedMap.Small(triggers: false);
        map.Rewrite(script => script.ReplaceLineEndings("\n").Replace(
            "function InitCustomPlayerSlots()", $"{code}\n\nfunction InitCustomPlayerSlots()", StringComparison.Ordinal));
        var before = map.Script;
        for (var i = 0; i < 2; i++)
        {
            map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

            Assert.Equal(WouldLose(named), map.Save());
            Assert.Equal(before, map.Script);
            if (opensAgain)
            {
                map.Reopen();
            }
        }
    }

    [Fact]
    public void A_map_without_trigger_files_keeps_its_variables_too()
    {
        using var map = EditedMap.Small(triggers: false);
        map.Rewrite(script => "udg_Kills = 0\r\n" + script);

        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

        Assert.Equal(WouldLose("udg_Kills"), map.Save());
        Assert.Contains("udg_Kills = 0", map.Script);
    }

    // Beside the user's own, which are known.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_function_put_into_the_script_by_hand_stays_until_the_triggers_have_it(bool opensAgain)
    {
        using var map = EditedMap.Small();
        map.Triggers.Edit(edits => edits.SetHeader(null, "function Known()\nend"));
        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        Assert.Equal("", map.Save());
        map.Rewrite(script => script.ReplaceLineEndings("\n").Replace(
            "function InitCustomTriggers()", "function Mine()\nend\n\nfunction InitCustomTriggers()", StringComparison.Ordinal));

        AddTrigger(map);
        Assert.Equal(WouldLose("Mine"), map.Save());
        Assert.Contains("function Mine()", map.Script);
        if (opensAgain)
        {
            map.Reopen();
        }

        map.Triggers.Edit(edits => edits.SetHeader(null, "function Known()\nend\n\nfunction Mine()\nend"));

        Assert.Equal("", map.Save());
        Assert.Equal(1, Regex.Count(map.Script, @"function Mine\(\)"));
        Assert.Contains("gg_trg_Untitled_Trigger_002", map.Script);
    }

    // The game would not start the map.
    [InstallTheory]
    [InlineData("udg_Target", "udg_Point")]
    [InlineData("udg_Target", "gg_unit_hfoo_9999")]
    [InlineData("udg_Target", "gg_trg_Gone")]
    public void Own_jass_that_names_what_the_map_does_not_have_stays_out(string there, string gone)
    {
        using var map = EditedMap.Of(WarChasers);
        map.Triggers.Edit(edits => edits.AddVariable(new VariableInput("Target", "location", false, 0, ""), 0));
        var code = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Script, 0));
        Use(there);
        Assert.Equal("", map.Save());
        var script = map.Script;

        Use(gone);
        Assert.Equal(Texts.Get("script.triggersKept", ("reason", Texts.Get("script.notDeclared", ("name", gone)))), map.Save());
        Assert.Equal(script, map.Script);
        Use(there);

        Assert.Equal("", map.Save());

        void Use(string name) => map.Triggers.Edit(edits => edits.SetCode(
            code,
            "function Mine takes unit udg_Parameter returns nothing\n// udg_Comment\nlocal unit udg_Local = udg_Parameter\n"
            + $"call BJDebugMsg(\"udg_Text\")\ncall DoNothing()\nif {name} == null then\nendif\nendfunction"));
    }

    [InstallTheory]
    [InlineData("call Nope()", "Nope")]
    [InlineData("call TimerStart(CreateTimer(), 1, false, function Nope)", "Nope")]
    [InlineData("call BJDebugMsg(I2S(Nope (2)))", "Nope")]
    [InlineData("call Mine() // Nope()", null)]
    [InlineData("call ExecuteFunc(\"Nope()\")", null)]
    [InlineData("if (not(UnitAlive(null))) then\nendif", null)]
    [InlineData("call ForGroup(null, function CreateAllUnits)", null)] // the script's own
    [InlineData("call OfTheMap()", null)] // in the map's own Blizzard.j
    public void Own_jass_that_calls_what_is_nowhere_stays_out(string code, string? gone)
    {
        using var map = EditedMap.Of(WarChasers);
        map.Map.Store.Write([(@"scripts\Blizzard.j", "function OfTheMap takes nothing returns nothing\nendfunction"u8.ToArray())]);
        map.Reopen();
        map.Triggers.Edit(edits => edits.SetHeader(
            null, "native UnitAlive takes unit id returns boolean\nfunction Mine takes nothing returns nothing\nendfunction"));
        var trigger = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        foreach (var line in code.Split('\n'))
        {
            map.Triggers.Edit(edits => edits.AddFunction(
                trigger, new FunctionPlace(), FunctionKind.Action, "CustomScriptCode", [new GivenValue(ParameterKind.Value, line, null)]));
        }

        Assert.Equal(
            gone == null ? "" : Texts.Get("script.triggersKept", ("reason", Texts.Get("script.notDeclared", ("name", gone)))), map.Save());
        Assert.Equal(gone == null, map.Script.Contains(code.Split('\n')[0], StringComparison.Ordinal));
    }

    [InstallFact]
    public void Own_jass_can_have_a_function_that_is_called_like_a_variable()
    {
        using var map = EditedMap.Of(WarChasers);

        map.Triggers.Edit(edits => edits.SetCode(
            edits.Add(TriggerItemKind.Script, 0),
            "function udg_f takes nothing returns nothing\nendfunction\nfunction Mine takes nothing returns nothing\ncall udg_f()\nendfunction"));

        Assert.Equal("", map.Save());
        Assert.Contains("call udg_f()", map.Script);
    }

    // The second line has an end that is text.
    [Fact]
    public void A_string_that_goes_on_in_the_next_line_does_not_end_the_function_it_is_in()
    {
        using var map = EditedMap.Small(functions: _ => "[TriggerTypes]\nscriptcode=0,1,1,X,string\n[TriggerActions]\nCustomScriptCode=0,scriptcode\n"u8.ToArray());
        var trigger = AddTrigger(map);
        map.Triggers.Edit(edits =>
        {
            edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "CustomScriptCode");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Value, "-- x\nQ = \"a\\\nend\"");
        });
        Assert.Equal("", map.Save());

        map.Triggers.Edit(edits => edits.SetOptions(trigger, new TriggerOptions(Enabled: false)));

        Assert.Equal("", map.Save());
        Assert.DoesNotContain("Q = ", map.Script);
    }

    [Fact]
    public void Own_lua_that_makes_a_name_itself_is_not_told_of()
    {
        using var map = EditedMap.Small();

        map.Triggers.Edit(edits => edits.SetHeader(null, """
            udg_Own, udg_Other = 1, 2
            function Mine(udg_First, udg_Second) return udg_First + udg_Second end
            local udg_Local
            for udg_Key, udg_Value in pairs(Mine.udg_Field) do print(udg_Key, udg_Value, udg_Own, udg_Other, udg_Local, "udg_Text") end -- udg_Comment
            """));
        Assert.Equal("", map.Save());
        map.Triggers.Edit(edits => edits.SetHeader(null, "print(udg_Gone == nil, gg_rct_Gone)"));

        var note = Texts.Get("script.namesMissing", ("names", "gg_rct_Gone, udg_Gone"));
        Assert.Equal(note, map.Save());

        // Some code goes by that: it is told once.
        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        Assert.Equal("", map.Save());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Own_code_that_names_a_variable_that_is_gone_is_told(bool delete)
    {
        using var map = EditedMap.Small(functions: _ => "[TriggerTypes]\ninteger=0,1,1,Integer\n"u8.ToArray());
        var variable = map.Triggers.Edit(edits => edits.AddVariable(new VariableInput("Kills", "integer", false, 1, ""), 0));
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nprint(udg_Kills)\nend"));
        Assert.Equal("", map.Save());

        map.Triggers.Edit(edits =>
        {
            if (delete)
            {
                edits.Delete(variable);
            }
            else
            {
                edits.Rename(variable, "Deaths");
            }
        });

        Assert.Contains("udg_Kills", map.Save());
    }

    // The World Editor of today puts spaces in some blank lines of JASS.
    private static string Unspaced(string script) => Regex.Replace(script, " +\n", "\n");

    private static string WouldLose(string names) =>
        Texts.Get("script.triggersKept", ("reason", Texts.Get("script.codeLost", ("names", names))));

    private static int AddTrigger(EditedMap map) => map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

    // Has a trigger kill a placed unit.
    private static void Name(EditedMap map, int trigger, string unit)
    {
        map.Triggers.Edit(edits =>
        {
            edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "KillUnit");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Variable, unit);
        });
    }

    /// <summary>Puts the cards of items at places, as a version of the editor with a grid does, and opens the map again.</summary>
    private static void PutCards(EditedMap map, params int[] ids)
    {
        var cards = ids.Select(id => $"\"{id}\": {{ \"x\": 40, \"y\": 20, \"folded\": true }}");
        map.Map.Store.Write([(Layout, Encoding.UTF8.GetBytes($"{{ \"version\": 1, \"cards\": {{ {string.Join(", ", cards)} }} }}"))]);
        map.Reopen();
    }

    private static string LayoutOf(EditedMap map) => Encoding.UTF8.GetString(map.OnDisk(Layout)!);

    private static List<string> ImportsOf(EditedMap map)
    {
        if (map.OnDisk(ImportedFiles.MapFileName) is not { } bytes)
        {
            return [];
        }

        using var reader = new BinaryReader(new MemoryStream(bytes));
        return [.. reader.ReadImportedFiles().Files.Select(file => file.FullPath)];
    }

    private static List<DoodadData> DoodadsOf(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        return reader.ReadMapDoodads().Doodads;
    }

    private static List<string> Marked(byte[] doodads) =>
    [
        .. DoodadsOf(doodads).Where(ScriptMade.Is).Select(each => TriggerNames.Destructable(each.TypeId.ToRawcode(), each.CreationNumber)),
    ];
}
