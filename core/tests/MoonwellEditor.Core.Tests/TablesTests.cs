using MoonwellEditor.MapScript;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Core.Tests;

/// <summary>The map's item tables and random groups, what is placed from them, and what the script has of both.</summary>
public sealed class TablesTests
{
    [Fact]
    public async Task A_random_group_saved_before_it_has_a_line_is_in_the_script_with_what_is_picked_from_it()
    {
        using var map = await ScriptedMap.Open();
        await map.Tables(groups: [Group(0, 1)]);
        Assert.Equal("", await map.Save());
        Assert.Contains("gg_rg_000[0] = -1", map.Script);

        await map.Tables(groups: [Group(0, 1, new { percent = 50, ids = new[] { "hfoo" } })]);
        Assert.Equal("", await map.Save());
        await map.Set(await map.Place("uDNR", 24), new { random = Pick(0, 0) });
        await map.Place("Hpal", 24, 256);
        Assert.Equal("", await map.Save());

        Assert.Contains("gg_rg_000[0] = FourCC(\"hfoo\")", map.Script);
        Assert.Contains("unitID = gg_rg_000[0]", map.Script);
        Assert.Contains("FourCC(\"Hpal\")", map.Script);
    }

    [Fact]
    public async Task What_drops_from_an_item_table_drops_nothing_once_the_table_is_gone()
    {
        using var map = await ScriptedMap.Open();
        await map.Tables([Table(0), Table(1)]);
        var (one, other) = (await map.Place("hfoo", 24), await map.Place("hfoo", 24, 256));
        await map.Set(one, new { dropTable = 1 });
        await map.Set(other, new { dropTable = 0 });
        Assert.Equal("", await map.Save());

        await map.Tables([Table(0)]);

        Assert.Equal((-1, 0), (await DropTable(one), await DropTable(other)));
        Assert.Equal("", await map.Save());
        Assert.DoesNotContain("ItemTable000001_DropItems", map.Script);
        Assert.Contains("ItemTable000000_DropItems", map.Script);

        Assert.True((await map.Page.Ask("map.undo")).GetBoolean());
        Assert.Equal((1, 0), (await DropTable(one), await DropTable(other)));
        Assert.Equal("", await map.Save());
        Assert.Contains("ItemTable000001_DropItems", map.Script);

        async Task<int> DropTable(int number) => (await map.Properties(number)).GetProperty("dropTable").GetInt32();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task What_is_picked_from_a_group_is_picked_from_all_once_that_position_is_gone(bool withItsGroup)
    {
        using var map = await ScriptedMap.Open();
        var line = new { percent = 100, ids = new[] { "hfoo", "Hpal" } };
        await map.Tables(groups: [Group(0, 2, line)]);
        var creep = await map.Place("uDNR", 24);
        await map.Set(creep, new { random = Pick(0, 1) });
        Assert.Equal("", await map.Save());
        Assert.Contains("unitID = gg_rg_000[1]", map.Script);

        await map.Tables(groups: withItsGroup ? [] : [Group(0, 1, line)]);

        Assert.Equal("any", (await map.Properties(creep)).GetProperty("random").GetProperty("from").GetString());
        Assert.Equal("", await map.Save());
        Assert.Contains("unitID = ChooseRandomCreep(-1)", map.Script);
        Assert.DoesNotContain("gg_rg_000[1]", map.Script);
    }

    [Fact]
    public async Task What_is_picked_from_a_later_position_is_so_still_when_one_before_it_goes()
    {
        using var map = await ScriptedMap.Open();
        await map.Tables(groups: [Camp(["unit", "unit", "building"], "hfoo", "Hpal", "htow")]);
        var placed = new List<int>();
        foreach (var (type, position) in new[] { ("uDNR", 0), ("uDNR", 1), ("bDNR", 2) })
        {
            placed.Add(await map.Place(type, 24, 0, 512 * position));
            await map.Set(placed[^1], new { random = Pick(0, position) });
        }

        await map.Page.Ask("terrain.removePosition", new { group = 0, position = 0 });

        Assert.Equal(["any 0", "group 0", "group 1"], await Picks());
        Assert.Equal("", await map.Save());
        Assert.Contains("gg_rg_000[0] = FourCC(\"Hpal\")", map.Script);
        Assert.Contains("gg_rg_000[1] = FourCC(\"htow\")", map.Script);
        Assert.Equal("noType", await map.Page.Refused("terrain.removePosition", new { group = 0, position = 2 }));

        await map.Page.Ask("map.undo");
        Assert.Equal(["group 0", "group 1", "group 2"], await Picks());

        async Task<IReadOnlyList<string>> Picks()
        {
            var picks = new List<string>();
            foreach (var thing in placed)
            {
                picks.Add(await PickOf(map, thing));
            }

            return picks;
        }
    }

    // A copy names the position by the place that it had.
    [Fact]
    public async Task What_is_pasted_is_picked_from_its_position_wherever_that_is_now()
    {
        using var map = await ScriptedMap.Open();
        await map.Tables(groups: [Camp(["unit", "unit", "unit"], "hfoo", "Hpal", "hpea")]);
        var creep = await map.Place("uDNR", 24, 0, 512);
        await map.Set(creep, new { random = Pick(0, 1) });
        await map.Copy(creep);

        await map.Page.Ask("terrain.removePosition", new { group = 0, position = 0 });
        Assert.Equal("group 0", await PickOf(map, await map.Paste()));
        await map.Copy(creep);
        await map.Page.Ask("terrain.removePosition", new { group = 0, position = 0 });
        var pasted = await map.Paste();
        Assert.Equal("list 0", await PickOf(map, pasted));
        Assert.Contains("Hpal", (await map.Properties(pasted)).GetProperty("random").GetRawText());

        await map.Page.Ask("map.undo"); // the paste
        await map.Page.Ask("map.undo"); // the position
        Assert.Equal("group 0", await PickOf(map, await map.Paste()));
        await map.Page.Ask("map.undo");
        await map.Page.Ask("map.undo"); // the first paste
        await map.Page.Ask("map.undo"); // the first position
        Assert.Equal("group 1", await PickOf(map, await map.Paste()));
    }

    // The script would make an item from a unit's id, and there would be none in the game.
    [Fact]
    public async Task An_item_is_picked_from_a_position_for_items_and_a_unit_from_any_other()
    {
        using var map = await ScriptedMap.Open();
        await map.Tables(groups: [Camp(["unit", "item", "building"], "hfoo", "ratf", "htow")]);
        var (item, creep) = (await map.Place("iDNR", kind: "item"), await map.Place("uDNR", 24, 256));
        Task<string> Refused(int thing, int position) =>
            map.Page.Refused("terrain.setProperties", new { numbers = new[] { thing }, values = new { random = Pick(0, position) } });

        Assert.Equal(("noType", "noType", "noType"), (await Refused(item, 0), await Refused(item, 2), await Refused(creep, 1)));
        await map.Set(item, new { random = Pick(0, 1) });
        await map.Set(creep, new { random = Pick(0, 2) });
        await map.Set(creep, new { random = Pick(0, 0) });

        // The two that are picked from change what they hold.
        await map.Tables(groups: [Camp(["item", "unit", "building"], "ratf", "hfoo", "htow")]);

        Assert.Equal(("any 0", "any 0"), (await PickOf(map, item), await PickOf(map, creep)));
    }

    [Fact]
    public async Task The_same_tables_again_are_no_edit()
    {
        using var map = await ScriptedMap.Open();
        await map.Tables([Table(0)], [Group(0, 1)]);
        await map.Tables([Table(0)], [Group(0, 1)]);

        await map.Page.Ask("map.undo");

        Assert.Empty((await map.Page.Ask("terrain.tables")).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Nothing_is_picked_from_what_the_map_does_not_have()
    {
        using var map = await ScriptedMap.Open();
        await map.Tables([Table(0)], [Group(0, 1)]);
        var creep = await map.Place("uDNR", 24);
        var before = (await map.Properties(creep)).GetRawText();
        Task<string> Refused(object values) => map.Page.Refused("terrain.setProperties", new { numbers = new[] { creep }, values });

        Assert.Equal("noType", await Refused(new { dropTable = 1 }));
        Assert.Equal("noType", await Refused(new { random = Pick(1, 0) }));
        Assert.Equal("noType", await Refused(new { random = Pick(0, 1) }));
        Assert.Equal("noType", await Refused(new { random = Pick(0, -1) }));

        Assert.Equal(before, (await map.Properties(creep)).GetRawText());
    }

    // The other map has no such tables, or has others by their numbers.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task What_is_pasted_into_another_map_has_what_its_tables_held_as_its_own(bool hasOthers)
    {
        using var map = await ScriptedMap.Open();
        await map.Tables(
            [Table(0)],
            [Group(0, 2, new { percent = 60, ids = new[] { "hfoo", "Hpal" } }, new { percent = 40, ids = new[] { "hfoo", "" } })]);
        var creep = await map.Place("uDNR", 24);
        await map.Set(creep, new { dropTable = 0, random = Pick(0, 1) });
        await map.Copy(creep);
        await map.Reopen(); // without all that
        if (hasOthers)
        {
            await map.Tables([Table(0, "phea")], [Group(0, 2, new { percent = 100, ids = new[] { "hfoo", "hfoo" } })]);
        }

        var pasted = await map.Properties(await map.Paste());

        Assert.Equal(-1, pasted.GetProperty("dropTable").GetInt32());
        Assert.Equal("""[{"items":[{"id":"ratf","percent":100}]}]""", pasted.GetProperty("drops").GetRawText());
        Assert.Equal("list", pasted.GetProperty("random").GetProperty("from").GetString());
        Assert.Equal("""[{"id":"Hpal","percent":60}]""", pasted.GetProperty("random").GetProperty("list").GetRawText());
        Assert.Equal("", await map.Save());
        Assert.Contains("RandomDistAddItem(FourCC(\"Hpal\"), 60)", map.Script);
        Assert.Contains("RandomDistAddItem(FourCC(\"ratf\"), 100)", map.Script);
        Assert.Contains("CreateNeutralHostile()", map.Script);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task What_is_pasted_uses_the_tables_of_its_own_map_and_of_one_that_has_the_very_same(bool another)
    {
        using var map = await ScriptedMap.Open();
        var line = new { percent = 100, ids = new[] { "hfoo" } };
        await map.Tables([Table(0), Table(1)], [Group(0, 1, line)]);
        var creep = await map.Place("uDNR", 24);
        await map.Set(creep, new { dropTable = 1, random = Pick(0, 0) });
        await map.Copy(creep);
        if (another)
        {
            await map.Save();
            await map.Reopen();
        }

        // In its own map it goes on using them after they are changed.
        await map.Tables(another ? [Table(1)] : [Table(1, "phea")], [Group(0, 1, another ? [line] : [line, line])]);

        var pasted = await map.Properties(await map.Paste());

        Assert.Equal(1, pasted.GetProperty("dropTable").GetInt32());
        Assert.Equal("group", pasted.GetProperty("random").GetProperty("from").GetString());
        Assert.Equal("", await map.Save());
    }

    // One that drops something is made by the script, and any other by the game.
    [Fact]
    public async Task A_destructable_drops_the_same_in_another_map()
    {
        using var map = await ScriptedMap.Open();
        await map.Tables([Table(0)]);
        var tree = await map.Place("LTlt", kind: "destructable");
        await map.Set(tree, new { dropTable = 0 });
        await map.Copy(tree);
        await map.Reopen();

        await map.Paste();

        Assert.Equal("", await map.Save());
        Assert.Contains("CreateDestructable", map.Script);
        Assert.Contains("RandomDistAddItem(FourCC(\"ratf\"), 100)", map.Script);
    }

    // The game always makes a doodad itself, unless the map's file marks it as the script's.
    [Fact]
    public async Task A_doodad_is_not_given_what_the_tree_it_is_selected_with_drops()
    {
        using var map = await ScriptedMap.Open();
        var tree = await map.Place("LTlt", x: 128, y: 128, kind: "destructable");
        var doodad = await map.Place("ZPlp", x: 128, y: 128, kind: "doodad");
        var drops = new[] { new { items = new[] { new { id = "ratf", percent = 100 } } } };

        await map.Page.Ask("terrain.setProperties", new { numbers = new[] { tree, doodad }, values = new { drops } });

        Assert.Equal("", await map.Save());
        using var reader = new BinaryReader(new MemoryStream(map.OnDisk.Read(MapDoodads.FileName)!));
        var scripts = reader.ReadMapDoodads().Doodads.Where(ScriptMade.Is);
        Assert.Equal("LTlt", Assert.Single(scripts).TypeId.ToRawcode());
        Assert.Contains("FourCC(\"LTlt\")", map.Script);
        Assert.DoesNotContain("ZPlp", map.Script);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2, 2)]
    public async Task Each_table_and_each_group_has_a_number_of_its_own(params int[] numbers)
    {
        using var map = await ScriptedMap.Open();
        Task<string> Refused(object items, object groups) => map.Page.Refused("terrain.setTables", new { items, groups });

        Assert.Equal("noType", await Refused(numbers.Select(Table), Array.Empty<object>()));
        Assert.Equal("noType", await Refused(Array.Empty<object>(), numbers.Select(number => Group(number, 1))));
    }

    // A protector puts four letters in the place of the regions' number, and ends the info after the forces.
    [Fact]
    public async Task A_region_made_in_a_protected_map_is_saved()
    {
        using var map = TempMap.Of("small-terrain");
        File.WriteAllBytes(Path.Combine(map.Folder, "war3map.w3r"), [5, 0, 0, 0, .. "FUCK"u8]);
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });

        await page.Ask("terrain.setRegion", new { left = -256, bottom = -256, right = 256, top = 256, name = "Mine" });

        Assert.True((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
        Assert.Contains("war3map.w3r", (await page.Ask("map.save")).GetProperty("written").EnumerateArray().Select(name => name.GetString()));
        await page.Ask("map.open", new { path = map.Map });
        var region = Assert.Single((await page.Ask("terrain.scene", new { mode = "sd" })).GetProperty("regions").EnumerateArray());
        Assert.Equal("Mine", region.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Tables_are_refused_where_a_protected_maps_info_has_no_room_for_them()
    {
        using var map = TempMap.Of("small-terrain");
        var info = Path.Combine(map.Folder, "war3map.w3i");
        File.WriteAllBytes(info, [.. File.ReadAllBytes(info)[..^16], 0xFF]); // without its four empty lists
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });

        Assert.Equal("terrainFile", await page.Refused("terrain.setTables", new { items = new[] { Table(0) }, groups = Array.Empty<object>() }));
        Assert.Equal("terrainFile", await page.Refused("terrain.setTables", new { items = Array.Empty<object>(), groups = new[] { Group(0, 1) } }));
        Assert.False((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
    }

    private static object Table(int number) => Table(number, "ratf");

    private static object Table(int number, string id) =>
        new { number, name = $"Table {number}", sets = new[] { new { items = new[] { new { id, percent = 100 } } } } };

    private static object Group(int number, int positions, params object[] lines) =>
        new { number, name = $"Group {number}", positions = Enumerable.Repeat("unit", positions), lines };

    // A group with one line, which has one type for each of its positions.
    private static object Camp(string[] positions, params string[] ids) =>
        new { number = 0, name = "Camp", positions, lines = new[] { new { percent = 100, ids } } };

    // What a thing is picked from, and the position of a group.
    private static async Task<string> PickOf(ScriptedMap map, int thing)
    {
        var random = (await map.Properties(thing)).GetProperty("random");
        return $"{random.GetProperty("from")} {random.GetProperty("position")}";
    }

    private static object Pick(int group, int position) =>
        new { from = "group", level = -1, @class = 8, group, position, list = Array.Empty<object>() };
}
