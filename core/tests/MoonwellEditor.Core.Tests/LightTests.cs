using Moonwell.MapFiles;

namespace MoonwellEditor.Core.Tests;

/// <summary>A map's own lights through the messages of a page, down to its script.</summary>
public sealed class LightTests
{
    private const string StockUnits = @"Environment\\DNC\\DNCLordaeron\\DNCLordaeronUnit\\DNCLordaeronUnit.mdl";

    // The terrain's light of the fixture we-lights.
    private const string Light = "079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl";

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

    [Fact]
    public async Task What_was_changed_on_a_light_is_there_when_it_is_turned_on_another_day()
    {
        using var files = TempMap.Of("we-lights");
        using (var page = new Page())
        {
            await page.Core.Start();
            await page.Ask("map.open", new { path = files.Map });
            await page.Ask("light.setPoint", new { kind = "terrain", lamp = 0, quality = "color", point = 0, value = new[] { 1, 0, 0 } });
            await page.Ask("light.turn", new { kind = "terrain", on = false, mode = "sd" });
            await page.Ask("map.save");
        }

        using var other = new Page();
        await other.Core.Start();
        await other.Ask("map.open", new { path = files.Map });
        await other.Ask("light.turn", new { kind = "terrain", on = true, mode = "sd" });
        var light = (await other.Ask("light.lights", new { mode = "sd" })).GetProperty("terrain");
        var first = light.GetProperty("lamps")[0].GetProperty("values")[0].GetProperty("points")[0].GetProperty("value");
        Assert.Equal("[1,0,0]", first.GetRawText());
    }

    [Fact]
    public async Task A_new_light_that_is_turned_off_is_still_a_change()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await page.Ask("light.turn", new { kind = "terrain", on = false, mode = "sd" });
        Assert.True((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
    }

    [Fact]
    public async Task A_light_that_another_program_changed_is_not_written_over()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl") });
        await page.Ask("map.save");
        var file = Assert.Single(Directory.GetFiles(files.Folder, "*.mdl"));
        File.WriteAllBytes(file, Fixtures.Bytes("we-lights/classic.mdl"));

        await page.Ask("light.setPoint", new { kind = "terrain", lamp = 0, quality = "color", point = 0, value = new[] { 1, 0, 0 } });
        Assert.Equal("changedOnDisk", await page.Refused("map.save"));
    }

    [Fact]
    public async Task A_light_with_a_number_missing_is_not_taken()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var light = Path.Combine(files.Root, "light.mdl");
        var good = File.ReadAllText(Fixtures.PathOf("we-lights/079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl"));
        File.WriteAllText(light, good.Replace("static ShadowIntensity 0.12,", "static ShadowIntensity ,"));

