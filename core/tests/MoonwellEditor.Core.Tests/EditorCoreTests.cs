using System.Text;
using System.Text.Json;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Core.Tests;

/// <summary>The path of an edit through all the modules, by the messages a page sends.</summary>
public sealed class EditorCoreTests
{
    [Fact]
    public async Task Open_change_a_field_undo_redo_save()
    {
        using var files = TempMap.Of("we-3.0");
        using var page = new Page();
        await page.Core.Start();
        Assert.Equal("noMap", await page.Refused("objects.tree", new { kind = "unit" }));
        Assert.Equal(JsonValueKind.Null, (await page.Ask("map.current")).ValueKind);

        var opened = await page.Ask("map.open", new { path = files.Map });
        Assert.Equal("map", opened.GetProperty("name").GetString());
        Assert.Equal(files.Map, opened.GetProperty("path").GetString());
        Assert.False(opened.GetProperty("archive").GetBoolean());
        Assert.Equal(0, opened.GetProperty("problems").GetArrayLength());
        var state = Assert.Single(page.Heard("map.changed"));
        Assert.False(state.GetProperty("dirty").GetBoolean());
        var version = Objects(state).Version;

        var tree = await page.Ask("objects.tree", new { kind = "unit" });
        var custom = tree[0];
        Assert.Equal(("h000", "hpea"), (Text(custom, "id"), Text(custom, "baseId")));
        Assert.Equal("Custom", custom.GetProperty("path")[0].GetString());
        Assert.Contains(tree.EnumerateArray(), entry => Text(entry, "id") == "hfoo");

        var footman = await page.Ask("objects.object", new { kind = "unit", id = "hfoo" });
        Assert.Equal("unit", Text(footman, "kind"));
        var life = Text(Field(footman, "uhpm"), "value");
        Assert.Equal("int", Text(Field(footman, "uhpm"), "type"));

        await page.Ask("objects.set", Life("500"));
        footman = await page.Ask("objects.object", new { kind = "unit", id = "hfoo" });
        Assert.Equal("500", Text(Field(footman, "uhpm"), "value"));
        Assert.True(Field(footman, "uhpm").GetProperty("changed").GetBoolean());
        state = Assert.Single(page.Heard("map.changed"));
        Assert.True(state.GetProperty("dirty").GetBoolean());
        Assert.True(page.Core.Dirty);
        Assert.Equal(1, Objects(state).Changes);
        Assert.True(Objects(state).Version > version);

        Assert.True((await page.Ask("map.undo")).GetBoolean());
        Assert.False(page.Core.Dirty);
        Assert.False((await page.Ask("map.undo")).GetBoolean());
        footman = await page.Ask("objects.object", new { kind = "unit", id = "hfoo" });
        Assert.Equal(life, Text(Field(footman, "uhpm"), "value"));
        Assert.True((await page.Ask("map.redo")).GetBoolean());
        Assert.True(page.Core.Dirty);

        var report = await page.Ask("map.save");
        Assert.Equal("war3map.w3u", Assert.Single(report.GetProperty("written").EnumerateArray()).GetString());
        Assert.StartsWith(files.Map + ".backup", Text(report, "backup"));
        Assert.False(page.Core.Dirty);

        // A page loaded again shows the open map with where it stands.
        await page.Ask("objects.set", Life("600"));
        var current = await page.Ask("map.current");
        Assert.Equal(files.Map, Text(current.GetProperty("map"), "path"));
        Assert.True(current.GetProperty("state").GetProperty("dirty").GetBoolean());

        // Reading it again drops the edit that was not saved, once the page says to, and keeps the saved one.
        Assert.Equal("unsaved", await page.Refused("map.reload"));
        await page.Ask("map.reload", new { discard = true });
        Assert.False(page.Core.Dirty);
        footman = await page.Ask("objects.object", new { kind = "unit", id = "hfoo" });
        Assert.Equal("500", Text(Field(footman, "uhpm"), "value"));
    }

