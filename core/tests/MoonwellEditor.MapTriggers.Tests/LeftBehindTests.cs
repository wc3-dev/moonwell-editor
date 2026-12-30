using System.Numerics;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.Triggers;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>
/// The saves after one that left something of the script as it was, for a reason that an edit takes away: as when code still
/// used a region by its old name.
/// </summary>
public sealed class LeftBehindTests
{
    private const string WarChasers = InstallMaps.WarChasers;
    private const string Hollow = InstallMaps.ForgottenHollow;
    private const string Enter = "TriggerRegisterEnterRectSimple";

    private static string StillUsed => Texts.Get("script.partUsed", ("part", Texts.Get("script.part.regions")), ("name", "gg_rct_Old"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_renamed_region_is_in_the_script_once_the_code_uses_its_new_name(bool failsFirst)
    {
        using var map = EditedMap.Small();
        var code = RenameUsed(map);

        SetCode(map, code, "gg_rct_New");
        if (failsFirst)
        {
            map.FailToSave("war3map.wct");
        }

        Assert.Equal("", map.Save());
        Assert.Contains("gg_rct_New = Rect(", map.Script);
        Assert.DoesNotContain("gg_rct_Old", map.Script);

        map.Regions(regions => regions.Add(Region("Later")));
        Assert.Equal("", map.Save());
        Assert.Contains("gg_rct_Later = Rect(", map.Script);
    }

    [InstallFact]
    public void A_renamed_region_is_in_a_jass_script_once_the_code_uses_its_new_name()
    {
        using var map = EditedMap.Of(WarChasers);
        var code = RenameUsed(map);

        SetCode(map, code, "gg_rct_New");

        Assert.Equal("", map.Save());
        Assert.Matches(@"(?m)^\s*rect\s+gg_rct_New\s*= null$", map.Script);
        Assert.Matches(@"set gg_rct_New ?= ?Rect\(", map.Script);
        Assert.DoesNotContain("gg_rct_Old", map.Script);
    }

    [Fact]
    public void A_removed_region_leaves_the_script_once_the_code_does_not_use_it()
    {
        using var map = EditedMap.Small();
        var code = RenameUsed(map);
        map.Regions(regions => regions.Clear());
        Assert.Equal(StillUsed, map.Save());

        map.Triggers.Edit(edits => edits.Delete(code));

        Assert.Equal("", map.Save());
        Assert.DoesNotContain("gg_rct_", map.Script);
        Assert.DoesNotContain("CreateRegions", map.Script);
    }

    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void A_removed_destructable_leaves_the_script_once_no_trigger_names_it(string path)
    {
        using var map = EditedMap.Of(path);
        var name = "";
        map.Doodads(doodads => name = NameOf(doodads.First(each => each.State == DoodadState.Normal
            && TestGame.Install.Kind(ObjectKind.Destructable).Object(each.TypeId.ToRawcode()) != null)));
        var trigger = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        map.Triggers.Edit(edits =>
        {
            edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "KillDestructable");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Variable, name);
        });
        Assert.Equal("", map.Save());
        Assert.Contains(name, map.Script);

        map.Doodads(doodads => doodads.RemoveAll(each => NameOf(each) == name));
        Assert.Equal(Texts.Get("script.partUsed", ("part", Texts.Get("script.part.destructables")), ("name", name)), map.Save());
        map.Triggers.Edit(edits => edits.Delete(trigger));

        Assert.Equal("", map.Save());
        Assert.DoesNotContain(name, map.Script);

        static string NameOf(DoodadData each) => TriggerNames.Destructable(each.TypeId.ToRawcode(), each.CreationNumber);
    }

    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void A_renamed_region_or_camera_is_in_the_script_once_the_trigger_names_it(string path)
    {
        using var map = EditedMap.Of(path);
        map.Regions(regions => regions.Add(Region("Old")));
        map.Cameras(cameras => cameras.Add(new Camera { Name = "Old" }));
        var enter = AddTrigger(map, FunctionKind.Event, Enter, "gg_rct_Old");
        var look = AddTrigger(map, FunctionKind.Action, "CameraSetupApplyForPlayer", null);
        SetThing(map, look, "gg_cam_Old", "0/p1");
        Assert.Equal("", map.Save());

        map.Regions(regions => regions[^1].Name = "New");
        map.Cameras(cameras => cameras[^1].Name = "New");
        Assert.Contains("gg_rct_Old", map.Save());
        SetThing(map, enter, "gg_rct_New");
        SetThing(map, look, "gg_cam_New", "0/p1");

        Assert.Equal("", map.Save());
        Assert.Matches(@"gg_rct_New = Rect ?\(", map.Script);
        Assert.Contains("gg_cam_New = CreateCameraSetup(", map.Script);
        Assert.DoesNotMatch(@"gg_(rct|cam)_Old\b", map.Script);
    }

    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void A_region_renamed_with_its_trigger_is_in_the_script_once_no_other_trigger_is_unfinished(string path)
    {
        using var map = EditedMap.Of(path);
        map.Regions(regions => regions.Add(Region("Old")));
        var trigger = AddTrigger(map, FunctionKind.Event, Enter, "gg_rct_Old");
        Assert.Equal("", map.Save());

        map.Regions(regions => regions[^1].Name = "New");
        SetThing(map, trigger, "gg_rct_New");
        var unfinished = AddTrigger(map, FunctionKind.Event, Enter, null);
        Assert.Contains(Texts.Get("trigger.noValue"), map.Save());
        map.Triggers.Edit(edits => edits.Delete(unfinished));

        Assert.Equal("", map.Save());
        Assert.Matches(@"gg_rct_New = Rect ?\(", map.Script);
        Assert.DoesNotMatch(@"gg_rct_Old\b", map.Script);
    }

    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void A_region_drawn_after_one_was_removed_before_its_trigger_is_in_the_script(string path)
    {
        using var map = EditedMap.Of(path);
        map.Regions(regions => regions.Add(Region("Old")));
        var trigger = AddTrigger(map, FunctionKind.Event, Enter, "gg_rct_Old");
        Assert.Equal("", map.Save());

        map.Regions(regions => regions.RemoveAt(regions.Count - 1));
        Assert.Equal(StillUsed, map.Save());
        map.Triggers.Edit(edits => edits.Delete(trigger));
        Assert.Equal("", map.Save());
        map.Regions(regions => regions.Add(Region("New")));
        AddTrigger(map, FunctionKind.Event, Enter, "gg_rct_New");

        Assert.Equal("", map.Save());
        Assert.Matches(@"gg_rct_New = Rect ?\(", map.Script);
        Assert.DoesNotMatch(@"gg_rct_Old\b", map.Script);
    }

