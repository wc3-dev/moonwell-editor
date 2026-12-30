using System.Text;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;

namespace MoonwellEditor.Core.Tests;

/// <summary>Where the script lets a waygate lead when regions come and go.</summary>
public sealed class WaygateTests
{
    [Fact]
    public async Task A_waygate_whose_region_is_removed_leads_nowhere()
    {
        using var map = await ScriptedMap.Open();
        var there = await Region(map, "There", 0);
        var gate = await Gate(map);
        Assert.Equal("", await map.Save());
        Assert.Contains("WaygateSetDestination(u, GetRectCenterX(gg_rct_There)", map.Script);

        await map.Page.Ask("terrain.removeMarks", new { regions = new[] { there }, cameras = Array.Empty<int>() });
        await Region(map, "Shop", 1024);

        Assert.Equal(-1, await LeadsTo(map, gate));
        Assert.Equal("", await map.Save());
        Assert.DoesNotContain("WaygateSetDestination", map.Script);

        await map.Page.Ask("map.undo");
        await map.Page.Ask("map.undo");
        Assert.Equal(0, await LeadsTo(map, gate));
    }

    // In both, the other map's first region has the number of the one that the waygate leads to.
    [Theory]
    [InlineData("Shop", 0, -1)]
    [InlineData("There", 1024, -1)]
    [InlineData("There", 0, 0)]
    public async Task A_waygate_pasted_into_another_map_leads_to_no_other_region_of_that_number(string name, int at, int leadsTo)
    {
        using var map = await ScriptedMap.Open();
        await Region(map, "There", 0);
        await map.Copy(await Gate(map));
        await map.Reopen(); // without all that
        await Region(map, name, at);

        var pasted = await map.Paste();

        Assert.Equal(leadsTo, await LeadsTo(map, pasted));
    }

    [Fact]
    public async Task A_waygate_pasted_into_its_own_map_leads_to_the_region_wherever_that_is_now()
    {
        using var map = await ScriptedMap.Open();
        var there = await Region(map, "There", 0);
        await map.Copy(await Gate(map));
        await map.Page.Ask("terrain.setRegion", new { number = there, left = 512, bottom = 512, right = 640, top = 640, name = "Here" });

        Assert.Equal(0, await LeadsTo(map, await map.Paste()));

        await map.Page.Ask("terrain.removeMarks", new { regions = new[] { there }, cameras = Array.Empty<int>() });
        Assert.Equal(-1, await LeadsTo(map, await map.Paste()));
    }

    // A unit of an old map can have a region without being a waygate: the file keeps it.
    [Fact]
    public async Task A_unit_that_is_no_waygate_leads_nowhere()
    {
        using var map = await ScriptedMap.Open();
        await Region(map, "There", 0);
        var footman = await map.Place("hfoo", y: 512);

        await map.Set(footman, new { waygate = 0 });

        Assert.Equal(-1, await LeadsTo(map, footman));
        Assert.DoesNotContain("waygate", await map.Has(footman));
        Assert.Equal("", await map.Save());
        Assert.DoesNotContain("WaygateSetDestination", map.Script);

        await MakeGate(map);
        Assert.Contains("waygate", await map.Has(footman));
    }

    // As this editor saved one until 2026-12-25.
    [Fact]
    public async Task A_new_region_does_not_get_the_number_of_a_region_that_a_waygate_still_names()
    {
        using var map = await ScriptedMap.Open();
        await Region(map, "There", 0);
        var gate = await Gate(map);
        Assert.Equal("", await map.Save());
        using var none = new MemoryStream();
        using (var writer = new BinaryWriter(none, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(new MapRegions(MapRegionsFormatVersion.v5));
        }

        map.OnDisk.Write([(MapRegions.FileName, none.ToArray())]);
        await map.Reopen();

        await Region(map, "Shop", 1024);
        await map.Save();

        using var reader = new BinaryReader(new MemoryStream(map.OnDisk.Read(MapRegions.FileName)!));
        Assert.Equal(1, Assert.Single(reader.ReadMapRegions().Regions).CreationNumber);
        Assert.Equal(0, await LeadsTo(map, gate));
        Assert.DoesNotContain("GetRectCenterX(gg_rct_Shop)", map.Script);
    }

    // A footman that has the waygate ability, and leads to the map's first region.
    private static async Task<int> Gate(ScriptedMap map)
    {
        await MakeGate(map);
        var gate = await map.Place("hfoo", y: 512);
        await map.Set(gate, new { waygate = 0 });
        return gate;
    }

    private static Task MakeGate(ScriptedMap map) => map.Page.Ask(
        "objects.set", new { kind = "unit", id = "hfoo", values = new[] { new { field = "uabi", level = 0, value = "Awrp" } } });

    private static async Task<int> LeadsTo(ScriptedMap map, int gate) => (await map.Properties(gate)).GetProperty("waygate").GetInt32();

    private static async Task<int> Region(ScriptedMap map, string name, int at) => (await map.Page.Ask(
        "terrain.setRegion", new { left = at, bottom = at, right = at + 128, top = at + 128, name })).GetInt32();
}
