using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using MoonwellEditor.Triggers;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>Saves that change one thing of a copy of an install map, and what the script has afterwards.</summary>
public sealed class PlacedPartsSaveTests
{
    // A JASS map with a camera, item tables and random groups (its triggers use every region); one with regions no trigger
    // uses; a Lua map with regions, a camera and destructables of its script's; one with no regions or cameras.
    private const string Monolith = "Maps/FrozenThrone/Scenario/(4)Monolith.w3x";
    private const string CandyWar = "Maps/FrozenThrone/Scenario/(10)ExtremeCandyWar2004.w3x";
    private const string Hollow = InstallMaps.ForgottenHollow;
    private const string Lost = InstallMaps.LostTemple;

    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_moved_region_is_made_where_it_is_now_and_nothing_else_changes(string path)
    {
        using var map = EditedMap.Of(path);
        var before = map.Script;
        var name = "";
        map.Regions(regions =>
        {
            regions[0].Left = -4096f;
            regions[0].Right = -3968f;
            name = TriggerNames.Region(regions[0].Name);
        });

        Assert.Equal("", map.Save());

        var changed = before.Split('\n').Zip(map.Script.Split('\n')).Where(pair => pair.First != pair.Second).ToList();
        var line = Assert.Single(changed).Second;
        Assert.Contains(name + " = Rect(", line);
        Assert.Contains("-4096.0", line);
        Assert.Equal(before.Split('\n').Length, map.Script.Split('\n').Length);
    }

    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    [InlineData(Lost)]
    public void A_new_region_gets_its_variable_and_its_rect_and_weather(string path)
    {
        using var map = EditedMap.Of(path);
        map.Regions(regions => regions.Add(new Region
        {
            Name = "Dragon's Lair ",
            Left = -256f,
            Bottom = -128f,
            Right = 256f,
            Top = 128f,
            CreationNumber = 9000,
            AmbientSound = "",
            WeatherType = (WeatherType)"RAhr".FromRawcode(),
        }));

        Assert.Equal("", map.Save());

        var script = map.Script;
        Assert.Matches(map.Lua ? "(?m)^gg_rct_Dragon_s_Lair = nil" : @"(?m)^\s*rect\s+gg_rct_Dragon_s_Lair\s*= null", script);
        Assert.Contains("gg_rct_Dragon_s_Lair = Rect(" + (map.Lua ? "-256.0, -128.0, 256.0, 128.0)" : " -256.0, -128.0, 256.0, 128.0 )"), script);
        Assert.Contains("AddWeatherEffect(" + (map.Lua ? "gg_rct_Dragon_s_Lair, FourCC(\"RAhr\"))" : " gg_rct_Dragon_s_Lair, 'RAhr' )"), script);
        Assert.Equal(1, Count(script, map.Lua ? "\nCreateRegions()" : "call CreateRegions("));
        Assert.Equal(1, Count(script, "function CreateRegions"));
    }

    [InstallTheory]
    [InlineData(CandyWar)]
    [InlineData(Hollow)]
    public void A_removed_region_leaves_the_script(string path)
    {
        using var map = EditedMap.Of(path);
        var (unused, _) = RegionNames(map.Script);
        map.Regions(regions => regions.RemoveAll(region => TriggerNames.Region(region.Name) == unused));

        Assert.Equal("", map.Save());
        Assert.DoesNotMatch(unused + @"\b", map.Script);
    }

    [InstallTheory]
    [InlineData(CandyWar)]
    [InlineData(Hollow)]
    public void A_renamed_region_nothing_uses_is_renamed(string path)
    {
        using var map = EditedMap.Of(path);
        var (unused, _) = RegionNames(map.Script);
        map.Regions(regions => regions.Single(region => TriggerNames.Region(region.Name) == unused).Name = "Renamed Here");

        Assert.Equal("", map.Save());
        Assert.DoesNotMatch(unused + @"\b", map.Script);
        Assert.Equal(2, Regex.Matches(map.Script, @"gg_rct_Renamed_Here\b").Count);
    }

