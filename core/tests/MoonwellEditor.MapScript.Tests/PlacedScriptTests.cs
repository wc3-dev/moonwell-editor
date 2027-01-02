using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.Build.Audio;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Script;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript.Tests;

/// <summary>The first things placed on a Lua map, and placed things that triggers name.</summary>
public sealed class PlacedScriptTests
{
    [Theory]
    [InlineData(MapRegions.FileName, "gg_rct_Region_000 = nil\r\n", "CreateRegions", "CreateRegions")]
    [InlineData(MapCameras.FileName, "gg_cam_Camera_000 = nil\r\n", "CreateCameras", "CreateCameras")]
    [InlineData(MapUnits.FileName, "", "CreateUnitsForPlayer0 CreatePlayerBuildings CreatePlayerUnits CreateAllUnits", "CreateAllUnits")]
    [InlineData(MapDoodads.FileName, "", "Doodad000000_DropItems CreateAllDestructables", "CreateAllDestructables")]
    public void A_maps_first_thing_gets_its_functions_in_World_Editors_order(string file, string globals, string made, string call)
    {
        var written = PlaceFirst(file);

        Assert.StartsWith(globals + "function InitGlobals()\r\n", written);
        Assert.Contains($"\r\n{call}()\r\nInitBlizzard()\r\n", written);
        Assert.Equal(
            $"InitGlobals {made} InitCustomPlayerSlots InitCustomTeams main config",
            string.Join(" ", Regex.Matches(written, @"(?m)^function (\w+)\(").Select(match => match.Groups[1].Value)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Regions_and_cameras_whose_names_share_one_script_name_declare_it_once(bool lua)
    {
        var regions = SmallMap.Regions(list =>
        {
            list.Add(SmallMap.NewRegion("Spawn 1"));
            list.Add(SmallMap.NewRegion("Spawn_1"));
        });
        var cameras = SmallMap.Cameras(localAngles: true, "Cam 1", "Cam_1");
        var info = SmallMap.Info(map => map.ScriptLanguage = lua ? ScriptLanguage.Lua : ScriptLanguage.Jass);
        var script = lua
            ? SmallMap.Script
            : OldScript("", "", "", "");

        var withRegions = SmallMap.Save(script, MapRegions.FileName, SmallMap.File(MapRegions.FileName), regions, info: info).Text!;
        var withBoth = SmallMap.Save(withRegions, MapCameras.FileName, SmallMap.File(MapCameras.FileName), cameras, info: info).Text!;

        Assert.Single(Regex.Matches(withBoth, lua ? @"(?m)^gg_rct_Spawn_1 = nil\r?$" : @"(?m)^\s*rect\s+gg_rct_Spawn_1\s*="));
        Assert.Single(Regex.Matches(withBoth, lua ? @"(?m)^gg_cam_Cam_1 = nil\r?$" : @"(?m)^\s*camerasetup\s+gg_cam_Cam_1\s*="));
    }

    // Seen in the scripts of the game's campaigns.
    [Fact]
    public void Units_with_rules_of_their_own_are_made_as_World_Editor_makes_them()
    {
        var units = SmallMap.Units(units =>
        {
            units.AddRange(
            [
                SmallMap.NewUnit("ugol", 0), SmallMap.NewUnit("etol", 1), SmallMap.NewUnit("ngni", 2), SmallMap.NewUnit("Hvsh", 3),
            ]);
            units[^4].GoldAmount = 12500;
            units[^3].OwnerId = 0x10000; // uprooted
            units[^2].OwnerId = 24;
            units[^1].AbilityData.Add(new ModifiedAbilityData { AbilityId = "ANms".FromRawcode() });
            units[^1].AbilityData.Add(new ModifiedAbilityData { AbilityId = "AUds".FromRawcode(), HeroAbilityLevel = 1 });
        });

        var script = SmallMap.Save(
            SmallMap.Script,
            MapUnits.FileName,
            SmallMap.File(MapUnits.FileName),
            units,
            fields: ["ugol ubdg 1", "ugol uabi Abgs,Abgm", "etol ubdg 1", "ngni ubdg 1", "ANms aher 1", "ANms aorf manashieldoff", "AUds aher 0"]).Text!;

        Assert.Equal(
            """
            function CreateBuildingsForPlayer0()
            u = CreateBlightedGoldmine(p, 0.0, 0.0, 0.000)
            SetResourceAmount(u, 12500)
            u = BlzCreateUnitWithSkin(p, FourCC("etol"), 0.0, 0.0, 0.000, FourCC("etol"))
            IssueImmediateOrder(u, "unroot")
            function CreateUnitsForPlayer0()
            u = BlzCreateUnitWithSkin(p, FourCC("Hvsh"), 0.0, 0.0, 0.000, FourCC("Hvsh"))
            function CreateNeutralHostileBuildings()
            u = BlzCreateUnitWithSkin(p, FourCC("ngni"), 0.0, 0.0, 0.000, FourCC("ngni"))
            function CreatePlayerBuildings()
            CreateBuildingsForPlayer0()
            function CreatePlayerUnits()
            CreateUnitsForPlayer0()
            function CreateAllUnits()
            CreateNeutralHostileBuildings()
            CreatePlayerBuildings()
            CreatePlayerUnits()
            """.ReplaceLineEndings("\r\n"),
            string.Join("\r\n", Regex.Match(script, "(?s)function Create.*(?=function InitCustomPlayerSlots)").Value
                .Split("\r\n").Where(line => line.Length > 0 && line != "end" && !line.StartsWith("local ", StringComparison.Ordinal))));
    }

    // As World Editor writes it (3.0.1, 2026-12-24). The number of a placed item's class is one more than in the name of a random item that is dropped.
    [Theory]
    [InlineData(0, "ANY")]
    [InlineData(1, "PERMANENT")]
    [InlineData(2, "CHARGED")]
    [InlineData(3, "POWERUP")]
    [InlineData(4, "ARTIFACT")]
    [InlineData(5, "PURCHASABLE")]
    [InlineData(6, "CAMPAIGN")]
    [InlineData(7, "MISCELLANEOUS")]
    [InlineData(8, "EQUIPMENT")]
    public void A_placed_random_item_is_made_with_its_class_and_skin(int number, string name)
    {
        var items = SmallMap.Units(units =>
        {
            units.Add(SmallMap.NewUnit("iDNR", 3, 100, 200, item: true));
            units[^1].RandomData = new RandomUnitAny { Level = 4, Class = (ItemClass)number };
        });

        string Written(bool classes) => SmallMap.Save(
            SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), items, info: SmallMap.Info(info => Sort(info, classes))).Text!;

        Assert.Contains(
            $"""
            itemID = ChooseRandomItemExWithFilter(ITEM_TYPE_{name}, 4, EQUIPMENT_TYPE_ANY, ITEMTAG_TYPE_ANY)
            if (itemID ~= -1) then
            i = BlzCreateItemWithSkin(itemID, 100.0, 200.0, itemID)
            end
            end
            """.ReplaceLineEndings("\r\n"),
            Written(classes: true));
        Assert.Contains("itemID = ChooseRandomItem(4)\r\n", Written(classes: false));
    }

    // Likewise: 5 is the group's own number, and its array has that of its place in the map's list.
    [Fact]
    public void Random_things_are_chosen_from_lists_and_from_the_maps_groups()
    {
        var units = SmallMap.Units(units =>
        {
            var list = new RandomUnitCustomTable();
            list.RandomUnits.AddRange(new[] { ("nmrl", 40), ("YYU3", 20), ("YYB/", 10), ("YjI2", 5), ("", 5) }
                .Select(each => new RandomUnitTableUnit { UnitId = each.Item1.Length == 0 ? 0 : each.Item1.FromRawcode(), Chance = each.Item2 }));
            units.AddRange([SmallMap.NewUnit("uDNR", 3), SmallMap.NewUnit("iDNR", 4, item: true)]);
            units[^2].RandomData = list;
            units[^1].RandomData = new RandomUnitGlobalTable { TableId = 5, Column = 1 };
        });
        var info = SmallMap.Info(info =>
        {
            Sort(info, classes: false);
            info.RandomUnitTables!.Add(new RandomUnitTable
            {
                Index = 5,
                Name = "Camp",
                Types = { WidgetType.Unit, WidgetType.Item },
                UnitSets = { new RandomUnitSet { Chance = 60, UnitIds = ["YYU/".FromRawcode(), "YYI1".FromRawcode()] } },
            });
        });

        var grouped = SmallMap.Save(SmallMap.Script, MapInfo.FileName, SmallMap.File(MapInfo.FileName), info).Text!;

        var script = SmallMap.Save(grouped, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units, info: info).Text;

        Assert.Contains("RandomDistReset()\r\nRandomDistAddItem(0, 60)\r\nRandomDistAddItem(-1, 40)\r\ncurset = RandomDistChoose()\r\n", grouped);
        Assert.Contains("gg_rg_000[0] = ChooseRandomCreep(-1)\r\ngg_rg_000[1] = ChooseRandomItem(1)\r\n", grouped);
        Assert.Contains(
            """
            RandomDistReset()
            RandomDistAddItem(FourCC("nmrl"), 40)
            RandomDistAddItem(ChooseRandomCreep(3), 20)
            RandomDistAddItem(ChooseRandomNPBuilding(), 10)
            RandomDistAddItem(ChooseRandomItem(2), 5)
            RandomDistAddItem(-1, 5)
            RandomDistAddItem(-1, 20)
            unitID = RandomDistChoose()
            """.ReplaceLineEndings("\r\n"),
            script);
        Assert.Contains("itemID = gg_rg_000[1]\r\n", script);
    }

    // Likewise.
    [Fact]
    public void Two_regions_with_one_number_do_not_keep_the_units_out_of_the_script()
    {
        var regions = SmallMap.Regions(regions => regions.AddRange([SmallMap.NewRegion("One"), SmallMap.NewRegion("Two")]));
        var placed = SmallMap.Save(SmallMap.Script, MapRegions.FileName, SmallMap.File(MapRegions.FileName), regions).Text!;
        var units = SmallMap.Units(units =>
        {
            units.AddRange([SmallMap.NewUnit("nwgt", 0), SmallMap.NewUnit("hfoo", 1)]);
            units[^2].WaygateDestinationRegionId = 0;
        });

        var change = SmallMap.Save(
            placed,
            new Dictionary<string, byte[]> { [MapRegions.FileName] = regions, [MapUnits.FileName] = SmallMap.File(MapUnits.FileName) },
            new Dictionary<string, byte[]> { [MapRegions.FileName] = regions, [MapUnits.FileName] = units },
            fields: ["nwgt uabi Awrp"]);

        Assert.Empty(change.Notes);
        Assert.Contains("FourCC(\"hfoo\")", change.Text);
        Assert.Contains("WaygateSetDestination(u, GetRectCenterX(gg_rct_One), GetRectCenterY(gg_rct_One))", change.Text);
    }

    [Theory]
    [InlineData("Agld", "u = BlzCreateUnitWithSkin(p, FourCC(\"h000\"), 0.0, 0.0, 0.000, FourCC(\"h000\"))\r\nSetResourceAmount(u, 777)")]
    [InlineData("Aegm", "u = BlzCreateUnitWithSkin(p, FourCC(\"h000\"), 0.0, 0.0, 0.000, FourCC(\"h000\"))\r\nSetResourceAmount(u, 777)")]
    [InlineData("Abgm", "u = CreateBlightedGoldmine(p, 0.0, 0.0, 0.000)\r\nSetResourceAmount(u, 777)")]
    [InlineData("Avul", "u = BlzCreateUnitWithSkin(p, FourCC(\"h000\"), 0.0, 0.0, 0.000, FourCC(\"h000\"))\r\nend")]
    public void A_unit_is_a_mine_by_its_ability_or_one_based_on_it(string ability, string expected)
    {
        var units = SmallMap.Units(units =>
        {
            units.Add(SmallMap.NewUnit("h000", 3));
            units[^1].GoldAmount = 777;
        });

        string? Written(params string[] fields) =>
            SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units, fields: fields).Text;

        Assert.Contains(expected, Written($"h000 uabi Adef,{ability}"));
        Assert.Contains(expected, Written("h000 uabi Adef,A000", $"A000 base {ability}"));
    }

    // Likewise, on a waygate with a gold mine's ability and an inventory, which has everything a unit can have.
    [Fact]
    public void A_units_own_values_are_set_in_World_Editors_order()
    {
        var units = SmallMap.Units(units =>
        {
            var unit = SmallMap.NewUnit("h000", 3);
            (unit.HP, unit.MP, unit.GoldAmount, unit.TargetAcquisition, unit.CustomPlayerColorId) = (50, 30, 1234, 700, 4);
            unit.AbilityData.Add(new ModifiedAbilityData { AbilityId = "ACbl".FromRawcode(), IsAutocastActive = true });
            unit.InventoryData.Add(new InventoryItemData { ItemId = "ratf".FromRawcode(), Slot = 2 });
            units.Add(unit);
        });

        var script = SmallMap.Save(
            SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units, fields: ["h000 uabi Agld,AInv", "h000 utcc 1", "ACbl aoro bloodluston"]).Text;

        Assert.Contains(
            """
            life = GetUnitState(u, UNIT_STATE_LIFE)
            SetUnitState(u, UNIT_STATE_LIFE, 0.50 * life)
            SetUnitState(u, UNIT_STATE_MANA, 30)
            SetResourceAmount(u, 1234)
            SetUnitColor(u, ConvertPlayerColor(4))
            SetUnitAcquireRange(u, 700.0)
            IssueImmediateOrder(u, "bloodluston")
            UnitAddItemToSlotById(u, FourCC("ratf"), 2)
            end
            """.ReplaceLineEndings("\r\n"),
            script);
    }

    [Fact]
    public void A_life_or_mana_of_nothing_is_left_to_the_type()
    {
        var units = SmallMap.Units(units =>
        {
            units.Add(SmallMap.NewUnit("hmpr", 3));
            (units[^1].HP, units[^1].MP) = (0, 0);
        });

        var script = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units).Text;

        Assert.Contains("FourCC(\"hmpr\"))\r\nend\r\n", script);
    }