        Assert.Equal("notALight", await page.Refused("light.import", new { kind = "terrain", path = light }));
    }

    [Fact]
    public async Task A_light_that_was_off_has_the_file_that_took_its_place()
    {
        using var files = TempMap.Of("we-lights");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.turn", new { kind = "terrain", on = false, mode = "sd" });
        await page.Ask("imports.add", new { files = new[] { new { path = Light, source = Fixtures.PathOf("we-lights/classic.mdl") } }, replace = true });
        await page.Ask("light.turn", new { kind = "terrain", on = true, mode = "sd" });
        await page.Ask("map.save");
        Assert.Equal(Fixtures.Bytes("we-lights/classic.mdl"), File.ReadAllBytes(Path.Combine(files.Folder, Light)));
    }

    [Fact]
    public async Task A_light_that_is_off_is_named_by_the_path_its_file_has()
    {
        using var files = TempMap.Of("we-lights");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.turn", new { kind = "terrain", on = false, mode = "sd" });
        await page.Ask("imports.move", new { files = new[] { new { path = Light, name = "sun.mdl" } } });
        await page.Ask("map.save");
        var named = LightFile.Read(File.ReadAllBytes(Path.Combine(files.Folder, "war3map.w3l"))).TerrainModelPath;
        Assert.Equal("sun.mdl", named);
    }

    [Fact]
    public async Task The_file_of_a_light_from_before_its_changes_brings_it_back()
    {
        using var files = TempMap.Of("we-lights");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.setPoint", new { kind = "terrain", lamp = 0, quality = "color", point = 0, value = new[] { 1, 0, 0 } });
        await page.Ask("imports.add", new { files = new[] { new { path = Light, source = Fixtures.PathOf("we-lights/" + Light) } }, replace = true });
        await page.Ask("map.save");
        Assert.Equal(Fixtures.Bytes("we-lights/" + Light), File.ReadAllBytes(Path.Combine(files.Folder, Light)));
    }

    [Fact]
    public async Task The_only_point_of_a_value_stays_as_the_first_of_several_does()
    {
        using var files = TempMap.Of("we-lights");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var refused = await page.Refused("light.removePoint", new { kind = "terrain", lamp = 0, quality = "shadowIntensity", point = 0 });
        Assert.Equal("firstPoint", refused);
    }

    [Fact]
    public async Task A_file_at_the_path_of_the_tilesets_light_counts_as_another_light()
    {
        const string Stock = @"Environment\DNC\DNCLordaeron\DNCLordaeronTerrain\DNCLordaeronTerrain.mdl";
        using var files = TempMap.Of("small-terrain");
        var data = Path.Combine(files.Root, "WorldEditData.txt");
        File.WriteAllText(data, $"[TerrainLights]\nL=\"{Stock}\"\n");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        Task Import(string path, string source) => page.Ask("imports.add", new { files = new[] { new { path, source } } });
        async Task<string> Color() =>
            (await page.Ask("terrain.lights", new { mode = "sd", hour = 12 })).GetProperty("terrain").GetProperty("color").GetRawText();
        async Task<int> Version() =>
            (await page.Ask("map.current")).GetProperty("state").GetProperty("parts").GetProperty("light").GetProperty("version").GetInt32();
        await Import(@"UI\WorldEditData.txt", data);
        var (color, version) = (await Color(), await Version());

        await Import(Stock, Fixtures.PathOf("we-lights/079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl"));

        Assert.NotEqual(color, await Color());
        Assert.NotEqual(version, await Version());
    }

    [Fact]
    public async Task A_new_light_that_is_undone_leaves_no_model_in_the_map()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await page.Ask("map.save");
        var file = Path.GetFileName(Assert.Single(Directory.GetFiles(files.Folder, "*.mdl")));
        Assert.Contains(file, await Files());

        await page.Ask("map.undo");
        await page.Ask("map.save");

        Assert.Empty(Directory.GetFiles(files.Folder, "*.mdl"));
        Assert.Empty(await Files());
        await page.Ask("map.redo");
        await page.Ask("map.save");
        Assert.Equal([file], await Files());

        async Task<IReadOnlyList<string>> Files() =>
        [
            .. (await page.Ask("imports.list")).GetProperty("files").EnumerateArray()
                .Select(each => each.GetProperty("path").GetString()!).Where(path => path.EndsWith(".mdl", StringComparison.Ordinal)),
        ];
    }

    // In both, a save between has another path among its changes than the light had at first.
    [Theory]
    [InlineData("imports.move")]
    [InlineData("imports.remove")]
    public async Task A_new_light_that_is_undone_leaves_no_model_after_its_file_was_moved_or_removed(string command)
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await page.Ask("map.save");
        var file = Path.GetFileName(Assert.Single(Directory.GetFiles(files.Folder, "*.mdl")));
        await page.Ask(command, command == "imports.move" ? new { files = new[] { new { path = file, name = "sun.mdl" } } } : new { paths = new[] { file } });
        await page.Ask("map.save");
        var saved = Directory.GetFiles(files.Folder, "*.mdl").Select(Path.GetFileName);

        await page.Ask("map.undo");
        await page.Ask("map.undo");
        await page.Ask("map.save");

        Assert.Empty(Directory.GetFiles(files.Folder, "*.mdl"));
        Assert.Empty(await Models());

        // And all of it again.
        await page.Ask("map.redo");
        await page.Ask("map.redo");
        await page.Ask("map.save");
        Assert.Equal(saved, Directory.GetFiles(files.Folder, "*.mdl").Select(Path.GetFileName));
        Assert.Equal(saved, await Models());
        Assert.All(saved, name => Assert.Equal(Fixtures.Bytes("we-lights/classic.mdl"), File.ReadAllBytes(Path.Combine(files.Folder, name!))));

        async Task<IReadOnlyList<string>> Models() =>
        [
            .. (await page.Ask("imports.list")).GetProperty("files").EnumerateArray()
                .Select(each => each.GetProperty("path").GetString()!).Where(path => path.EndsWith(".mdl", StringComparison.Ordinal)),
        ];
    }

    [Fact]
    public async Task What_the_user_puts_where_a_light_was_stays()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await page.Ask("map.save");
        var file = Path.GetFileName(Assert.Single(Directory.GetFiles(files.Folder, "*.mdl")));
        await page.Ask("imports.remove", new { paths = new[] { file } });
        await page.Ask("map.save");

        await page.Ask("imports.add", new { files = new[] { new { path = file, source = Fixtures.PathOf("we-lights/" + Light) } } });
        await page.Ask("light.import", new { kind = "units", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await page.Ask("map.save");

        Assert.Equal(Fixtures.Bytes("we-lights/" + Light), File.ReadAllBytes(Path.Combine(files.Folder, file)));
    }

    // The script goes by the info too, so the scene and the light that is turned on have to.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_light_that_is_turned_on_changes_nothing_whatever_tileset_the_ground_has(bool info)
    {
        using var files = TempMap.Of("small-terrain");
        var ground = Path.Combine(files.Folder, "war3map.w3e");
        var bytes = File.ReadAllBytes(ground);
        bytes[8] = (byte)'A';
        File.WriteAllBytes(ground, bytes);
        if (!info)
        {
            File.WriteAllBytes(Path.Combine(files.Folder, "war3map.w3i"), [1, 2, 3]);
        }

        Directory.CreateDirectory(Path.Combine(files.Folder, "UI"));
        File.WriteAllText(Path.Combine(files.Folder, "UI", "WorldEditData.txt"), "[TerrainLights]\nL=\"l.mdl\"\nA=\"a.mdl\"\n");
        File.Copy(Fixtures.PathOf("we-lights/classic.mdl"), Path.Combine(files.Folder, "l.mdl"));
        File.Copy(Fixtures.PathOf("we-lights/" + Light), Path.Combine(files.Folder, "a.mdl"));
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        async Task<string> Lit() => (await page.Ask("terrain.lights", new { mode = "sd", hour = 3 })).GetProperty("terrain").GetRawText();
        var before = await Lit();

        await page.Ask("light.turn", new { kind = "terrain", on = true, mode = "sd" });
        await page.Ask("map.save");

        Assert.Equal(before, await Lit());
        var name = LightFile.Read(File.ReadAllBytes(Path.Combine(files.Folder, "war3map.w3l"))).TerrainModelPath;
        Assert.Equal(info, File.ReadAllText(Path.Combine(files.Folder, name)).Contains("static AmbIntensity 0.2,", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_export_from_the_files_has_a_light_as_it_is_now()
    {
        using var files = TempMap.Of("we-lights");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.setPoint", new { kind = "terrain", lamp = 0, quality = "color", point = 0, value = new[] { 1, 0, 0 } });
        var (file, light) = (Path.Combine(files.Root, "file.mdl"), Path.Combine(files.Root, "light.mdl"));

        await page.Ask("imports.export", new { paths = new[] { Light }, file });
        await page.Ask("light.export", new { kind = "terrain", mode = "sd", path = light });

        Assert.Equal(File.ReadAllBytes(light), File.ReadAllBytes(file));
    }

    [Fact]
    public async Task A_light_that_cannot_be_read_leaves_the_map_in_the_usual_one()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await page.Ask("map.save");
        var file = Assert.Single(Directory.GetFiles(files.Folder, "*.mdl"));
        File.WriteAllText(file, File.ReadAllText(file).Replace("static AmbIntensity 0.2,", "static AmbIntensity ,"));
        await page.Ask("map.open", new { path = files.Map });

        var light = (await page.Ask("light.lights", new { mode = "sd" })).GetProperty("terrain");

        Assert.Contains("no light that can be read", light.GetProperty("problem").GetString());
        await page.Ask("terrain.scene", new { mode = "sd" });
        await page.Ask("light.turn", new { kind = "terrain", on = false, mode = "sd" });
    }

    private static string LineOf(string script) =>
        script.Split('\n').Single(line => line.Contains("SetDayNightModels", StringComparison.Ordinal));
}