    [InstallFact]
    public void A_renamed_region_the_script_still_uses_keeps_the_scripts_regions_and_says_so()
    {
        using var map = EditedMap.Of(CandyWar);
        var (_, used) = RegionNames(map.Script);
        var before = map.Script;
        map.Regions(regions => regions.Single(region => TriggerNames.Region(region.Name) == used).Name = "Renamed Here");

        var note = map.Save();

        Assert.Equal(Texts.Get("script.partUsed", ("part", Texts.Get("script.part.regions")), ("name", used)), note);
        Assert.Equal(before, map.Script);
    }

    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_moved_camera_and_a_new_one_are_written(string path)
    {
        using var map = EditedMap.Of(path);
        map.Cameras(cameras =>
        {
            cameras[0].TargetPosition = new Vector2(123f, -456f);
            var first = cameras[0];
            cameras.Add(new Camera
            {
                Name = "Second Look",
                TargetPosition = new Vector2(1f, 2f),
                TargetDistance = 1650f,
                Rotation = 90f,
                AngleOfAttack = first.AngleOfAttack,
                FieldOfView = first.FieldOfView,
                FarClippingPlane = first.FarClippingPlane,
                NearClippingPlane = first.NearClippingPlane,
            });
        });

        Assert.Equal("", map.Save());

        var script = map.Script;
        Assert.Contains("123.0, -456.0, 0.0", script);
        Assert.Matches(map.Lua ? "(?m)^gg_cam_Second_Look = nil" : @"(?m)^\s*camerasetup\s+gg_cam_Second_Look\s*= null", script);
        Assert.Contains("gg_cam_Second_Look = CreateCameraSetup(", script);
        Assert.Equal(1, Count(script, "function CreateCameras"));
    }