    [Fact]
    public void Every_save_tells_what_is_still_behind()
    {
        using var map = EditedMap.Small();
        RenameUsed(map);

        Assert.Equal(StillUsed, map.Save());
        map.Cameras(cameras => cameras.Add(new Camera { Name = "Seen" }));
        Assert.Equal(StillUsed, map.Save());

        Assert.Contains("gg_cam_Seen = ", map.Script);
        Assert.Contains("gg_rct_Old = Rect(", map.Script);
    }

    [Fact]
    public void Every_save_tells_of_regions_that_were_changed_in_the_script_until_the_map_has_them_as_before()
    {
        using var map = EditedMap.Small();
        map.Regions(regions => regions.Add(Region("Old")));
        Assert.Equal("", map.Save());
        map.Rewrite(script => script.Replace("gg_rct_Old = Rect(0.0, ", "gg_rct_Old = Rect(-9.0, ", StringComparison.Ordinal));
        var cut = Texts.Get("script.partCut", ("part", Texts.Get("script.part.regions")));

        map.Regions(regions => regions[^1].Right = 128f);
        Assert.Equal(cut, map.Save());
        map.Cameras(cameras => cameras.Add(new Camera { Name = "Seen" }));
        Assert.Equal(cut, map.Save());
        map.Regions(regions => regions[^1].Right = 64f);

        Assert.Equal("", map.Save());
        Assert.Contains("gg_rct_Old = Rect(-9.0, ", map.Script);
    }