    // Likewise, over all abilities of the game.
    [Theory]
    [InlineData(true, "webon", "webon", "weboff", "")] // an autocast ability
    [InlineData(false, "weboff", "webon", "weboff", "")]
    [InlineData(true, "web", "", "", "unweb")] // one that is turned on by its order and off by another
    [InlineData(false, null, "", "", "unweb")]
    [InlineData(true, null, "", "", "")] // one that is only cast
    [InlineData(false, null, "", "", "")]
    public void An_ability_that_can_be_on_gets_the_order_that_turns_it_on_or_off(bool active, string? expected, string on, string off, string undo)
    {
        var units = SmallMap.Units(units =>
        {
            units.Add(SmallMap.NewUnit("hfoo", 3));
            units[^1].AbilityData.Add(new ModifiedAbilityData { AbilityId = "A000".FromRawcode(), IsAutocastActive = active });
        });

        var script = SmallMap.Save(
            SmallMap.Script,
            MapUnits.FileName,
            SmallMap.File(MapUnits.FileName),
            units,
            fields: ["A000 aord web", $"A000 aoro {on}", $"A000 aorf {off}", $"A000 aoru {undo}"]).Text;

        Assert.Equal(expected ?? "", Regex.Match(script!, "IssueImmediateOrder\\(u, \"(.*?)\"\\)").Groups[1].Value);
    }

    // Likewise, for eight standard abilities and five kinds of custom ones based on each. An empty order does nothing in the
    // game, but it is what World Editor writes.
    [Theory]
    [InlineData(true, "webon", "weboff", "webon")]
    [InlineData(false, "webon", "weboff", "weboff")]
    [InlineData(true, "", "weboff", "")]
    [InlineData(false, "webon", "", "")]
    [InlineData(false, "", "", "")]
    public void A_custom_ability_always_gets_its_own_order_or_an_empty_one(bool active, string on, string off, string expected)
    {
        var units = SmallMap.Units(units =>
        {
            units.Add(SmallMap.NewUnit("hfoo", 3));
            units[^1].AbilityData.Add(new ModifiedAbilityData { AbilityId = "A000".FromRawcode(), IsAutocastActive = active });
        });

        var script = SmallMap.Save(
            SmallMap.Script,
            MapUnits.FileName,
            SmallMap.File(MapUnits.FileName),
            units,
            fields: ["A000 base Aweb", "A000 aord web", $"A000 aoro {on}", $"A000 aorf {off}", "Aweb aord web"]).Text;

        Assert.Contains($"FourCC(\"hfoo\"))\r\nIssueImmediateOrder(u, \"{expected}\")\r\n", script);
    }

    [Theory]
    [InlineData("1", "7", -1, "7")]
    [InlineData("1", "7", 4, "4")]
    [InlineData("0", "24", -1, "24")]
    [InlineData("0", "24", 4, "24")] // its type allows no colour of its own
    [InlineData("0", "-1", -1, null)]
    [InlineData("", "", -1, "0")] // The Frozen Throne's tables have no colour for an item
    public void An_item_gets_the_colour_of_its_type_or_its_own(string allowed, string color, int own, string? expected)
    {
        var items = SmallMap.Units(units =>
        {
            units.Add(SmallMap.NewUnit("ratf", 3, item: true));
            units[^1].CustomPlayerColorId = own;
        });

        var script = SmallMap.Save(
            SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), items, fields: [$"ratf itcc {allowed}", $"ratf itco {color}"]).Text!;