    [InstallFact]
    public void A_first_camera_gets_the_part_and_mains_call_and_removing_it_takes_them_away()
    {
        using var map = EditedMap.Of(Lost);
        var before = map.Script;
        map.Cameras(cameras => cameras.Add(new Camera { Name = "Only", TargetDistance = 1650f }));

        Assert.Equal("", map.Save());
        Assert.Contains("//*  Cameras", map.Script);
        Assert.Equal(1, Count(map.Script, "call CreateCameras("));

        map.Cameras(cameras => cameras.Clear());

        Assert.Equal("", map.Save());
        Assert.Equal(before, map.Script);
    }

    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void New_camera_bounds_are_set_in_main(string path)
    {
        using var map = EditedMap.Of(path);
        var before = map.Script;
        map.Info(info =>
        {
            var margin = info.CameraBoundsComplements!;
            info.CameraBoundsComplements = new(margin.Left + 2, margin.Right, margin.Bottom, margin.Top);
        });

        Assert.Equal("", map.Save());

        var changed = before.Split('\n').Zip(map.Script.Split('\n')).Where(pair => pair.First != pair.Second).ToList();
        var line = Assert.Single(changed);
        Assert.Equal(Left(line.First) + 256f, Left(line.Second));

        static float Left(string call) =>
            float.Parse(Regex.Match(call, @"SetCameraBounds\(\s*(-?[\d.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_moved_start_location_is_defined_where_it_is_now(string path)
    {
        using var map = EditedMap.Of(path);
        var before = map.Script;
        map.Info(info => info.Players[0].StartPosition = new Vector2(640f, -704f));

        Assert.Equal("", map.Save());

        Assert.Matches(map.Lua ? @"(?m)^DefineStartLocation\(\d+, 640\.0, -704\.0\)" : @"call DefineStartLocation\( \d+, 640\.0, -704\.0 \)", map.Script);
        Assert.Equal(before.Split('\n').Length, map.Script.Split('\n').Length);
    }

    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_new_item_table_gets_its_function(string path)
    {
        using var map = EditedMap.Of(path);
        map.Info(info => info.RandomItemTables!.Add(new RandomItemTable
        {
            Index = 40,
            Name = "Loot",
            ItemSets = { new RandomItemSet { Items = { new RandomItemSetItem { ItemId = "ratf".FromRawcode(), Chance = 60 } } } },
        }));

        Assert.Equal("", map.Save());

        var script = map.Script;
        Assert.Equal(1, Count(script, "function ItemTable000040_DropItems"));
        Assert.Contains(map.Lua ? "RandomDistAddItem(FourCC(\"ratf\"), 60)" : "call RandomDistAddItem( 'ratf', 60 )", script);
    }

    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_new_random_group_gets_its_array_and_is_made_before_the_units(string path)
    {
        using var map = EditedMap.Of(path);
        var place = 0;
        map.Info(info =>
        {
            place = info.RandomUnitTables!.Count;
            info.RandomUnitTables!.Add(NewGroup());
        });

        Assert.Equal("", map.Save());

        var script = map.Script;
        var array = $"gg_rg_{place:D3}";
        Assert.Matches(map.Lua ? $@"(?m)^{array} = __jarray\(0\)" : $@"(?m)^\s*integer array {array}$", script);
        Assert.Contains($"{array}[0] = " + (map.Lua ? "FourCC(\"hfoo\")" : "'hfoo'"), script);
        var call = map.Lua ? "InitRandomGroups()" : "call InitRandomGroups(";
        Assert.InRange(
            script.LastIndexOf(call, StringComparison.Ordinal),
            1,
            script.LastIndexOf(map.Lua ? "CreateAllUnits()" : "call CreateAllUnits(", StringComparison.Ordinal));
    }

    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_destructable_that_drops_items_is_made_by_the_script_when_marked(string path)
    {
        using var map = EditedMap.Of(path);
        var name = "";
        map.Doodads(doodads =>
        {
            var tree = doodads.First(each => each.State == DoodadState.Normal);
            tree.State = DoodadState.NonSolidInvisible;
            tree.ItemTableSets.Add(new RandomItemSet { Items = { new RandomItemSetItem { ItemId = "ratf".FromRawcode(), Chance = 100 } } });
            name = TriggerNames.Destructable(tree.TypeId.ToRawcode(), tree.CreationNumber);
        });

        Assert.Equal("", map.Save());

        var script = map.Script;
        // World Editor gives it a variable only when a trigger names it.
        Assert.DoesNotContain(name, script);
        Assert.Matches(@"\bd = \w*Destructable\w*\(", script);
        Assert.Matches(@"TriggerRegisterDeathEvent\(\s*t, d\s*\)", script);
        var function = Regex.Match(script, @"(Doodad\d{6}_DropItems)\s*\)").Groups[1].Value;
        Assert.Single(Regex.Matches(script, $@"(?m)^function {function}\b"));
        Assert.Equal(1, Count(script, map.Lua ? "\nCreateAllDestructables()" : "call CreateAllDestructables("));
    }

    // Deleted, saved, and back by an undo.
    [InstallTheory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_unit_that_is_back_is_the_one_that_the_trigger_names(string path)
    {
        using var map = EditedMap.Of(path);
        var name = map.FreeUnit();
        List<UnitData> all = [];
        map.Units(all.AddRange);
        map.Triggers.Edit(edits =>
        {
            var trigger = edits.Add(TriggerItemKind.Trigger, 0);
            edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "KillUnit");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Variable, name);
        });
        Assert.Equal("", map.Save());
        var script = map.Script;
        Assert.Matches($@"\b{name} ?= ?\w*CreateUnit", script);

        map.Units(units => units.RemoveAll(unit => TriggerNames.Unit(unit.TypeId.ToRawcode(), unit.CreationNumber) == name));
        Assert.Equal(Texts.Get("script.thingsLost", ("names", name)), map.Save());
        Assert.DoesNotMatch($@"\b{name} ?= ?\w*CreateUnit", map.Script);

        map.Units(units =>
        {
            units.Clear();
            units.AddRange(all);
        });
        Assert.Equal("", map.Save());
        Assert.Equal(script, map.Script);
    }

    // World Editor can send a map's script through JassHelper, which has spaces of its own.
    [InstallFact]
    public void A_script_that_JassHelper_spaced_gets_what_changed()
    {
        using var map = EditedMap.Of(InstallMaps.WarChasers);
        using var spaced = EditedMap.Of(InstallMaps.WarChasers);
        spaced.Rewrite(script => Regex.Replace(
            Regex.Replace(script, @"\( +| +\)", match => match.Value.Trim()).Replace(" = ", "=", StringComparison.Ordinal), @"(?<=[(,] ?)-(?=\d)", "- "));
        Assert.Matches(@"set gg_unit_\w+=BlzCreateUnitWithSkin\(p, '\w+', - \d", spaced.Script);

        foreach (var each in new[] { map, spaced })
        {
            MoveAll(each);
            Assert.Equal("", each.Save());
        }

        Assert.Equal(Regex.Replace(map.Script, @"\s+", ""), Regex.Replace(spaced.Script, @"\s+", ""));
    }

    // As World Editor 3.0.1 has them (2026-12-24).
    [InstallFact]
    public void The_first_random_group_comes_under_a_comment_of_its_own_and_is_made_before_the_items()
    {
        using var map = EditedMap.Of(Lost);
        var unit = map.FreeUnit();
        map.Info(info => info.RandomUnitTables!.Add(NewGroup()));
        map.Units(units => units.Add(new UnitData
        {
            TypeId = "phea".FromRawcode(), SkinId = "phea".FromRawcode(), CreationNumber = 9000, Scale = Vector3.One, OwnerId = 27, Flags = 2, HP = -1, MP = -1,
            CustomPlayerColorId = -1, MapItemTableId = -1, WaygateDestinationRegionId = -1, RandomData = new RandomUnitAny { Level = 1 },
        }));
        Assert.Equal("", map.Save());
        map.Triggers.Edit(edits =>
        {
            var trigger = edits.Add(TriggerItemKind.Trigger, 0);
            edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "KillUnit");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Variable, unit);
        });

        Assert.Equal(EditedMap.NoMelee("triggers of its own"), map.Save());

        Assert.Matches($@"\n    trigger .* = null\n    unit +{unit} += null\n\n    // Random Groups\n    integer array gg_rg_000\nendglobals\n", map.Script);
        Assert.Contains("\n    call InitRandomGroups(  )\n    call CreateAllItems(  )\n    call CreateAllUnits(  )\n", map.Script);

        map.Info(info => info.RandomUnitTables!.Clear());
        Assert.Equal("", map.Save());

        Assert.Matches($@"\n    unit +{unit} += null\nendglobals\n", map.Script);
        Assert.DoesNotContain("InitRandomGroups", map.Script);
    }