    // As a map can have one that another program made.
    [Fact]
    public void A_unit_picked_from_a_group_the_map_does_not_have_is_in_the_script_once_it_has_that()
    {
        using var map = EditedMap.Small();
        var type = "uDNR".FromRawcode();
        map.Units(units => units.Add(new UnitData
        {
            TypeId = type, SkinId = type, Scale = Vector3.One, HeroLevel = 1, RandomData = new RandomUnitGlobalTable { TableId = 0, Column = 0 },
        }));
        Assert.Equal(Texts.Get("script.partNeeds", ("part", Texts.Get("script.part.units")), ("name", "gg_rg_000")), map.Save());
        Assert.DoesNotContain("gg_rg_000", map.Script);

        map.Info(info => info.RandomUnitTables!.Add(new RandomUnitTable
        {
            Index = 0, Name = "Group", Types = { WidgetType.Unit }, UnitSets = { new RandomUnitSet { Chance = 100, UnitIds = ["hfoo".FromRawcode()] } },
        }));

        Assert.Equal("", map.Save());
        Assert.Contains("gg_rg_000[0] = FourCC(\"hfoo\")", map.Script);
        Assert.Contains("unitID = gg_rg_000[0]", map.Script);
    }

    // As when a trigger is worked on over several saves. The script has its triggers by other names than the files then, as a
    // protected map's has.
    [InstallTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_renamed_trigger_is_in_the_script_once_it_is_finished(bool lua, bool opensAgain)
    {
        using var map = lua ? EditedMap.Small(install: true) : EditedMap.Of(InstallMaps.LostTemple);
        map.Triggers.Edit(edits =>
        {
            foreach (var item in map.Triggers.Tree.Items.Where(item => item.Kind == TriggerItemKind.Trigger))
            {
                edits.Delete(item.Id);
            }
        });
        var trigger = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        Assert.Equal(lua ? "" : EditedMap.NoMelee("triggers of its own"), map.Save());
        Assert.Contains("gg_trg_Untitled_Trigger_001", map.Script);

        map.Triggers.Edit(edits => edits.Rename(trigger, "Spawn"));
        map.Triggers.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "SetVariable"));
        var unfinished = Texts.Get(
            "script.triggersKept",
            ("reason", Texts.Get("trigger.notWritten", ("trigger", "Spawn"), ("reason", Texts.Get("trigger.noValue")))));
        Assert.Equal(unfinished, map.Save());
        if (opensAgain)
        {
            map.Reopen();
        }
        else
        {
            Assert.Equal(unfinished, map.Save());
        }

        map.Triggers.Edit(edits => edits.ChangeFunction(trigger, "0", "DoNothing"));

