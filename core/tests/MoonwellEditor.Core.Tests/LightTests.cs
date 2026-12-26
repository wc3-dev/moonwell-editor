using Moonwell.MapFiles;

namespace MoonwellEditor.Core.Tests;

/// <summary>A map's own lights through the messages of a page, down to its script.</summary>
public sealed class LightTests
{
    private const string StockUnits = @"Environment\\DNC\\DNCLordaeron\\DNCLordaeronUnit\\DNCLordaeronUnit.mdl";

    [Fact]
    public async Task The_script_names_a_light_of_the_maps_own_while_it_has_one()
    {
        using var map = await ScriptedMap.Open();
        var before = map.Script;
        Assert.Contains(StockUnits, LineOf(before));

        await map.Page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        Assert.Equal("", await map.Save());

        var file = LightFile.Read(map.OnDisk.Read(LightFile.FileName)!);
        Assert.True(file is { TerrainCustomLightOn: true, UnitCustomLightOn: false });
        Assert.Equal(Fixtures.Bytes("we-lights/classic.mdl"), map.OnDisk.Read(file.TerrainModelPath));
        Assert.Contains($"SetDayNightModels(\"{file.TerrainModelPath}\", \"{StockUnits}\")", LineOf(map.Script));

        await map.Page.Ask("light.turn", new { kind = "terrain", on = false, mode = "sd" });
        Assert.Equal("", await map.Save());
        Assert.Equal(before, map.Script);

        await map.Page.Ask("map.undo");
        Assert.Equal("", await map.Save());
        Assert.Contains(file.TerrainModelPath, LineOf(map.Script));
    }

    [Fact]
    public async Task The_scene_and_the_lights_at_an_hour_are_the_maps_own()
    {
        using var map = await ScriptedMap.Open();
        var before = (await map.Page.Ask("terrain.scene", new { mode = "sd" })).GetProperty("lights").GetProperty("units");
        await map.Page.Ask("light.import", new { kind = "units", path = Fixtures.PathOf("we-lights/exported.mdx") });

        var noon = (await map.Page.Ask("terrain.scene", new { mode = "sd" })).GetProperty("lights").GetProperty("units");
        var same = (await map.Page.Ask("terrain.lights", new { mode = "sd", hour = 12 })).GetProperty("units");
        var night = (await map.Page.Ask("terrain.lights", new { mode = "sd", hour = 0 })).GetProperty("units");

        Assert.NotEqual(before.GetRawText(), noon.GetRawText());
        Assert.Equal(noon.GetRawText(), same.GetRawText());
        Assert.NotEqual(noon.GetProperty("color").GetRawText(), night.GetProperty("color").GetRawText());
    }

    [Fact]
    public async Task What_is_refused_has_its_code()
    {
        using var map = await ScriptedMap.Open();

        Assert.Equal("off", await map.Page.Refused("light.addPoint", new { kind = "terrain", lamp = 0, quality = "color", hour = 3 }));
        Assert.Equal("noDialogs", await map.Page.Refused("light.import", new { kind = "terrain" }));
        Assert.Equal("notALight", await map.Page.Refused("light.import", new { kind = "terrain", path = "nowhere.mdl" }));
        Assert.Equal("noStock", await map.Page.Refused("light.start", new { kind = "terrain", tileset = "?", mode = "sd" }));
        Assert.False((await map.Page.Ask("light.lights", new { mode = "sd" })).GetProperty("terrain").GetProperty("own").GetBoolean());
    }

    private static string LineOf(string script) =>
        script.Split('\n').Single(line => line.Contains("SetDayNightModels", StringComparison.Ordinal));
}