    // As World Editor 3.0.1 has them (2026-12-24).
    [InstallFact]
    public void A_random_group_and_a_variable_are_all_a_map_declares()
    {
        const string Group = "\n    // Random Groups\n    integer array gg_rg_000\nendglobals\n";
        const string Variable = "    // User-defined\n    integer                 udg_Number                 = 0\n";
        using var map = EditedMap.Of(Lost);
        map.Triggers.Edit(edits => map.Triggers.Tree.Items.Where(item => item.Kind == TriggerItemKind.Trigger).ToList().ForEach(item => edits.Delete(item.Id)));
        map.Info(info => info.RandomUnitTables!.Add(NewGroup()));

        Assert.Equal(EditedMap.NoMelee("triggers of its own"), map.Save());
        Assert.Contains("\nglobals\n" + Group, map.Script);

        map.Triggers.Edit(edits => edits.AddVariable(new VariableInput("Number", "integer", false, 1, "7"), 0));
        Assert.Equal("", map.Save());
        Assert.Contains("\nglobals\n" + Variable + Group, map.Script);

        Assert.True(map.Map.Undo());
        Assert.Equal("", map.Save());
        Assert.Contains("\nglobals\n" + Group, map.Script);

        map.Info(info => info.RandomUnitTables!.Clear());
        Assert.Equal("", map.Save());
        Assert.Contains("\nglobals\nendglobals\n", map.Script);
    }

    // World Editor before 1.31 wrote no banner for the map's own script when there was none.
    [InstallFact]
    public void A_script_without_the_banner_of_the_maps_own_code_gets_what_changed()
    {
        const string Rule = "//***************************************************************************\n";
        const string Banner = Rule + "//*\n//*  Custom Script Code\n//*\n" + Rule;
        using var map = EditedMap.Of(Lost);
        using var older = EditedMap.Of(Lost);
        older.Rewrite(script => script.Replace("\r\n", "\n", StringComparison.Ordinal).Replace(Banner, "", StringComparison.Ordinal));
        Assert.Equal(map.Script.Replace(Banner, "", StringComparison.Ordinal), older.Script);
        Assert.NotEqual(map.Script, older.Script);

        // Lost Temple has no region, so its first makes a new part.
        foreach (var each in new[] { map, older })
        {
            MoveAll(each);
            Assert.Equal("", each.Save());
        }

        Assert.Contains("function CreateRegions ", older.Script);
        Assert.Equal(map.Script.Replace(Banner, "", StringComparison.Ordinal), older.Script);
    }

    [InstallFact]
    public void A_part_changed_by_hand_is_left_while_the_others_are_written()
    {
        using var map = EditedMap.Of(CandyWar);
        var (unused, _) = RegionNames(map.Script);
        map.Rewrite(script => Regex.Replace(script, $@"set {unused} = Rect\( [^)]*\)", $"set {unused} = Rect( 0.0, 0.0, 32.0, 32.0 )"));
        Assert.Contains($"set {unused} = Rect( 0.0, 0.0, 32.0, 32.0 )", map.Script);
        map.Regions(regions => regions[0].Left -= 64f);
        map.Cameras(cameras => cameras[0].TargetPosition = new Vector2(123f, -456f));

        var note = map.Save();

        Assert.Equal(Texts.Get("script.partCut", ("part", Texts.Get("script.part.regions"))), note);
        Assert.Contains($"set {unused} = Rect( 0.0, 0.0, 32.0, 32.0 )", map.Script);
        Assert.Contains("123.0, -456.0, 0.0", map.Script);
    }