    [Fact]
    public async Task A_refused_message_says_why_and_changes_nothing()
    {
        // War3Net cannot read this cut-short war3map.w3a: abilities are read only (their skin file still shows them).
        using var files = TempMap.Of("moonwell-mymap");
        var abilities = Path.Combine(files.Folder, "war3map.w3a");
        File.WriteAllBytes(abilities, File.ReadAllBytes(abilities)[..5]);
        using var page = new Page();
        await page.Core.Start();
        var opened = await page.Ask("map.open", new { path = files.Map });
        Assert.NotEqual(0, opened.GetProperty("problems").GetArrayLength());
        page.Heard("map.changed");

        Assert.Equal("notNumber", await page.Refused("objects.set", Life("lots")));
        Assert.Equal("noObject", await page.Refused("objects.object", new { kind = "unit", id = "zzzz" }));
        var noField = new { kind = "unit", id = "hfoo", field = "zzzz", level = 0, value = "1" };
        Assert.Equal("noField", await page.Refused("objects.set", noField));
        var readOnly = new { kind = "ability", id = "AHhb", field = "acdn", level = 1, value = "1" };
        Assert.Equal("readOnly", await page.Refused("objects.set", readOnly));
        var ability = await page.Ask("objects.object", new { kind = "ability", id = "AHhb" });
        Assert.NotNull(Text(ability, "readOnly"));

        // Wrong or missing arguments are the page's mistake.
        Assert.Equal("badRequest", await page.Refused("objects.tree", new { kind = "dragon" }));
        Assert.Equal("badRequest", await page.Refused("objects.object", new { kind = "unit" }));
        Assert.Equal("unknownMessage", await page.Refused("objects.nope"));
        Assert.Empty(page.Heard("map.changed"));
        Assert.False(page.Core.Dirty);

        // The map changed on disk since it was opened: the save is refused.
        await page.Ask("objects.set", Life("500"));
        File.SetLastWriteTimeUtc(Path.Combine(files.Folder, "war3map.w3u"), DateTime.UtcNow.AddMinutes(1));
        Assert.Equal("changedOnDisk", await page.Refused("map.save"));
    }

    [Fact]
    public async Task A_map_waits_for_the_games_data()
    {
        using var files = TempMap.Of("we-3.0");
        using var page = new Page(Page.OfExport with { Map = files.Map });
        Assert.Equal("gameDataMissing", await page.Refused("map.open", new { path = files.Map }));
        Assert.False((await page.Ask("gameData.state")).GetProperty("loaded").GetBoolean());

        await page.Core.Start();

        var told = page.Heard("gameData.changed");
        Assert.Equal([false, true], told.Select(state => state.GetProperty("loaded").GetBoolean()));
        Assert.True(told[1].GetProperty("version").GetInt32() > told[0].GetProperty("version").GetInt32());
        Assert.Equal(files.Map, (await page.Ask("map.startup")).GetString());
        await page.Ask("map.open", new { path = files.Map });
    }

    [Fact]
    public async Task A_folder_without_the_game_says_so_and_another_can_be_chosen()
    {
        using var files = TempMap.Of("we-3.0");
        using var page = new Page(new EditorHost
        {
            CacheFolder = Page.OfExport.CacheFolder,
            GameFolder = files.Folder,
            Dialogs = new Answers(files.Root),
        });
        await page.Core.Start();

        var state = await page.Ask("gameData.state");
        Assert.Equal(files.Folder, Text(state, "folder"));
        Assert.NotNull(Text(state, "error"));
        Assert.Equal("gameDataFailed", await page.Refused("map.open", new { path = files.Map }));

        // The dialog gives another folder, which has no game either.
        Assert.Equal(files.Root, Text(await page.Ask("gameData.choose"), "folder"));
        using var without = new Page();
        Assert.Equal("noDialogs", await without.Refused("gameData.choose"));
    }

    [InstallFact]
    public async Task The_installs_icons_are_served_and_the_maps_own_first()
    {
        const string Peasant = "ReplaceableTextures\\CommandButtons\\BTNPeasant.blp";
        using var files = TempMap.Of("we-3.0");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();

        var query = "?path=" + Uri.EscapeDataString(Peasant);
        var icon = await page.Core.File("/assets/icon", query);
        Assert.Equal("image/png", icon!.Type);
        Assert.Equal("\x89PNG"u8.ToArray()[^3..], icon.Bytes[1..4]);
        Assert.NotEqual(icon.Bytes, (await page.Core.File("/assets/icon", query + "&mode=sd"))!.Bytes);
        Assert.Null(await page.Core.File("/assets/icon", "?path=no%5Csuch.blp"));
        var texture = await page.Core.File("/assets/file", query);
        Assert.Contains(Encoding.ASCII.GetString(texture!.Bytes, 0, 3), new[] { "BLP", "DDS" }); // as the game keeps it
        Assert.Null(await page.Core.File("/assets/file", "?path=no%5Csuch.blp"));

        // The map's own file of that name, once the map with it is open.
        var other = await page.Core.File("/assets/icon", "?path=" + Uri.EscapeDataString("ReplaceableTextures\\CommandButtons\\BTNFootman.blp"));
        var import = Path.Combine(files.Folder, Peasant);
        Directory.CreateDirectory(Path.GetDirectoryName(import)!);
        File.WriteAllBytes(import, other!.Bytes);
        await page.Ask("map.open", new { path = files.Map });
        var own = await page.Core.File("/assets/icon", query);
        Assert.NotEqual(icon.Bytes, own?.Bytes);
    }