        Assert.Equal("", map.Save());
        Assert.Contains("gg_trg_Spawn = CreateTrigger(", map.Script);
        Assert.Contains("DoNothing(", map.Script);
        Assert.DoesNotContain("Untitled_Trigger_001", map.Script);
    }

    // The user's own can soon be as many as the one in its script.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_protected_map_keeps_the_triggers_in_its_script_however_many_are_added(bool opensAgain)
    {
        using var map = EditedMap.Protected();
        for (var i = 0; i < 3; i++)
        {
            map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

            Assert.Equal(Texts.Get("script.triggersKept", ("reason", Texts.Get("script.triggersLost"))), map.Save());
            Assert.Contains("gg_trg_Kill = CreateTrigger()", map.Script);
            if (opensAgain)
            {
                map.Reopen();
            }
        }
    }

    // What the script was made from is not known then.
    [Fact]
    public void Code_that_uses_a_region_left_behind_before_the_map_was_opened_stays_out()
    {
        using var map = EditedMap.Small();
        var code = RenameUsed(map);
        map.Reopen();
        Assert.Null(map.Triggers.Tree.Problem);
        var script = map.Script;

        SetCode(map, code, "gg_rct_New");

        Assert.Equal(Missing("gg_rct_New"), map.Save());
        Assert.Equal(script, map.Script);
    }

    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void Triggers_that_name_a_region_left_behind_before_the_map_was_opened_stay_as_the_script_has_them(string path)
    {
        using var map = EditedMap.Of(path);
        map.Regions(regions => regions.Add(Region("Old")));
        var trigger = AddTrigger(map, FunctionKind.Event, Enter, "gg_rct_Old");
        Assert.Equal("", map.Save());
        map.Regions(regions => regions[^1].Name = "New");
        Assert.Equal(StillUsed, map.Save());
        map.Reopen();
        var script = map.Script;

        SetThing(map, trigger, "gg_rct_New");
        Assert.Equal(Missing("gg_rct_New"), map.Save());
        Assert.Equal(script, map.Script);
        map.Cameras(cameras => cameras.Add(new Camera { Name = "Seen" }));
        Assert.Equal(Missing("gg_rct_New"), map.Save());
        Assert.Contains("gg_cam_Seen = CreateCameraSetup(", map.Script);
        Assert.DoesNotMatch(@"gg_rct_New\b", map.Script);

        map.Regions(regions => regions[^1].Name = "Old");
        SetThing(map, trigger, "gg_rct_Old");
        Assert.Equal("", map.Save());
    }

    // An undo can bring back a trigger without the region it names.
    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void Triggers_that_name_a_region_the_map_does_not_have_stay_out_of_the_script(string path)
    {
        using var map = EditedMap.Of(path);

        AddTrigger(map, FunctionKind.Event, Enter, "gg_rct_Gone");

        var note = map.Save();
        Assert.Equal(Texts.Get("script.triggersKept", ("reason", Texts.Get("script.notMade", ("name", "gg_rct_Gone")))), note);
        Assert.DoesNotContain("gg_rct_Gone", map.Script);
    }

    [InstallTheory]
    [InlineData(WarChasers)]
    [InlineData(Hollow)]
    public void Triggers_that_name_a_unit_that_is_gone_are_in_the_script_once_it_is_back(string path)
    {
        using var map = EditedMap.Of(path);
        var name = map.FreeUnit();
        List<UnitData> all = [];
        map.Units(units =>
        {
            all.AddRange(units);
            units.RemoveAll(unit => TriggerNames.Unit(unit.TypeId.ToRawcode(), unit.CreationNumber) == name);
        });
        map.Triggers.Edit(edits =>
        {
            var trigger = edits.Add(TriggerItemKind.Trigger, 0);
            edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "KillUnit");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Variable, name);
        });
        var waits = Texts.Get("script.triggersKept", ("reason", Texts.Get("script.notMade", ("name", name))));
        Assert.Equal(waits, map.Save());
        Assert.Equal(waits, map.Save());
        Assert.DoesNotContain("Untitled_Trigger_001", map.Script);

        map.Units(units =>
        {
            units.Clear();
            units.AddRange(all);
        });

        Assert.Equal("", map.Save());
        Assert.Matches($@"KillUnit\(\s*{name}\s*\)", map.Script);
        Assert.Matches($@"(?m)^\s*(set )?{name} = \w*CreateUnit\w*\(", map.Script);
        Assert.Empty(map.Map.Save().Written);
    }

    [Fact]
    public void What_a_script_that_is_not_utf8_lacks_is_told_by_every_save()
    {
        using var map = EditedMap.Small();
        var script = Path.Combine(map.Location, "war3map.lua");
        File.WriteAllBytes(script, [.. File.ReadAllBytes(script), .. "-- "u8, 0xE9, (byte)'\n']); // an é as Windows-1252 has it
        map.Reopen();
        map.Regions(regions => regions.Add(Region("Camp")));
        Assert.NotEqual("", map.Save());

        Assert.NotEqual("", map.Save());
    }

    // Somebody saves it anew then, as another editor.
    [Fact]
    public void What_a_script_that_was_not_utf8_lacks_gets_in_once_it_is()
    {
        using var map = EditedMap.Small();
        var script = Path.Combine(map.Location, "war3map.lua");
        var was = File.ReadAllBytes(script);
        File.WriteAllBytes(script, [.. was, .. "-- "u8, 0xE9, (byte)'\n']);
        map.Regions(regions => regions.Add(Region("Camp")));
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nend"));
        var note = Texts.Get("script.encoding", ("name", "war3map.lua"));
        Assert.Equal(note, map.Save());
        Assert.Equal(note, map.Save());

        File.WriteAllBytes(script, was);

        Assert.Equal("", map.Save());
        Assert.Contains("gg_rct_Camp = Rect(", map.Script);
        Assert.Contains("function Mine()", map.Script);
        Assert.Equal("", map.Save());
    }

    // The game makes a tree that is not marked, and the script does not make this one.
    [Fact]
    public void A_tree_that_gets_items_is_not_marked_while_the_script_cannot_be_written()
    {
        using var map = EditedMap.Small();
        File.AppendAllBytes(Path.Combine(map.Location, "war3map.lua"), [.. "-- "u8, 0xE9, (byte)'\n']);
        var type = "LTlt".FromRawcode();
        map.Doodads(doodads => doodads.Add(new DoodadData
        {
            TypeId = type, SkinId = type, Scale = Vector3.One, Life = 100, MapItemTableId = -1, State = DoodadState.NonSolidInvisible,
            ItemTableSets = { new RandomItemSet { Items = { new RandomItemSetItem { ItemId = "ratf".FromRawcode(), Chance = 100 } } } },
        }));

        Assert.NotEqual("", map.Save());

        using var reader = new BinaryReader(new MemoryStream(map.OnDisk(MapDoodads.FileName)!));
        Assert.False(ScriptMade.Is(Assert.Single(reader.ReadMapDoodads().Doodads)));
    }

    [Fact]
    public void An_item_that_is_first_named_while_the_units_wait_does_not_keep_them_out()
    {
        static UnitData Placed(string type, int number, RandomUnitData random, bool item = false) => new()
        {
            TypeId = type.FromRawcode(), SkinId = type.FromRawcode(), CreationNumber = number, Scale = Vector3.One, HP = -1, MP = -1,
            TargetAcquisition = -1, HeroLevel = item ? 0 : 1, MapItemTableId = -1, CustomPlayerColorId = -1, WaygateDestinationRegionId = -1, RandomData = random,
        };

        using var map = EditedMap.Small();
        map.Units(units => units.Add(Placed("ratf", 3, new RandomUnitAny { Level = 1 }, item: true)));
        Assert.Equal("", map.Save());
        map.Units(units => units.Add(Placed("uDNR", 4, new RandomUnitGlobalTable { TableId = 0, Column = 0 })));
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nRemoveItem(gg_item_ratf_0003)\nend"));
        Assert.NotEqual("", map.Save()); // the map does not have the group

        map.Info(info => info.RandomUnitTables!.Add(new RandomUnitTable
        {
            Index = 0, Name = "Group", Types = { WidgetType.Unit }, UnitSets = { new RandomUnitSet { Chance = 100, UnitIds = ["hfoo".FromRawcode()] } },
        }));

        Assert.Equal("", map.Save());
    }

    [Fact]
    public void A_map_whose_regions_are_in_its_script_alone_is_not_sent_to_World_Editor()
    {
        using var map = EditedMap.Small();
        map.Regions(regions => regions.Add(Region("Camp")));
        Assert.Equal("", map.Save());
        var file = map.OnDisk(MapRegions.FileName)!;
        File.Delete(Path.Combine(map.Location, MapRegions.FileName));
        map.Reopen();

        map.PutFile(MapRegions.FileName, file);
        map.RenameRegion("Other");
        var note = map.Save();

        Assert.Contains("gg_rct_Camp = Rect(", map.Script);
        Assert.DoesNotContain("World Editor once", note);
    }

    // Draws a region that code of the user's names, and renames it after a save; gives the code's item.
    private static int RenameUsed(EditedMap map)
    {
        map.Regions(regions => regions.Add(Region("Old")));
        var code = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Script, 0));
        SetCode(map, code, "gg_rct_Old");
        Assert.Equal("", map.Save());

        map.Regions(regions => regions[^1].Name = "New");
        Assert.Equal(StillUsed, map.Save());
        return code;
    }

    private static void SetCode(EditedMap map, int item, string region) => map.Triggers.Edit(edits => edits.SetCode(item, map.Lua
        ? $"function Mine()\nRemoveRect({region})\nend"
        : $"function Mine takes nothing returns nothing\ncall RemoveRect({region})\nendfunction"));

    private static string Missing(string region) => Texts.Get(
        "script.triggersKept",
        ("reason", Texts.Get("script.missing", ("part", Texts.Get("script.part.regions")), ("name", region))));

    // Adds a trigger with one function, whose first parameter names a thing on the map, or stays as it is; gives its item.
    private static int AddTrigger(EditedMap map, FunctionKind kind, string function, string? thing)
    {
        var trigger = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        map.Triggers.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), kind, function));
        if (thing != null)
        {
            SetThing(map, trigger, thing);
        }

        return trigger;
    }

    private static void SetThing(EditedMap map, int trigger, string thing, string parameter = "0/p0") =>
        map.Triggers.Edit(edits => edits.SetParameter(trigger, parameter, ParameterKind.Variable, thing));

    private static Region Region(string name) => new() { Name = name, Right = 64f, Top = 64f, AmbientSound = "" };
}