    [Fact]
    public void Code_that_names_a_unit_the_script_does_not_make_stays_out()
    {
        static UnitData Footman(int number, float x) => new()
        {
            TypeId = "hfoo".FromRawcode(), SkinId = "hfoo".FromRawcode(), CreationNumber = number, Position = new Vector3(x, 0, 0), Scale = Vector3.One,
            HP = -1, MP = -1, TargetAcquisition = -1, HeroLevel = 1, MapItemTableId = -1, CustomPlayerColorId = -1, WaygateDestinationRegionId = -1,
            RandomData = new RandomUnitAny { Level = 1 },
        };

        using var map = EditedMap.Small();
        map.Units(units => units.Add(Footman(3, 500)));
        Assert.Equal("", map.Save());
        map.Rewrite(script => script.Replace("function CreatePlayerBuildings()", "function CreatePlayerBuildings()\r\nprint(1)", StringComparison.Ordinal));

        map.Units(units => units.Add(Footman(4, 700)));
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nKillUnit(gg_unit_hfoo_0004)\nend"));
        map.Save();

        Assert.Equal(map.Script.Contains("KillUnit(gg_unit_hfoo_0004)"), map.Script.Contains("gg_unit_hfoo_0004 = nil"));
    }

    [Theory]
    [InlineData(-1e6f, DoodadState.Normal | DoodadState.NonSolidVisible)]
    [InlineData(0f, DoodadState.Normal)]
    public void A_tree_that_the_users_code_names_no_more_has_the_mark_of_its_place(float x, DoodadState expected)
    {
        using var map = EditedMap.Small();
        var type = "LTlt".FromRawcode();
        map.Doodads(doodads => doodads.Add(new DoodadData
        {
            TypeId = type, SkinId = type, Position = new Vector3(x, 0, 0), Scale = Vector3.One, State = DoodadState.Normal, Life = 100,
            MapItemTableId = -1, CreationNumber = 77,
        }));
        map.Triggers.Edit(edits => edits.SetHeader(null, "function Fell()\nKillDestructable(gg_dest_LTlt_0077)\nend"));
        Assert.Equal("", map.Save());
        Assert.Contains("gg_dest_LTlt_0077 = ", map.Script);
        Assert.Equal(DoodadState.NonSolidInvisible, StateNow());
        map.Reopen();

        map.Triggers.Edit(edits => edits.SetHeader(null, ""));
        Assert.Equal("", map.Save());

        Assert.DoesNotContain("gg_dest_LTlt_0077", map.Script);
        Assert.Equal(expected, StateNow());

        DoodadState StateNow()
        {
            using var reader = new BinaryReader(new MemoryStream(map.OnDisk(MapDoodads.FileName)!));
            return reader.ReadMapDoodads().Doodads.Single(each => each.CreationNumber == 77 && each.TypeId == type).State;
        }
    }

    private static int Count(string script, string text) => Regex.Matches(script, Regex.Escape(text)).Count;

    private static RandomUnitTable NewGroup() => new()
    {
        Index = 77,
        Name = "Creeps",
        Types = { WidgetType.Unit },
        UnitSets = { new RandomUnitSet { Chance = 100, UnitIds = ["hfoo".FromRawcode()] } },
    };

    // Moves every unit, item and region a little, and adds a region.
    private static void MoveAll(EditedMap map)
    {
        map.Units(units => units.ForEach(unit => unit.Position += unit.TypeId == "sloc".FromRawcode() ? Vector3.Zero : new Vector3(32, 0, 0)));
        map.Regions(regions =>
        {
            regions.ForEach(region => region.Left -= 32);
            regions.Add(new Region { Name = "New one", Left = -64f, Bottom = -32f, Right = 64f, Top = 32f, AmbientSound = "" });
        });
    }

    // A region of the map's that nothing but CreateRegions uses, and one a trigger uses.
    private static (string Unused, string Used) RegionNames(string script)
    {
        var names = Regex.Matches(script, @"(?m)^\s*(?:set )?(gg_rct_\w+) = Rect").Select(match => match.Groups[1].Value).ToList();
        int Uses(string name) => Regex.Matches(script, name + @"\b").Count;
        var weather = Regex.Matches(script, @"AddWeatherEffect\(\s*(gg_rct_\w+)").Select(match => match.Groups[1].Value).ToHashSet();
        return (names.First(name => Uses(name) == 2 && !weather.Contains(name)), names.First(name => Uses(name) > 2 && !weather.Contains(name)));
    }
}