    [Fact]
    public async Task A_scene_comes_with_its_ground_and_the_things_on_it()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        Assert.Equal("noMap", await page.Refused("terrain.scene", new { mode = "sd" }));
        Assert.Null(await page.Core.File("/terrain/pathing", ""));
        await page.Ask("map.open", new { path = files.Map });

        var scene = await page.Ask("terrain.scene", new { mode = "sd" });
        var things = await page.Ask("terrain.things", new { mode = "sd" });

        Assert.Equal((17, 13), (scene.GetProperty("columns").GetInt32(), scene.GetProperty("rows").GetInt32()));
        Assert.Equal(0, scene.GetProperty("problems").GetArrayLength());
        Assert.Equal("sd", Text(scene, "mode"));
        Assert.Contains(things.EnumerateArray(), thing => Text(thing, "kind") == "startLocation");
        var ground = await Ground(scene);
        Assert.Equal(17, BitConverter.ToInt32(ground!.Bytes));
        Assert.Equal(64 * 48 + 8, (await page.Core.File("/terrain/pathing", ""))!.Bytes.Length);

        // The grounds of the last few scenes are kept, and each scene has a number of its own.
        var second = await page.Ask("terrain.scene", new { mode = "de" });
        Assert.NotNull(await Ground(scene));
        for (var i = 0; i < 3; i++)
        {
            await page.Ask("terrain.scene", new { mode = "de" });
        }

        Assert.Null(await Ground(scene));
        Assert.NotEqual(scene.GetProperty("ground").GetInt32(), second.GetProperty("ground").GetInt32());

        Task<Bridge.PageFile?> Ground(JsonElement of) =>
            page.Core.File("/terrain/ground", "?number=" + of.GetProperty("ground").GetInt32());
    }

    [InstallFact]
    public async Task The_installs_data_is_what_a_page_sees()
    {
        using var files = TempMap.Of("we-heavy");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        Assert.True((await page.Ask("gameData.state")).GetProperty("loaded").GetBoolean());

        await page.Ask("map.open", new { path = files.Map });

        var tree = await page.Ask("objects.tree", new { kind = "unit" });
        Assert.True(tree.GetArrayLength() > 900);
        var footman = await page.Ask("objects.object", new { kind = "unit", id = "hfoo" });
        Assert.Equal("Changed Name", Text(footman, "name"));
        Assert.Equal("999", Text(Field(footman, "uhpm"), "value"));
    }

    [Fact]
    public void The_subjects_have_their_names_once_and_every_code_is_one_subjects()
    {
        using var page = new Page();
        var subjects = page.Core.Subjects;

        Assert.Equal(["gameData", "assets", "map", "objects", "terrain"], subjects.Select(subject => subject.Name));
        var codes = subjects.SelectMany(subject => subject.Errors).Distinct()
            .Append(typeof(Bridge.MessageError))
            .SelectMany(type => Enum.GetNames(type))
            .ToList();
        Assert.Equal(codes.Distinct(), codes);
        Assert.Contains(nameof(GameDataError.GameDataMissing), codes);
    }

    private static object Life(string value) => new { kind = "unit", id = "hfoo", field = "uhpm", level = 0, value };

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    private static JsonElement Field(JsonElement view, string id) =>
        Assert.Single(view.GetProperty("fields").EnumerateArray(), field => Text(field, "id") == id);

    private static (int Version, int Changes) Objects(JsonElement state)
    {
        var part = state.GetProperty("parts").GetProperty("objects");
        return (part.GetProperty("version").GetInt32(), part.GetProperty("changes").GetInt32());
    }
}
