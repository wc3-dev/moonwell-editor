using System.Text;
using MoonwellEditor.MapScript;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Core.Tests;

/// <summary>
/// Doodads that are selected with a tree which is given items to drop. The game makes a doodad itself, unless the map's file
/// says that the script does.
/// </summary>
public sealed class DoodadDropsTests
{
    [Fact]
    public async Task Of_a_tree_and_a_doodad_the_tree_drops_the_items_and_the_doodad_stays_the_games()
    {
        using var map = await ScriptedMap.Open();
        var (tree, doodad) = (await Place(map, "destructable", "LTlt"), await Place(map, "doodad", "ZPlp"));

        await Drop(map, tree, doodad);

        Assert.Equal("", await map.Save());
        Assert.Equal(["LTlt"], MadeByTheScript(map));
        Assert.DoesNotContain("ZPlp", map.Script);
    }

    [Fact]
    public async Task A_doodad_that_an_earlier_version_gave_items_to_drop_leaves_the_script_with_the_next_save()
    {
        using var map = await ScriptedMap.Open();
        await Drop(map, await Place(map, "destructable", "LTlt"), await Place(map, "destructable", "LTlt"));
        Assert.Equal("", await map.Save());
        var script = Encoding.UTF8.GetBytes(WithDoodad(map.Script));
        map.OnDisk.Write([(MapDoodads.FileName, WithDoodad(map)), ("war3map.lua", script)]);
        await map.Reopen();
        Assert.Equal(["ZPlp", "LTlt"], MadeByTheScript(map));
        await map.Page.Ask("terrain.scene", new { mode = "sd" });

        var life = new[] { new { field = "uhpm", level = 0, value = "500" } };
        await map.Page.Ask("objects.set", new { kind = "unit", id = "hfoo", values = life });

        Assert.Equal("", await map.Save());
        Assert.Equal(["LTlt"], MadeByTheScript(map));
        Assert.Contains("FourCC(\"LTlt\")", map.Script);
        Assert.DoesNotContain("ZPlp", map.Script);
        Assert.Single(map.Script.Split("_DropItems()").Skip(1));
    }

    private static async Task<int> Place(ScriptedMap map, string kind, string typeId)
    {
        var spots = new[] { new { x = 0, y = 0 } };
        return (await map.Page.Ask("terrain.place", new { kind, typeId, owner = 0, spots }))[0].GetInt32();
    }

    private static Task Drop(ScriptedMap map, params int[] numbers)
    {
        var drops = new[] { new { items = new[] { new { id = "ratf", percent = 100 } } } };
        return map.Page.Ask("terrain.setProperties", new { numbers, values = new { drops } });
    }

    private static IEnumerable<string> MadeByTheScript(ScriptedMap map) =>
        Doodads(map).Doodads.Where(ScriptMade.Is).Select(each => each.TypeId.ToRawcode());

    private static MapDoodads Doodads(ScriptedMap map)
    {
        using var reader = new BinaryReader(new MemoryStream(map.OnDisk.Read(MapDoodads.FileName)!));
        return reader.ReadMapDoodads();
    }

    // The file and the script with a doodad in the place of the first tree, as the earlier version wrote both. Of two trees, the
    // script makes the first one last.
    private static byte[] WithDoodad(ScriptedMap map)
    {
        var file = Doodads(map);
        file.Doodads[0].TypeId = file.Doodads[0].SkinId = "ZPlp".FromRawcode();
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes))
        {
            writer.Write(file);
        }

        return bytes.ToArray();
    }

    private static string WithDoodad(string script)
    {
        var last = script.LastIndexOf('\n', script.LastIndexOf("LTlt", StringComparison.Ordinal));
        return script[..last] + script[last..].Replace("LTlt", "ZPlp", StringComparison.Ordinal);
    }
}