        var after = Regex.Match(script, @"\r\ni = BlzCreateItemWithSkin\(.*\r\n(?<next>.*)\r\n").Groups["next"].Value;
        Assert.Equal(expected == null ? "end" : $"BlzSetItemColor(i, ConvertPlayerColor({expected}))", after);
    }

    // Seen in all 22 maps known with such items, from World Editor's first beta to 3.0.1.
    [Theory]
    [InlineData(true, 6127, "YiI2", "ChooseRandomItemEx(ITEM_TYPE_PERMANENT, 2)")]
    [InlineData(true, 6127, "YYI2", "ChooseRandomItemEx(ITEM_TYPE_ANY, 2)")]
    [InlineData(true, 6140, "YiI2", "ChooseRandomItemExWithFilter(ITEM_TYPE_PERMANENT, 2, EQUIPMENT_TYPE_ANY, ITEMTAG_TYPE_ANY)")]
    [InlineData(true, 7003, "YYI2", "ChooseRandomItemExWithFilter(ITEM_TYPE_ANY, 2, EQUIPMENT_TYPE_ANY, ITEMTAG_TYPE_ANY)")]
    [InlineData(true, 7003, "YpI/", "ChooseRandomItemExWithFilter(ITEM_TYPE_EQUIPMENT, -1, EQUIPMENT_TYPE_ANY, ITEMTAG_TYPE_ANY)")] // any level
    [InlineData(false, 6071, "YYI2", "ChooseRandomItem(2)")]
    [InlineData(false, 7003, "YYI2", "ChooseRandomItem(2)")]
    public void A_random_item_is_chosen_by_its_class_on_a_map_that_uses_the_classes(bool classes, int editor, string item, string expected)
    {
        var info = SmallMap.Info(info =>
        {
            info.EditorVersion = (EditorVersion)editor;
            info.MapFlags = classes
                ? info.MapFlags | MapFlags.UseItemClassificationSystem
                : info.MapFlags & ~MapFlags.UseItemClassificationSystem;
        });
        var units = SmallMap.Units(units =>
        {
            units.Add(SmallMap.NewUnit("hpea", 0));
            units[^1].ItemTableSets.Add(new RandomItemSet { Items = { new RandomItemSetItem { ItemId = item.FromRawcode(), Chance = 100 } } });
        });

        var change = SmallMap.Save(
            SmallMap.Script,
            new() { [MapInfo.FileName] = info, [MapUnits.FileName] = SmallMap.File(MapUnits.FileName) },
            new() { [MapInfo.FileName] = info, [MapUnits.FileName] = units });

        Assert.Empty(change.Notes);
        Assert.Contains($"\r\nRandomDistReset()\r\nRandomDistAddItem({expected}, 100)\r\n", change.Text);
    }

    // As in one of a hundred that World Editor wrote before 1.31.
    [Theory]
    [InlineData("0.001", true)]
    [InlineData("0.002", false)]
    public void An_angle_can_have_another_last_digit_in_the_script(string angle, bool same)
    {
        var script = PlaceFirst(MapUnits.FileName).Replace("0.0, 0.0, 0.000,", $"0.0, 0.0, {angle},", StringComparison.Ordinal);
        Assert.Contains($"FourCC(\"hpea\"), 0.0, 0.0, {angle},", script);
        var moved = SmallMap.Units(units => units.Add(SmallMap.NewUnit("hpea", 0, x: 64)));

        var change = SmallMap.Save(script, MapUnits.FileName, SmallMap.First(MapUnits.FileName), moved);

        Assert.Equal(same ? 0 : 1, change.Notes.Count);
        Assert.Equal(same, change.Text?.Contains("FourCC(\"hpea\"), 64.0, 0.0, 0.000,", StringComparison.Ordinal) ?? false);
    }

    [Fact]
    public void A_region_that_blocks_the_camera_does_so_in_the_script_after_its_weather_and_sound()
    {
        var regions = SmallMap.Regions(regions =>
        {
            regions.AddRange([SmallMap.NewRegion("Region 000"), SmallMap.NewRegion("Region 001")]);
            (regions[0].WeatherType, regions[0].AmbientSound, regions[0].CameraBlocker) = (WeatherType.Breeze, "gg_snd_Wind", 1);
        });
        // World Editor makes a variable for every sound of the map.
        var withSound = "gg_snd_Wind = nil\r\n" + SmallMap.Script;

        var script = SmallMap.Save(withSound, MapRegions.FileName, SmallMap.File(MapRegions.FileName), regions).Text;

        Assert.Matches(
            @"\r\nEnableWeatherEffect\(we, true\)\r\nSetSoundPosition\(gg_snd_Wind, .*\)\r\nRegisterStackedSound\(gg_snd_Wind, .*\)\r\n"
            + @"AddCameraBlocker\(gg_rct_Region_000\)\r\ngg_rct_Region_001 = Rect\(",
            script);
        Assert.Equal(1, Regex.Count(script!, "AddCameraBlocker"));
    }

    [Fact]
    public void A_region_with_a_sound_the_script_does_not_have_stays_out_of_it()
    {
        var regions = SmallMap.Regions(regions => regions.Add(SmallMap.NewRegion("Hill")));
        var windy = SmallMap.Regions(regions =>
        {
            regions.Add(SmallMap.NewRegion("Hill"));
            regions[^1].AmbientSound = "gg_snd_Wind";
        });

        Assert.Empty(SmallMap.Save(SmallMap.Script, MapRegions.FileName, SmallMap.File(MapRegions.FileName), regions).Notes);
        var change = SmallMap.Save(SmallMap.Script, MapRegions.FileName, SmallMap.File(MapRegions.FileName), windy);

        Assert.Null(change.Text);
        Assert.Contains("gg_snd_Wind, which it does not have", Assert.Single(change.Notes));
    }

    // A game from before 1.31 does not know the local angles, and a file in its layout does not say so. All of these names are
    // long enough to be read as angles.
    [Theory]
    [InlineData(MapInfoFormatVersion.v25, false)]
    [InlineData(MapInfoFormatVersion.v28, true)]
    public void A_camera_has_its_whole_name_in_the_script_and_the_fields_of_its_maps_layout(MapInfoFormatVersion layout, bool localAngles)
    {
        const string Jass = """
            globals
            endglobals

            //***************************************************************************
            //*
            //*  Main Initialization
            //*
            //***************************************************************************

            function main takes nothing returns nothing
                call InitBlizzard(  )
            endfunction

            """;
        var info = SmallMap.Info(info => (info.FormatVersion, info.ScriptLanguage) = (layout, ScriptLanguage.Jass));
        var (none, one, other) = (SmallMap.Cameras(localAngles), SmallMap.Cameras(localAngles, "Intro Camera 01"), SmallMap.Cameras(localAngles, "Other Camera 01"));

        var script = SmallMap.Save(Jass.ReplaceLineEndings("\r\n"), MapCameras.FileName, none, one, info: info).Text;
        Assert.Contains("set gg_cam_Intro_Camera_01 = CreateCameraSetup(", script);
        Assert.Equal(localAngles, script!.Contains("CAMERA_FIELD_LOCAL_PITCH", StringComparison.Ordinal));
        var renamed = SmallMap.Save(script, MapCameras.FileName, one, other, info: info);

        Assert.Empty(renamed.Notes);
        Assert.Equal(script.Replace("gg_cam_Intro_Camera_01", "gg_cam_Other_Camera_01", StringComparison.Ordinal), renamed.Text);
    }

    // Seen in the scripts that World Editor 3.0.1 wrote for such maps.
    [Theory]
    [InlineData("U", "USE_MAP_SETTINGS")]
    [InlineData("UU", "TEAMS_TOGETHER")]
    [InlineData("U U", "TEAMS_TOGETHER")] // each on their own
    [InlineData("UC", "USE_MAP_SETTINGS")]
    [InlineData("U CC", "USE_MAP_SETTINGS")]
    public void Teams_start_together_where_more_than_one_user_plays(string forces, string placement)
    {
        var info = SmallMap.Info(info =>
        {
            var (first, force) = (info.Players[0], info.Forces[0]);
            info.Players.Clear();
            info.Forces.Clear();
            foreach (var players in forces.Split(' '))
            {
                var mask = new Bitmask32(0);
                foreach (var player in players)
                {
                    mask[info.Players.Count] = true;
                    info.Players.Add(new PlayerData
                    {
                        Id = info.Players.Count,
                        Controller = player == 'U' ? PlayerController.User : PlayerController.Computer,
                        Race = first.Race,
                        Name = first.Name,
                        StartPosition = first.StartPosition,
                        AllyLowPriorityFlags = first.AllyLowPriorityFlags,
                        AllyHighPriorityFlags = first.AllyHighPriorityFlags,
                        EnemyLowPriorityFlags = first.EnemyLowPriorityFlags,
                        EnemyHighPriorityFlags = first.EnemyHighPriorityFlags,
                    });
                }

                info.Forces.Add(new ForceData { Flags = force.Flags, Name = force.Name, Players = mask });
            }
        });

        var change = SmallMap.Save(SmallMap.Script, MapInfo.FileName, SmallMap.File(MapInfo.FileName), info);

        Assert.Empty(change.Notes);
        Assert.Contains($"\r\nSetGamePlacement(MAP_PLACEMENT_{placement})\r\n", change.Text ?? SmallMap.Script);
    }

    // On a new map the info file's place, which the script has, is not quite that of the start location unit.
    [Fact]
    public void A_start_location_is_where_the_info_file_has_it()
    {
        var (before, after) = (
            SmallMap.Info(info => info.Players[0].StartPosition = new(-951.3f, -801.8f)),
            SmallMap.Info(info => info.Players[0].StartPosition = new(640f, -704f)));
        var script = Regex.Replace(SmallMap.Script, @"DefineStartLocation\(0, .*\)", "DefineStartLocation(0, -951.3, -801.8)");

        var change = SmallMap.Save(script, MapInfo.FileName, before, after);

        Assert.Empty(change.Notes);
        Assert.Equal(script.Replace("-951.3, -801.8", "640.0, -704.0", StringComparison.Ordinal), change.Text);
    }

    // Its variable is the script's only one, so the script has none while the part is written again.
    [Fact]
    public void A_maps_only_region_can_be_renamed_and_removed_again()
    {
        var first = SmallMap.First(MapRegions.FileName);
        var renamed = SmallMap.Regions(regions => regions.Add(SmallMap.NewRegion("Gate")));
        var placed = PlaceFirst(MapRegions.FileName);

        var change = SmallMap.Save(placed, MapRegions.FileName, first, renamed);

        Assert.Empty(change.Notes);
        Assert.Equal(placed.Replace("gg_rct_Region_000", "gg_rct_Gate", StringComparison.Ordinal), change.Text);

        change = SmallMap.Save(change.Text!, MapRegions.FileName, renamed, SmallMap.File(MapRegions.FileName));

        Assert.Empty(change.Notes);
        Assert.Equal(SmallMap.Script, change.Text);
    }

    // As code that was pasted from another program has them.
    [Theory]
    [InlineData("\n", "\r\n")]
    [InlineData("\r\n", "\n")]
    public void The_users_own_lines_keep_their_line_ends(string users, string others)
    {
        var own = string.Join(users, "function Mine()", "local a = 1", "", "", "return a", "end", "", "");
        var script = SmallMap.Script.ReplaceLineEndings(others).Replace("function main()", own + "function main()", StringComparison.Ordinal);
        var (none, first) = (SmallMap.File(MapRegions.FileName), SmallMap.First(MapRegions.FileName));

        var written = SmallMap.Save(script, MapRegions.FileName, none, first).Text!;

        Assert.Contains(others + own + "function main()" + others, written);
        Assert.StartsWith("gg_rct_Region_000 = nil" + others + "function InitGlobals()" + others, written);
        Assert.DoesNotContain(users, written.Replace(own, "", StringComparison.Ordinal).Replace(others, "", StringComparison.Ordinal));
        Assert.Equal(script, SmallMap.Save(written, MapRegions.FileName, first, none).Text);
    }

    [Fact]
    public void A_script_with_no_functions_is_left_as_it_is_and_says_so()
    {
        var change = SmallMap.Save(
            "x = 1\r\n", MapRegions.FileName, SmallMap.File(MapRegions.FileName), SmallMap.First(MapRegions.FileName));

        Assert.Null(change.Text);
        Assert.Equal([Texts.Get("script.partCut", ("part", Texts.Get("script.part.regions")))], change.Notes);
    }

    // A folder's files are written one by one, the script first. When one after it fails, the next save finds the script
    // ahead of that file.
    [Fact]
    public void A_script_that_already_has_what_changed_is_left_and_says_nothing()
    {
        var change = SmallMap.Save(
            PlaceFirst(MapUnits.FileName), MapUnits.FileName, SmallMap.File(MapUnits.FileName), SmallMap.First(MapUnits.FileName));

        Assert.Null(change.Text);
        Assert.Empty(change.Notes);
    }

    [Fact]
    public void A_unit_and_an_item_that_triggers_name_are_made_into_variables_in_the_files_order()
    {
        var units = SmallMap.Units(units => units.AddRange(
        [
            SmallMap.NewUnit("hpea", 7, 100, 200), SmallMap.NewUnit("ratf", 3, 500, 600, item: true), SmallMap.NewUnit("hfoo", 2, 300, 400),
            SmallMap.NewUnit("ratf", 4, 700, 800, item: true),
        ]));
        var placed = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units).Text!;

        var one = SmallMap.Save(placed, MapUnits.FileName, units, units, SmallMap.Code("gg_unit_hfoo_0002"));

        // With World Editor's form the unit's other lines name the variable too, so another name later is no trouble.
        Assert.Empty(one.Notes);
        Assert.StartsWith("gg_trg_Kill = nil\r\ngg_unit_hfoo_0002 = nil\r\nfunction InitGlobals()", one.Text);
        Assert.Contains("\r\ngg_unit_hfoo_0002 = BlzCreateUnitWithSkin(p, FourCC(\"hfoo\"), 300.0, 400.0, 0.000, FourCC(\"hfoo\"))\r\n", one.Text);

        // Units and items are mixed among the globals, as they are in the file.
        var all = SmallMap.Save(
            one.Text!,
            MapUnits.FileName,
            units,
            units,
            SmallMap.Code("gg_item_ratf_0003", "gg_item_ratf_0004", "gg_unit_hfoo_0002", "gg_unit_hpea_0007"));

        Assert.Empty(all.Notes);
        Assert.StartsWith(
            "gg_trg_Kill = nil\r\ngg_unit_hpea_0007 = nil\r\ngg_item_ratf_0003 = nil\r\ngg_unit_hfoo_0002 = nil\r\ngg_item_ratf_0004 = nil\r\n"
            + "function InitGlobals()",
            all.Text);
        Assert.Contains("\r\ngg_item_ratf_0003 = BlzCreateItemWithSkin(FourCC(\"ratf\"), 500.0, 600.0, FourCC(\"ratf\"))\r\n", all.Text);
        Assert.Contains("\r\nBlzSetItemColor(gg_item_ratf_0003, ConvertPlayerColor(0))\r\n", all.Text);

        // The others keep their order when one goes.
        var fewer = SmallMap.Save(
            all.Text!, MapUnits.FileName, units, units, SmallMap.Code("gg_item_ratf_0003", "gg_item_ratf_0004", "gg_unit_hpea_0007"));

        Assert.StartsWith(
            "gg_trg_Kill = nil\r\ngg_unit_hpea_0007 = nil\r\ngg_item_ratf_0003 = nil\r\ngg_item_ratf_0004 = nil\r\nfunction InitGlobals()", fewer.Text);
    }

    // The editor before this one set a unit that a trigger named for the first time in a line of its own. It then took the
    // script's units for changed by hand, so the next unit placed never came into the game.
    [Fact]
    public void A_unit_set_in_a_line_of_its_own_is_made_into_its_variable_by_the_next_save()
    {
        static UnitData Hurt()
        {
            var unit = SmallMap.NewUnit("hfoo", 2, 300, 400);
            unit.HP = 50;
            return unit;
        }

        var before = SmallMap.Units(units => units.Add(Hurt()));
        var placed = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), before).Text!;
        var made = "u = BlzCreateUnitWithSkin(p, FourCC(\"hfoo\"), 300.0, 400.0, 0.000, FourCC(\"hfoo\"))\r\n";
        var old = "gg_unit_hfoo_0002 = nil\r\n" + placed.Replace(made, made + "gg_unit_hfoo_0002 = u\r\n", StringComparison.Ordinal);
        Assert.NotEqual(placed.Length + "gg_unit_hfoo_0002 = nil\r\n".Length, old.Length);
        var after = SmallMap.Units(units => units.AddRange([Hurt(), SmallMap.NewUnit("hpea", 3)]));

        var change = SmallMap.Save(old, MapUnits.FileName, before, after);

        Assert.Empty(change.Notes);
        Assert.Contains("\r\ngg_unit_hfoo_0002 = BlzCreateUnitWithSkin(p, FourCC(\"hfoo\")", change.Text);
        Assert.Contains("\r\nlife = GetUnitState(gg_unit_hfoo_0002, UNIT_STATE_LIFE)\r\n", change.Text);
        Assert.Contains("\r\nu = BlzCreateUnitWithSkin(p, FourCC(\"hpea\")", change.Text);
        Assert.DoesNotContain("gg_unit_hfoo_0002 = u\r\n", change.Text);
    }

    [Fact]
    public void A_unit_in_a_script_changed_by_hand_is_set_after_the_line_that_makes_it()
    {
        var units = SmallMap.Units(units => units.AddRange(
            [SmallMap.NewUnit("hfoo", 2, 300, 400), SmallMap.NewUnit("ratf", 3, 500, 600, item: true)]));
        var placed = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units).Text!;
        var byHand = placed.Replace("CreatePlayerBuildings()\r\nCreatePlayerUnits()", "print(1)\r\nCreatePlayerUnits()", StringComparison.Ordinal);
        Assert.NotEqual(placed, byHand);

        var change = SmallMap.Save(byHand, MapUnits.FileName, units, units, SmallMap.Code("gg_unit_hfoo_0002", "gg_item_ratf_0003"));

        Assert.Empty(change.Notes);
        Assert.StartsWith("gg_trg_Kill = nil\r\ngg_unit_hfoo_0002 = nil\r\ngg_item_ratf_0003 = nil\r\nfunction InitGlobals()", change.Text);
        Assert.Contains("300.0, 400.0, 0.000, FourCC(\"hfoo\"))\r\ngg_unit_hfoo_0002 = u\r\n", change.Text);
        Assert.Contains("500.0, 600.0, FourCC(\"ratf\"))\r\ngg_item_ratf_0003 = i\r\n", change.Text);
        Assert.Contains("print(1)", change.Text);
    }

    // A map from another editor can have any four characters for an id.
    [Fact]
    public void An_id_with_a_quote_is_a_whole_text_in_lua()
    {
        var units = SmallMap.Units(units => units.Add(SmallMap.NewUnit("h\"o ", 2, 300, 400)));
        var placed = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units).Text!;

        Assert.Contains("""BlzCreateUnitWithSkin(p, FourCC("h\"o "), 300.0""", placed);
    }

    // JASS has an id between single quotes, where these two cannot be.
    [Fact]
    public void An_id_with_a_single_quote_or_a_backslash_is_a_number()
    {
        var units = SmallMap.Units(units => units.AddRange(
            [SmallMap.NewUnit("h'01", 2, 300, 400), SmallMap.NewUnit("I\\o1", 3, 500, 600, item: true)]));
        var placed = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units);

        Assert.Empty(placed.Notes);
        Assert.Contains("BlzCreateUnitWithSkin(p, 0x68273031, 300.0, 400.0, 0.000, 0x68273031)", placed.Text);
        Assert.Contains("BlzCreateItemWithSkin(0x495C6F31, 500.0, 600.0, 0x495C6F31)", placed.Text);

        // The line that makes one is found by it, too.
        var byHand = placed.Text!.Replace("CreatePlayerBuildings()\r\nCreatePlayerUnits()", "print(1)\r\nCreatePlayerUnits()", StringComparison.Ordinal);
        var change = SmallMap.Save(byHand, MapUnits.FileName, units, units, SmallMap.Code("gg_unit_h_01_0002", "gg_item_I_o1_0003"));

        Assert.Empty(change.Notes);
        Assert.Contains("0x68273031)\r\ngg_unit_h_01_0002 = u\r\n", change.Text);
        Assert.Contains("0x495C6F31)\r\ngg_item_I_o1_0003 = i\r\n", change.Text);
    }

    // The editor before this one left the first trigger of such a map out of the script.
    [Fact]
    public void The_first_trigger_of_a_lua_map_with_nothing_on_it_goes_after_InitGlobals()
    {
        var code = SmallMap.Code();
        var change = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), SmallMap.File(MapUnits.FileName), code);

        Assert.Empty(change.Notes);
        Assert.StartsWith(
            string.Join("\r\n", ["gg_trg_Kill = nil", "function InitGlobals()", "end", "", .. code.Functions, "function InitCustomPlayerSlots()"]),
            change.Text);
        Assert.Contains("\r\nInitBlizzard()\r\nInitGlobals()\r\nInitCustomTriggers()\r\nend\r\n", change.Text);

        // Then a unit, whose functions go before the trigger's, and the trigger again.
        var placed = SmallMap.Save(change.Text!, MapUnits.FileName, SmallMap.File(MapUnits.FileName), SmallMap.First(MapUnits.FileName));

        Assert.Empty(placed.Notes);
        Assert.Equal(
            "InitGlobals CreateUnitsForPlayer0 CreatePlayerBuildings CreatePlayerUnits CreateAllUnits Trig_Kill_Actions InitTrig_Kill "
            + "InitCustomTriggers InitCustomPlayerSlots InitCustomTeams main config",
            string.Join(" ", Regex.Matches(placed.Text!, @"(?m)^function (\w+)\(").Select(match => match.Groups[1].Value)));
        Assert.Null(SmallMap.Save(placed.Text!, MapUnits.FileName, SmallMap.First(MapUnits.FileName), SmallMap.First(MapUnits.FileName), code).Text);
    }

    [Fact]
    public void A_unit_no_trigger_names_any_longer_loses_its_variable_unless_something_else_uses_it()
    {
        var file = SmallMap.First(MapUnits.FileName);
        var placed = PlaceFirst(MapUnits.FileName);
        var named = SmallMap.Save(placed, MapUnits.FileName, file, file, SmallMap.Code("gg_unit_hpea_0000")).Text!;
        var used = named.Replace("function main()\r\n", "function main()\r\nprint(gg_unit_hpea_0000)\r\n", StringComparison.Ordinal);

        Assert.Contains("gg_unit_hpea_0000 = nil\r\n", named);
        Assert.Equal(
            SmallMap.Save(placed, MapUnits.FileName, file, file, SmallMap.Code()).Text,
            SmallMap.Save(named, MapUnits.FileName, file, file, SmallMap.Code()).Text);
        Assert.Contains("gg_unit_hpea_0000 = nil\r\n", SmallMap.Save(used, MapUnits.FileName, file, file, SmallMap.Code()).Text);
    }

    // An undo after a save brings back what a trigger names.
    [Fact]
    public void A_unit_and_an_item_that_are_back_are_made_into_their_variables_again()
    {
        var without = SmallMap.File(MapUnits.FileName);
        var with = SmallMap.Units(units => units.AddRange(
            [SmallMap.NewUnit("hfoo", 2, 300, 400), SmallMap.NewUnit("ratf", 3, 500, 600, item: true)]));
        var code = SmallMap.Code("gg_unit_hfoo_0002", "gg_item_ratf_0003");
        var script = SmallMap.Save(SmallMap.Script, MapUnits.FileName, without, with, code).Text!;

        var gone = SmallMap.Save(script, MapUnits.FileName, with, without);

        Assert.Equal([Texts.Get("script.thingsLost", ("names", "gg_item_ratf_0003, gg_unit_hfoo_0002"))], gone.Notes);
        Assert.DoesNotContain("CreateAll", gone.Text);

        // It is said once.
        Assert.Empty(SmallMap.Save(gone.Text!, MapRegions.FileName, SmallMap.File(MapRegions.FileName), SmallMap.First(MapRegions.FileName)).Notes);

        var back = SmallMap.Save(gone.Text!, MapUnits.FileName, without, with);

        Assert.Empty(back.Notes);
        Assert.Equal(script, back.Text);
    }

    // As earlier saves left a unit that had been gone.
    [Fact]
    public void A_unit_that_the_script_uses_and_does_not_set_is_set_by_the_next_save()
    {
        var units = SmallMap.Units(units => units.Add(SmallMap.NewUnit("hfoo", 2, 300, 400)));
        var script = SmallMap.Save(
            SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units, SmallMap.Code("gg_unit_hfoo_0002")).Text!;
        var unset = script.Replace("gg_unit_hfoo_0002 = BlzCreate", "u = BlzCreate", StringComparison.Ordinal);
        Assert.NotEqual(script, unset);

        var change = SmallMap.Save(
            unset,
            new() { [MapUnits.FileName] = units, [MapRegions.FileName] = SmallMap.File(MapRegions.FileName) },
            new() { [MapUnits.FileName] = units, [MapRegions.FileName] = SmallMap.First(MapRegions.FileName) });

        Assert.Empty(change.Notes);
        Assert.Contains("\r\ngg_unit_hfoo_0002 = BlzCreateUnitWithSkin(p, FourCC(\"hfoo\")", change.Text);
        Assert.Contains("gg_rct_Region_000 = Rect(", change.Text);
    }

    [Fact]
    public void A_unit_that_only_a_comment_names_is_not_missed()
    {
        var (without, with) = (SmallMap.File(MapUnits.FileName), SmallMap.First(MapUnits.FileName));
        var code = SmallMap.Code() with { Header = ["-- gg_unit_hpea_0000"], InTexts = new HashSet<string> { "gg_unit_hpea_0000" } };
        var script = SmallMap.Save(PlaceFirst(MapUnits.FileName), MapUnits.FileName, with, with, code).Text!;
        Assert.Contains("\r\ngg_unit_hpea_0000 = BlzCreateUnitWithSkin(", script);

        Assert.Empty(SmallMap.Save(script, MapUnits.FileName, with, without).Notes);
    }

    [Fact]
    public void A_unit_that_only_the_users_text_names_has_a_variable()
    {
        var file = SmallMap.First(MapUnits.FileName);
        var code = SmallMap.Code() with { Header = ["boss = gg_unit_hpea_0000", "-- gg_unit_hfoo_0009 is gone"] };

        var change = SmallMap.Save(PlaceFirst(MapUnits.FileName), MapUnits.FileName, file, file, code);

        Assert.Empty(change.Notes);
        Assert.StartsWith("gg_trg_Kill = nil\r\ngg_unit_hpea_0000 = nil\r\nfunction InitGlobals()", change.Text);
        Assert.Contains("\r\ngg_unit_hpea_0000 = BlzCreateUnitWithSkin(", change.Text);
        Assert.Null(SmallMap.Save(change.Text!, MapUnits.FileName, file, file, code).Text);
    }

    // As World Editor has it (3.0.1, 2026-12-24), but for what the user's other code uses: World Editor's script fails there.
    [Theory]
    [InlineData("-- gg_unit_hpea_0000")]
    [InlineData("--[[ a comment\nof gg_unit_hpea_0000 ]] print(1)")]
    [InlineData("print(\"\\\"gg_unit_hpea_0000\", 'gg_unit_hpea_0000')")]
    [InlineData("--[==[ ]] ]==] print([[gg_unit_hpea_0000]])")]
    public void A_unit_that_the_users_code_does_not_use_has_no_variable_unless_a_triggers_own_text_names_it(string line)
    {
        var file = SmallMap.First(MapUnits.FileName);
        var placed = PlaceFirst(MapUnits.FileName);
        var code = SmallMap.Code() with { Header = line.Split('\n') };

        Assert.StartsWith("gg_trg_Kill = nil\r\nfunction InitGlobals()", Written(code));
        Assert.StartsWith("gg_trg_Kill = nil\r\ngg_unit_hpea_0000 = nil\r\n", Written(code with { Header = [.. code.Header, "print(gg_unit_hpea_0000)"] }));

        var named = Written(code with { InTexts = new HashSet<string> { "gg_unit_hpea_0000", "gg_unit_hfoo_0009" } });

        Assert.StartsWith("gg_trg_Kill = nil\r\ngg_unit_hpea_0000 = nil\r\nfunction InitGlobals()", named);
        Assert.Contains("\r\ngg_unit_hpea_0000 = BlzCreateUnitWithSkin(", named);
        Assert.Equal(Written(code), SmallMap.Save(named, MapUnits.FileName, file, file, code).Text);

        string Written(TriggerCode triggers)
        {
            var change = SmallMap.Save(placed, MapUnits.FileName, file, file, triggers);
            Assert.Empty(change.Notes);
            return change.Text!;
        }
    }

    // World Editor declares a variable for it and never sets it.
    [Theory]
    [InlineData(MapUnits.FileName, "gg_unit_hpea_0000")]
    [InlineData(MapDoodads.FileName, "gg_dest_LTlt_0000")]
    public void A_thing_that_only_something_switched_off_names_is_no_trouble_to_a_later_save(string file, string name)
    {
        var (first, code) = (SmallMap.First(file), SmallMap.Code() with { Named = new HashSet<string> { name, "gg_unit_hfoo_0009" } });
        var script = SmallMap.Save(PlaceFirst(file), file, first, first, code).Text!;
        Assert.StartsWith($"gg_trg_Kill = nil\r\n{name} = nil\r\nfunction InitGlobals()", script);
        var changed = file == MapUnits.FileName
            ? SmallMap.Units(units => units.AddRange([SmallMap.NewUnit("hpea", 0), SmallMap.NewUnit("hfoo", 1)]))
            : SmallMap.Doodads(doodads => doodads.AddRange(
                [SmallMap.NewDestructable("LTlt", 0, "ratf"), SmallMap.NewDestructable("LTlt", 1, "phea")]));

        Assert.Null(SmallMap.Save(script, file, first, first, code).Text);
        var change = SmallMap.Save(script, file, first, changed, code);

        Assert.Empty(change.Notes);
        Assert.Contains(file == MapUnits.FileName ? "FourCC(\"hfoo\")" : "function Doodad000001_DropItems()", change.Text);
        Assert.DoesNotContain(name + " = BlzCreate", change.Text);
        Assert.DoesNotContain(name, SmallMap.Save(script, file, first, first, SmallMap.Code()).Text);
    }

    [Fact]
    public void A_maps_triggers_can_all_go_again()
    {
        var file = SmallMap.File(MapUnits.FileName);
        var placed = SmallMap.Save(SmallMap.Script, MapUnits.FileName, file, file, SmallMap.Code()).Text!;

        var change = SmallMap.Save(placed, MapUnits.FileName, file, file, SmallMap.Code() with
        {
            TriggerVariables = [], Functions = [], Starts = false,
        });

        Assert.Empty(change.Notes);
        Assert.Equal(SmallMap.Script, change.Text);
    }

    // A protected map has no trigger files. In the scripts of some 660 other maps every trigger was in the map's files.
    [Fact]
    public void Triggers_do_not_take_the_place_of_ones_the_maps_files_never_had()
    {
        var file = SmallMap.File(MapUnits.FileName);
        var script = SmallMap.Save(SmallMap.Script, MapUnits.FileName, file, file, SmallMap.Code()).Text!;

        Assert.Equal([Texts.Get("script.triggersKept", ("reason", Texts.Get("script.triggersLost")))], Over(script).Notes);
        Assert.Null(Over(script).Text);
        Assert.Null(Over(script, "gg_trg_Other").Text);
        Assert.Contains("gg_trg_New = nil", Over(script, "gg_trg_Kill").Text);
        Assert.Contains("gg_trg_New = nil", Over(SmallMap.Script).Text);

        // As the editor before this one named "Go!".
        var older = script.Replace("gg_trg_Kill", "gg_trg_Go_", StringComparison.Ordinal);
        Assert.Contains("gg_trg_New = nil", Over(older, "gg_trg_Go_u").Text);

        ScriptChange Over(string script, params string[] before)
        {
            var code = SmallMap.Code() with { TriggerVariables = ["gg_trg_New = nil"], Before = before.ToHashSet() };
            return SmallMap.Save(script, MapUnits.FileName, file, file, code);
        }
    }

    [Fact]
    public void The_maps_own_code_goes_after_the_functions_that_make_things_and_the_scripts_before_them()
    {
        var file = SmallMap.First(MapRegions.FileName);
        var placed = PlaceFirst(MapRegions.FileName);

        var code = SmallMap.Code() with { Header = ["top = 1"], Scripts = [new("One", ["mine = 2", ""]), new("Two", ["mine = 3"])] };

        var change = SmallMap.Save(placed, MapRegions.FileName, file, file, code);

        Assert.Empty(change.Notes);
        Assert.Contains("\r\nfunction InitGlobals()\r\nend\r\n\r\nmine = 2\r\n\r\nmine = 3\r\nfunction CreateRegions()\r\n", change.Text);
        Assert.Contains("\r\nend\r\n\r\ntop = 1\r\nfunction Trig_Kill_Actions()\r\n", change.Text);
        Assert.Null(SmallMap.Save(change.Text!, MapRegions.FileName, file, file, code).Text);
    }

    // World Editor writes the user's own code as it is. Its own functions have no banner in Lua, only their names.
    [Theory]
    [InlineData("InitSounds")]
    [InlineData("CreateAllUnits")]
    [InlineData("InitTechTree")]
    [InlineData("main")]
    public void A_function_of_the_users_own_stays_theirs_whatever_its_name_is(string name)
    {
        var (header, item, trigger) = (Own(1), Own(2), Own(3));
        var none = SmallMap.UserCode("", "", "");
        var own = SmallMap.UserCode(Text(header), Text(item), Text(trigger));
        var (empty, first) = (SmallMap.File(MapRegions.FileName), SmallMap.First(MapRegions.FileName));
        var noTriggers = SmallMap.Code() with { TriggerVariables = [], Functions = [], Starts = false };
        foreach (var units in new[] { SmallMap.File(MapUnits.FileName), SmallMap.First(MapUnits.FileName) })
        {
            var placed = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units).Text ?? SmallMap.Script;
            foreach (var bare in new[] { SmallMap.Code(), noTriggers })
            {
                var code = bare with { Header = header, Scripts = [new("Mine", item)], Functions = bare.Starts ? [.. trigger, .. bare.Functions] : [] };

                var script = Save(placed, none, own, code);

                Assert.Equal(bare.Starts ? 3 : 2, Regex.Count(script, "mine = "));
                Assert.Equal(script, Save(script, own, own, code));
                Assert.Equal(Save(placed, none, none, bare), Save(script, own, none, bare));

                // The map's first region, and its place among the others when the triggers are saved again.
                Assert.Equal(
                    Save(Save(placed, none, none, null, empty, first), none, own, code, first, first),
                    Save(Save(script, own, own, null, empty, first), own, own, code, first, first));
            }

            string Save(string script, byte[] before, byte[] after, TriggerCode? code, byte[]? regions = null, byte[]? regionsAfter = null)
            {
                var change = SmallMap.Save(script, Files(before, regions), Files(after, regionsAfter), code);
                Assert.Empty(change.Notes);
                return change.Text ?? script;
            }

            Dictionary<string, byte[]> Files(byte[] code, byte[]? regions) => new()
            {
                [MapCustomTextTriggers.FileName] = code, [MapUnits.FileName] = units, [MapRegions.FileName] = regions ?? empty,
            };
        }

        string[] Own(int number) => [$"function {name}()", $"\tmine = {number}", "end", ""];
        static string Text(string[] lines) => string.Join("\r\n", lines);
    }

    // World Editor puts the lines after an action's first in without an indent.
    [Theory]
    [InlineData("InitSounds")]
    [InlineData("CreateAllUnits")]
    [InlineData("main")]
    public void A_function_in_a_custom_script_action_stays_there_whatever_its_name_is(string name)
    {
        string[] lines = ["local mine = 0", $"function {name}()", "mine = 1", "end"];
        var (empty, first) = (SmallMap.File(MapRegions.FileName), SmallMap.First(MapRegions.FileName));
        var none = SmallMap.Code();
        var code = none with { Functions = [none.Functions[0], .. lines, .. none.Functions.Skip(1)] };
        var (without, with) = (Triggers("Comment"), Triggers(string.Join("\r\n", lines)));

        var script = Save(SmallMap.Script, without, with, code);

        Assert.Equal(script, Save(script, with, with, code));
        Assert.Equal(Save(SmallMap.Script, without, without, none), Save(script, with, without, none));
        Assert.Equal(
            Save(Save(SmallMap.Script, without, without, null, empty, first), without, with, code, first, first),
            Save(script, with, with, null, empty, first));

        static byte[] Triggers(string text) => Encoding.UTF8.GetBytes($"WTG!\0CustomScriptCode\0{text}\0");

        string Save(string script, byte[] before, byte[] after, TriggerCode? code, byte[]? regions = null, byte[]? regionsAfter = null)
        {
            var change = SmallMap.Save(script, Files(before, regions), Files(after, regionsAfter), code);
            Assert.Empty(change.Notes);
            return change.Text ?? script;
        }

        Dictionary<string, byte[]> Files(byte[] triggers, byte[]? regions) =>
            new() { [MapTriggers.FileName] = triggers, [MapRegions.FileName] = regions ?? empty };
    }

    [Fact]
    public void Triggers_that_name_what_the_script_does_not_make_keep_the_ones_it_has()
    {
        var file = SmallMap.File(MapUnits.FileName);
        var script = SmallMap.Save(SmallMap.Script, MapUnits.FileName, file, file, SmallMap.Code()).Text!;

        // What was placed in the same save still gets in.
        var change = SmallMap.Save(script, MapUnits.FileName, file, SmallMap.First(MapUnits.FileName), SmallMap.Code("gg_unit_hfoo_0009"));

        Assert.Contains("gg_unit_hfoo_0009", Assert.Single(change.Notes));
        Assert.DoesNotContain("gg_unit_hfoo_0009", change.Text);
        Assert.Contains("function CreateAllUnits()", change.Text);
        Assert.Contains("function Trig_Kill_Actions()", change.Text);
    }

    [Fact]
    public void A_destructable_is_made_by_the_script_while_a_trigger_names_it_and_by_the_game_again_after_that()
    {
        var file = SmallMap.Doodads(doodads => doodads.AddRange([SmallMap.NewDestructable("LTlt", 0), SmallMap.NewDestructable("LTlt", 1)]));

        var named = SmallMap.Save(SmallMap.Script, MapDoodads.FileName, file, file, SmallMap.Code("gg_dest_LTlt_0001"));

        Assert.Empty(named.Notes);
        Assert.StartsWith("gg_trg_Kill = nil\r\ngg_dest_LTlt_0001 = nil\r\nfunction InitGlobals()\r\n", named.Text);
        Assert.Single(Regex.Matches(named.Text!, @"gg_dest_\w+ = \w*CreateDestructable\w*\("));
        Assert.Contains("\r\nCreateAllDestructables()\r\n", named.Text);
        Assert.Equal([false, true], SmallMap.Marks(named.Doodads!));

        var after = SmallMap.Save(named.Text!, MapDoodads.FileName, named.Doodads!, named.Doodads!, SmallMap.Code());

        Assert.Empty(after.Notes);
        Assert.DoesNotContain("Destructable", after.Text);
        Assert.Equal(file, after.Doodads);
    }

    [Fact]
    public void A_destructable_the_script_makes_already_needs_no_other_mark()
    {
        var file = SmallMap.Doodads(doodads => doodads.Add(SmallMap.NewDestructable("LTlt", 0)));
        var named = SmallMap.Save(SmallMap.Script, MapDoodads.FileName, file, file, SmallMap.Code("gg_dest_LTlt_0000"));

        var again = SmallMap.Save(named.Text!, MapDoodads.FileName, named.Doodads!, named.Doodads!, SmallMap.Code("gg_dest_LTlt_0000"));

        Assert.Equal((null, null), (again.Text, again.Doodads));
        Assert.Empty(again.Notes);
    }

    // Marked, it would be nowhere: neither the game nor the script would make it.
    [Fact]
    public void A_destructable_is_not_marked_when_the_script_cannot_make_it()
    {
        var before = SmallMap.First(MapDoodads.FileName);
        var script = PlaceFirst(MapDoodads.FileName).Replace("SaveDyingWidget", "MyOwn", StringComparison.Ordinal);
        var after = SmallMap.Doodads(doodads => doodads.AddRange(
            [SmallMap.NewDestructable("LTlt", 0, "ratf"), SmallMap.NewDestructable("LTlt", 1)]));

        var change = SmallMap.Save(script, MapDoodads.FileName, before, after, SmallMap.Code("gg_dest_LTlt_0001"));

        Assert.Equal((null, null), (change.Text, change.Doodads));
        Assert.Equal(
            [
                Texts.Get("script.partCut", ("part", Texts.Get("script.part.destructables"))),
                Texts.Get("script.triggersKept", ("reason", Texts.Get("script.notMade", ("name", "gg_dest_LTlt_0001")))),
            ],
            change.Notes);
    }

    [Fact]
    public void A_tree_that_the_script_goes_on_making_stays_marked()
    {
        const string One = "gg_dest_LTlt_0001", Other = "gg_dest_LTlt_0002";
        var both = SmallMap.Doodads(all => all.AddRange([SmallMap.NewDestructable("LTlt", 1), SmallMap.NewDestructable("LTlt", 2)]));
        var first = SmallMap.Save(SmallMap.Script, MapDoodads.FileName, SmallMap.Doodads(_ => { }), both, SmallMap.Code(One, Other));
        var left = SmallMap.Doodads(all => all.Add(SmallMap.NewDestructable("LTlt", 1))); // the other is deleted, as the terrain tools write it

        var second = SmallMap.Save(first.Text!, MapDoodads.FileName, first.Doodads!, left);

        Assert.Contains(One + " = BlzCreateDestructable", second.Text ?? first.Text);
        Assert.Equal([true], SmallMap.Marks(second.Doodads ?? left));
    }

    // Its part was changed by hand, so it stays as it is.
    [Theory]
    [InlineData("ratf", "ratf")]
    [InlineData(null, null)]
    public void A_tree_keeps_its_mark_when_its_items_change_and_the_script_stays(string? first, string? other)
    {
        static byte[] Trees(string? first, string? other) => SmallMap.Doodads(all =>
            all.AddRange([SmallMap.NewDestructable("LTlt", 0, first), SmallMap.NewDestructable("LTlt", 1, other)]));
        var (before, after) = (Trees("ratf", null), Trees(first, other));
        var script = PlaceFirst(MapDoodads.FileName).Replace("SaveDyingWidget", "MyOwn", StringComparison.Ordinal);

        var change = SmallMap.Save(script, MapDoodads.FileName, before, after);

        Assert.Null(change.Text);
        Assert.Equal([Texts.Get("script.partCut", ("part", Texts.Get("script.part.destructables")))], change.Notes);
        Assert.Equal([true, false], SmallMap.Marks(change.Doodads!));
    }

    [Fact]
    public void A_tree_that_the_script_does_not_make_is_not_marked()
    {
        const string One = "gg_dest_LTlt_0001", Other = "gg_dest_LTlt_0002";
        var both = SmallMap.Doodads(all => all.AddRange([SmallMap.NewDestructable("LTlt", 1), SmallMap.NewDestructable("LTlt", 2)]));
        var first = SmallMap.Save(SmallMap.Script, MapDoodads.FileName, SmallMap.Doodads(_ => { }), both, SmallMap.Code(Other));
        var tree = SmallMap.NewDestructable("LTlt", 1);
        tree.State = DoodadState.NonSolidInvisible; // as it was when the map was opened: a trigger named it then
        var left = SmallMap.Doodads(all => all.Add(tree));

        var second = SmallMap.Save(first.Text!, MapDoodads.FileName, first.Doodads!, left);

        Assert.DoesNotContain(One, second.Text ?? first.Text);
        Assert.Equal([false], SmallMap.Marks(second.Doodads ?? left));
    }

    [Fact]
    public void A_unit_that_own_code_named_before_it_was_there_gets_its_variable()
    {
        const string Unit = "gg_unit_hfoo_0001";
        var without = SmallMap.File(MapUnits.FileName);
        var code = SmallMap.Code(Unit) with { Placed = new HashSet<string>(), InTexts = new HashSet<string> { Unit } };
        var script = SmallMap.Save(SmallMap.Script, MapUnits.FileName, without, without, code).Text!;

        var placed = SmallMap.Save(script, MapUnits.FileName, without, SmallMap.Units(units => units.Add(SmallMap.NewUnit("hfoo", 1))));

        Assert.Contains($"KillWidget({Unit})", placed.Text);
        Assert.Contains($"{Unit} = nil\r\n", placed.Text);
        Assert.Contains($"\r\n{Unit} = BlzCreateUnitWithSkin(", placed.Text);
    }

    [Theory]
    [InlineData("set gg_snd_tone = CreateSound( \"tone.wav\", false, false, false, 0, 0, \"\" )", "call SetSoundDuration( gg_snd_tone, 987 )")]
    [InlineData("set gg_snd_tone=CreateSound(\"tone.wav\", false, false, false, 0, 0, \"\")", "call SetSoundDuration(gg_snd_tone, 987)")]
    public void The_length_of_a_sound_is_found_with_any_spaces(string make, string length)
    {
        const string Rule = "//***************************************************************************";
        static string Banner(string title) => $"{Rule}\n//*\n//*  {title}\n//*\n{Rule}\n\n";
        var script = new Script(
            Banner("Custom Script Code") + Banner("Sound Assets") + $"function InitSounds takes nothing returns nothing\n    {make}\n    {length}\nendfunction\n",
            lua: false,
            []);

        Assert.Equal(987, SoundLengths.In(script, []).Of(new War3Net.Build.Audio.Sound { Name = "gg_snd_tone", FilePath = "tone.wav" }));
    }

    // The script and the file as World Editor 1.31 wrote them for (4)Deadlock and others: another title, and no keys of a dialogue.
    // A later one has both.
    [Theory]
    [InlineData(MapSoundsFormatVersion.v1, "Sounds")]
    [InlineData(MapSoundsFormatVersion.v3, "Sound Assets")]
    public void The_sounds_of_a_map_of_an_older_World_Editor_can_be_edited(MapSoundsFormatVersion layout, string title)
    {
        var jass = $"""
            globals
                sound                   gg_snd_boom                = null
            endglobals

            //***************************************************************************
            //*
            //*  {title}
            //*
            //***************************************************************************

            function InitSounds takes nothing returns nothing
                set gg_snd_boom = CreateSound( "gg_snd_boom.wav", false, false, false, 10, 10, "" )
                call SetSoundDuration( gg_snd_boom, 848 )
                call SetSoundChannel( gg_snd_boom, 0 )
                call SetSoundVolume( gg_snd_boom, 127 )
                call SetSoundPitch( gg_snd_boom, 1.0 )
            endfunction

            //***************************************************************************
            //*
            //*  Main Initialization
            //*
            //***************************************************************************

            function main takes nothing returns nothing
                call InitSounds(  )
                call InitBlizzard(  )
            endfunction

            """.ReplaceLineEndings("\r\n");
        var info = SmallMap.Info(info => (info.FormatVersion, info.ScriptLanguage) = (MapInfoFormatVersion.v25, ScriptLanguage.Jass));
        var old = SmallMap.Sounds(layout, SmallMap.NewSound("gg_snd_boom"));

        var added = SmallMap.Save(
            jass, MapSounds.FileName, old,
            SmallMap.Sounds(MapSoundsFormatVersion.v3, SmallMap.NewSound("gg_snd_boom"), SmallMap.NewSound("gg_snd_new")), info: info);
        var gone = SmallMap.Save(jass, MapSounds.FileName, old, SmallMap.Sounds(MapSoundsFormatVersion.v3), info: info);

        Assert.Empty(added.Notes);
        Assert.Contains("set gg_snd_new = CreateSound( \"gg_snd_new.wav\", ", added.Text);
        Assert.Contains("call SetSoundDuration( gg_snd_boom, 848 )", added.Text);
        Assert.Single(Regex.Matches(added.Text!, "function InitSounds "));
        Assert.DoesNotContain("TRIGSTR_", added.Text);
        Assert.Empty(gone.Notes);
        Assert.DoesNotContain("InitSounds", gone.Text);
    }

    // As World Editors before 1.31 wrote them, in Hive's Revenge II and others: the file leaves all values of a sound of the game's to its
    // row, which only the script names, and a file that could not be read got no length.
    [Fact]
    public void A_sound_of_the_games_keeps_the_row_that_the_script_of_an_older_World_Editor_names()
    {
        const string of = "    set gg_snd_What = CreateSound( \"What.wav\", false, true, true, 10, 10, \"\" )\r\n    call SetSoundParamsFromLabel( gg_snd_What, \"FootmanWhat\" )\r\n    call SetSoundDuration( gg_snd_What, 1000 )\r\n";
        const string own = "    set gg_snd_mine = CreateSound( \"gg_snd_mine.wav\", false, false, false, 10, 10, \"\" )\r\n    call SetSoundChannel( gg_snd_mine, 0 )\r\n    call SetSoundVolume( gg_snd_mine, 127 )\r\n    call SetSoundPitch( gg_snd_mine, 1.0 )\r\n";
        var jass = OldScript(
            "    sound                   gg_snd_What                = null\r\n    sound                   gg_snd_mine                = null\r\n",
            "",
            Banner("Sounds") + "function InitSounds takes nothing returns nothing\r\n" + of + own + "endfunction\r\n\r\n",
            "    call InitSounds(  )\r\n");
        var old = SmallMap.Sounds(MapSoundsFormatVersion.v1, Game(), SmallMap.NewSound("gg_snd_mine"));
        var louder = Game();
        louder.Volume = 100;
        var renamed = Game();
        renamed.Name = "gg_snd_Other";

        var added = Save(Game(), SmallMap.NewSound("gg_snd_mine"), SmallMap.NewSound("gg_snd_new"));
        var set = Save(louder, SmallMap.NewSound("gg_snd_mine"));
        var other = Save(renamed, SmallMap.NewSound("gg_snd_mine"));

        Assert.Empty(added.Notes);
        Assert.Contains(of + own + "    set gg_snd_new = CreateSound( \"gg_snd_new.wav\", ", added.Text);
        Assert.Contains("call SetSoundDuration( gg_snd_new, 4000 )", added.Text);
        Assert.Contains(of + "    call SetSoundVolume( gg_snd_What, 100 )\r\n" + own, set.Text);
        Assert.Contains(of.Replace("gg_snd_What", "gg_snd_Other") + own, other.Text);

        ScriptChange Save(params Sound[] sounds) => SmallMap.Save(
            jass, MapSounds.FileName, old, SmallMap.Sounds(MapSoundsFormatVersion.v3, sounds), info: OldInfo(6052));

        static Sound Game()
        {
            var sound = SmallMap.NewSound("gg_snd_What");
            sound.FilePath = "What.wav";
            sound.Flags = SoundFlags.Is3DSound | SoundFlags.StopWhenOutOfRange;
            (sound.Volume, sound.Channel, sound.Priority) = (-1, SoundChannel.Undefined, -1);
            sound.Pitch = sound.PitchVariance = SoundNumbers.Unset;
            return sound;
        }
    }

    // The World Editor of 2009 wrote so in Helms Deep 5.6.8, and a later one an empty order in a script of build 6059.
    [Theory]
    [InlineData(6052, false)]
    [InlineData(6059, true)]
    public void Units_go_on_as_an_older_World_Editor_wrote_them(int editor, bool order)
    {
        var made = $"""
                set u = CreateUnit( p, 'hfoo', 0.0, 0.0, 0.000 )
                call SetUnitState( u, UNIT_STATE_MANA, 0 ){(order ? "\n    call IssueImmediateOrder( u, \"\" )" : "")}

            """.ReplaceLineEndings("\r\n");
        var jass = OldScript("", "", OldUnits(made), "    call CreateAllUnits(  )\r\n");

        var change = SmallMap.Save(
            jass, MapUnits.FileName, Units(Unit(0)), Units(Unit(64), Unit(128)), info: OldInfo(editor), fields: ["A000 base Aweb", "Aweb aord web"]);

        Assert.Empty(change.Notes);
        Assert.Equal(OldScript("", "", OldUnits(made.Replace(" 0.0, 0.0,", " 64.0, 0.0,") + made.Replace(" 0.0, 0.0,", " 128.0, 0.0,")),
            "    call CreateAllUnits(  )\r\n"), change.Text);

        static byte[] Units(params UnitData[] placed) => SmallMap.Units(units =>
        {
            units.Clear();
            units.AddRange(placed);
        });

        static UnitData Unit(float x)
        {
            var unit = SmallMap.NewUnit("hfoo", (int)x, x);
            unit.MP = 0;
            unit.AbilityData.Add(new ModifiedAbilityData { AbilityId = "A000".FromRawcode() });
            return unit;
        }
    }

    // Before 1.31 the map's own script came after the parts that make things, and had the first banner of custom code.
    [Fact]
    public void What_is_placed_reaches_an_older_script_with_code_of_the_users_after_it()
    {
        const string own = "function Mine takes nothing returns nothing\r\nendfunction\r\n";
        var things = Banner("Sounds") + "function InitSounds takes nothing returns nothing\r\nendfunction\r\n\r\n"
            + OldUnits("    set u = CreateUnit( p, 'hfoo', 0.0, 0.0, 0.000 )\r\n");
        var jass = OldScript("", own, things, "    call CreateAllUnits(  )\r\n");

        var moved = SmallMap.Save(jass, MapUnits.FileName, Units(0), Units(64), info: OldInfo(6059));
        var region = SmallMap.Save(jass, MapRegions.FileName, SmallMap.File(MapRegions.FileName), SmallMap.First(MapRegions.FileName), info: OldInfo(6059));

        Assert.Empty(moved.Notes);
        Assert.Equal(jass.Replace("'hfoo', 0.0,", "'hfoo', 64.0,"), moved.Text);
        Assert.Empty(region.Notes);
        Assert.Matches("(?s)function CreateAllUnits .*function CreateRegions .*Custom Script Code.*function Mine ", region.Text);

        static byte[] Units(float x) => SmallMap.Units(units =>
        {
            units.Clear();
            units.Add(SmallMap.NewUnit("hfoo", 1, x));
        });
    }

    // Where nothing tells which of the parts are World Editor's, those before the first banner of custom code are left alone.
    [Theory]
    [InlineData("Unit Creation", "Regions")]
    [InlineData("Triggers", "Players")]
    public void Parts_that_are_no_older_scripts_are_not_found_before_the_banner_of_custom_code(string before, string after)
    {
        var script = new Script(OldScript("", Banner(after), Banner(before), ""), lua: false, []);

        Assert.Equal(Section.CustomScript, script.Parts()[0].Section);
    }

    // Swedish has another sign for a minus, and Hebrew one more that is not seen.
    [Theory]
    [InlineData("en-US")]
    [InlineData("sv-SE")]
    [InlineData("he-IL")]
    public void The_key_of_no_text_is_the_same_in_every_language(string language)
    {
        var sound = SmallMap.NewSound("gg_snd_boom");
        (sound.FacialAnimationLabel, sound.FacialAnimationGroupLabel) = ("L", "G");
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language);

            var script = SmallMap.Save(
                SmallMap.Script, MapSounds.FileName, SmallMap.Sounds(MapSoundsFormatVersion.v3), SmallMap.Sounds(MapSoundsFormatVersion.v3, sound)).Text;

            Assert.Contains("SetDialogueTextKey(gg_snd_boom, \"TRIGSTR_-1\")", script, StringComparison.Ordinal);
            Assert.Contains("SetDialogueSpeakerNameKey(gg_snd_boom, \"TRIGSTR_-1\")", script, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Triggers_that_name_a_unit_are_kept_when_the_units_cannot_be_read()
    {
        const string Unit = "gg_unit_hfoo_0001";
        var cut = SmallMap.Units(units => units.Add(SmallMap.NewUnit("hfoo", 1)))[..^4];

        var change = SmallMap.Save(SmallMap.Script, MapUnits.FileName, cut, cut, SmallMap.Code(Unit));

        Assert.True(change.TriggersBehind);
        Assert.Contains(change.Notes, note => note.Contains(Unit, StringComparison.Ordinal));
    }

    // Somebody changed it by hand.
    [Fact]
    public void A_function_that_does_not_end_does_not_stop_a_save()
    {
        var script = SmallMap.Script.ReplaceLineEndings("\n").Replace("function InitGlobals()\nend\n", "function InitGlobals()\n", StringComparison.Ordinal);
        Assert.Contains("function InitGlobals()\n\n", script);

        var change = SmallMap.Save(script, MapRegions.FileName, SmallMap.File(MapRegions.FileName), SmallMap.First(MapRegions.FileName));
        var triggers = SmallMap.Save(script, MapRegions.FileName, SmallMap.File(MapRegions.FileName), SmallMap.File(MapRegions.FileName), SmallMap.Code());

        Assert.Null(change.Text);
        Assert.Contains(Texts.Get("script.part.regions"), change.Behind);
        Assert.True(triggers.TriggersBehind);
    }

    [Theory]
    [InlineData("end;")]
    [InlineData("end -- all")]
    public void A_first_thing_goes_behind_a_function_that_ends_in_another_way_than_World_Editors(string end)
    {
        var script = SmallMap.Script.ReplaceLineEndings("\n").Replace("function InitGlobals()\nend\n", $"function InitGlobals()\n{end}\n", StringComparison.Ordinal);

        var change = SmallMap.Save(script, MapRegions.FileName, SmallMap.File(MapRegions.FileName), SmallMap.First(MapRegions.FileName));

        Assert.Empty(change.Notes);
        Assert.Contains($"{end}\n\nfunction CreateRegions()\n", change.Text);
    }

    [Fact]
    public void Own_code_that_sets_the_variable_of_a_placed_unit_does_not_keep_the_units_out()
    {
        static byte[] Footman(float x) => SmallMap.Units(units => units.Add(SmallMap.NewUnit("hfoo", 1, x)));
        var script = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), Footman(0)).Text!.Replace(
            "function InitCustomPlayerSlots()",
            "function Again()\r\ngg_unit_hfoo_0001 = CreateUnit(Player(0), FourCC(\"hfoo\"), 0, 0, 270)\r\nend\r\n\r\nfunction InitCustomPlayerSlots()",
            StringComparison.Ordinal);

        var change = SmallMap.Save(script, MapUnits.FileName, Footman(0), Footman(256));

        Assert.Empty(change.Notes);
        Assert.Contains("256.0", change.Text);
    }

    [Fact]
    public void Two_units_on_one_spot_get_a_variable_each()
    {
        var units = SmallMap.Units(all => all.AddRange([SmallMap.NewUnit("hfoo", 1), SmallMap.NewUnit("hfoo", 2)]));
        var script = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), units).Text!
            .Replace("function CreatePlayerBuildings()", "function CreatePlayerBuildings()\r\nprint(1)", StringComparison.Ordinal);

        var change = SmallMap.Save(script, MapUnits.FileName, units, units, SmallMap.Code("gg_unit_hfoo_0001", "gg_unit_hfoo_0002"));

        Assert.Contains("gg_unit_hfoo_0002 = u", change.Text);
        Assert.DoesNotMatch(@"= u\r\ngg_unit_hfoo_000\d = u\r\n", change.Text!);
    }

    [Theory]
    [InlineData("uDNR", false, "unitID = ChooseRandomCreep(-1)")]
    [InlineData("bDNR", false, "unitID = ChooseRandomNPBuilding()")]
    [InlineData("iDNR", true, "itemID = ChooseRandomItem")]
    public void One_picked_by_chance_that_has_no_choice_is_any(string type, bool item, string choice)
    {
        var one = SmallMap.NewUnit(type, 1, item: item);
        one.OwnerId = 24;
        one.RandomData = null;

        var change = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.Units(_ => { }), SmallMap.Units(all => all.Add(one)));

        Assert.Contains(choice, change.Text!);
    }

    [Fact]
    public void Two_destructables_with_one_number_share_one_variable()
    {
        var both = SmallMap.Doodads(all => all.AddRange([SmallMap.NewDestructable("LTlt", 1), SmallMap.NewDestructable("LTlt", 1)]));

        var change = SmallMap.Save(SmallMap.Script, MapDoodads.FileName, SmallMap.Doodads(_ => { }), both, SmallMap.Code("gg_dest_LTlt_0001"));

        Assert.Single(change.Text!.Split('\n'), line => line.Trim() == "gg_dest_LTlt_0001 = nil");
    }

    [Fact]
    public void A_destructable_whose_type_is_gone_loses_its_mark_with_its_trigger()
    {
        var gate = SmallMap.NewDestructable("B000", 1);
        gate.State = DoodadState.NonSolidInvisible;
        var file = SmallMap.Doodads(all => all.Add(gate));
        var script = SmallMap.Save(SmallMap.Script, MapDoodads.FileName, SmallMap.Doodads(_ => { }), file, SmallMap.Code("gg_dest_B000_0001")).Text!;
        Assert.Contains("gg_dest_B000_0001 = BlzCreate", script);

        var change = SmallMap.Save(script, MapDoodads.FileName, file, file, SmallMap.Code());

        Assert.DoesNotContain("BlzCreateDestructable", change.Text);
        Assert.Equal([false], SmallMap.Marks(change.Doodads ?? file));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("he-IL")]
    [InlineData("ar-SA")]
    [InlineData("fa-IR")]
    public void An_items_colour_is_read_the_same_in_every_region(string region)
    {
        static byte[] Things(params UnitData[] more) => SmallMap.Units(units => units.AddRange([SmallMap.NewUnit("ratf", 1, item: true), .. more]));
        string[] fields = ["ratf itco -1"];
        var script = SmallMap.Save(SmallMap.Script, MapUnits.FileName, SmallMap.File(MapUnits.FileName), Things(), fields: fields).Text!;
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(region);
            Assert.Empty(SmallMap.Save(script, MapUnits.FileName, Things(), Things(SmallMap.NewUnit("hfoo", 2)), fields: fields).Notes);
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    // Whether a map sorts its items into classes, a checkbox of World Editor's map options.
    private static void Sort(MapInfo info, bool classes) => info.MapFlags = classes
        ? info.MapFlags | MapFlags.UseItemClassificationSystem
        : info.MapFlags & ~MapFlags.UseItemClassificationSystem;

    // The script after a save that puts the first thing in one of the map's files.
    private static string PlaceFirst(string file)
    {
        var change = SmallMap.Save(SmallMap.Script, file, SmallMap.File(file), SmallMap.First(file));

        Assert.Empty(change.Notes);
        return change.Text!;
    }

    private static byte[] OldInfo(int editor) => SmallMap.Info(info =>
        (info.FormatVersion, info.ScriptLanguage, info.EditorVersion) = (MapInfoFormatVersion.v25, ScriptLanguage.Jass, (EditorVersion)editor));

    // A script as World Editors before 1.31 laid it out, with the parts that make things before the map's own.
    private static string OldScript(string globals, string own, string things, string calls) =>
        $"""
        globals
        {globals}endglobals

        {things}{(own.Length > 0 ? Banner("Custom Script Code") + own : "")}{Banner("Main Initialization")}function main takes nothing returns nothing
        {calls}    call InitBlizzard(  )
        endfunction

        """.ReplaceLineEndings("\r\n");

    private static string Banner(string title) =>
        $"//{new string('*', 75)}\r\n//*\r\n//*  {title}\r\n//*\r\n//{new string('*', 75)}\r\n\r\n";

    // The part that makes the units of player 1.
    private static string OldUnits(string made)
    {
        const string rule = "//===========================================================================\r\n";
        return Banner("Unit Creation") + rule
            + "function CreateUnitsForPlayer0 takes nothing returns nothing\r\n    local player p = Player(0)\r\n    local unit u\r\n"
            + "    local integer unitID\r\n    local trigger t\r\n    local real life\r\n\r\n" + made + "endfunction\r\n\r\n" + rule
            + "function CreatePlayerBuildings takes nothing returns nothing\r\nendfunction\r\n\r\n" + rule
            + "function CreatePlayerUnits takes nothing returns nothing\r\n    call CreateUnitsForPlayer0(  )\r\nendfunction\r\n\r\n" + rule
            + "function CreateAllUnits takes nothing returns nothing\r\n    call CreatePlayerBuildings(  )\r\n    call CreatePlayerUnits(  )\r\nendfunction\r\n\r\n";
    }
}
