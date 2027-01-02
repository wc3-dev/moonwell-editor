using System.Text;
using System.Text.Json;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Common.Extensions;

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
    public async Task A_map_is_saved_as_another_one_which_is_edited_from_then_on()
    {
        using var files = TempMap.Of("we-3.0");
        var units = Path.Combine(files.Folder, "war3map.w3u");
        var before = File.ReadAllBytes(units);
        var copy = Path.Combine(files.Root, "Copy.w3x");
        using var page = new Page(Page.OfExport with { Dialogs = new Answers(null, new MapPlace(copy, Folder: false)) });
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("objects.set", Life("500"));

        var saved = await page.Ask("map.saveAs");

        Assert.Equal(copy, Text(saved.GetProperty("map"), "path"));
        Assert.False(page.Core.Dirty);
        Assert.Equal(before, File.ReadAllBytes(units));
        Assert.Equal(
            [(copy, true), (files.Map, false)],
            (await page.Ask("settings.recentMaps")).EnumerateArray()
                .Select(map => (Text(map, "path"), map.GetProperty("archive").GetBoolean())));
        Assert.Equal("500", Text(Field(await page.Ask("objects.object", new { kind = "unit", id = "hfoo" }), "uhpm"), "value"));

        await page.Ask("objects.set", Life("600"));
        await page.Ask("map.save");
        Assert.Equal(before, File.ReadAllBytes(units));
        Assert.NotEqual(before, MapStore.Open(copy).Read("war3map.w3u"));
    }

    [Fact]
    public async Task Objects_are_made_copied_and_deleted()
    {
        using var files = TempMap.Of("we-3.0");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        Assert.Equal("h001", (await page.Ask("objects.nextId", new { kind = "unit", id = "hfoo" })).GetString());
        Assert.Equal("h001", (await page.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id = (string?)null })).GetString());
        Assert.Equal("h00A", (await page.Ask("objects.copy", new { kind = "unit", from = "h001", id = "h00A" })).GetString());
        Assert.Equal("idTaken", await page.Refused("objects.copy", new { kind = "unit", from = "h001", id = "h00A" }));
        Assert.Equal("idInvalid", await page.Refused("objects.create", new { kind = "unit", baseId = "hfoo", id = "a,bc" }));
        await page.Ask("objects.delete", new { kind = "unit", id = "h001" });
        Assert.Equal("noObject", await page.Refused("objects.delete", new { kind = "unit", id = "hfoo" }));

        var units = (await page.Ask("objects.tree", new { kind = "unit" })).EnumerateArray();
        Assert.Equal(["h000", "h00A"], units.Where(entry => Text(entry, "baseId") != null).Select(entry => Text(entry, "id")).Order());
        await page.Ask("objects.set", Values("unit", "h00A", "uabi", 0, "AHhb"));
        var users = await page.Ask("objects.usedBy", new { kind = "ability", id = "AHhb" });
        Assert.Contains(users.EnumerateArray(), user => Text(user, "id") == "h00A");
        var choices = await page.Ask("gameData.choices");
        Assert.Contains(
            choices.GetProperty("attackType").GetProperty("entries").EnumerateArray(), entry => Text(entry, "value") == "normal");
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
        Assert.Equal("noField", await page.Refused("objects.set", Values("unit", "hfoo", "zzzz", 0, "1")));
        Assert.Equal("readOnly", await page.Refused("objects.set", Values("ability", "AHhb", "acdn", 1, "1")));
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
        File.AppendAllText(Path.Combine(files.Folder, "war3map.w3u"), "more");
        Assert.Equal("changedOnDisk", await page.Refused("map.save"));
    }

    [Fact]
    public async Task The_program_can_save_without_its_page()
    {
        using var files = TempMap.Of("we-3.0");
        var units = Path.Combine(files.Folder, "war3map.w3u");
        var before = File.ReadAllBytes(units);
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        // The page has just sent an edit, which goes first.
        var edit = page.Ask("objects.set", Life("500"));
        Assert.Equal("", await page.Core.Save());
        await edit;
        Assert.False(page.Core.Dirty);
        Assert.NotEqual(before, File.ReadAllBytes(units));

        // A save that is refused says why, and keeps the edits.
        await page.Ask("objects.set", Life("600"));
        File.AppendAllText(units, "more");
        var refused = await Assert.ThrowsAsync<RefusedException>(page.Core.Save);
        Assert.Equal("ChangedOnDisk", refused.Code.ToString());
        Assert.True(page.Core.Dirty);
    }

    [Fact]
    public async Task The_program_hears_what_its_save_warns_of()
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        const string units = "war3mapUnits.doo";
        MapStore.Open(files.Map).Write([(units, MapStore.Open(files.Map).Read(units)![..^3])]);
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 64, top = 64, name = "Drawn Here" });

        Assert.StartsWith(Texts.Get("script.partFailed", ("part", Texts.Get("script.part.units")), ("reason", "")), await page.Core.Save());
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

    // The page takes about as long to load as the map to be read, which is ready then. It has the map's own files too.
    [InstallFact]
    public async Task The_map_to_open_first_is_drawn_before_the_page_asks_for_it()
    {
        using var files = TempMap.OfInstall(InstallMaps.LostTemple);
        var host = Page.OfInstall with { Map = files.Map };
        Directory.CreateDirectory(host.SettingsFolder);
        System.IO.File.WriteAllText(Path.Combine(host.SettingsFolder, "settings.json"), """{ "game.graphicsMode": "sd" }""");
        using var page = new Page(host);
        await page.Core.Start();
        await page.Core.Idle();
        Assert.Equal(JsonValueKind.Null, (await page.Ask("map.current")).ValueKind);
        Assert.Empty(page.Heard("map.changed"));

        await page.Ask("map.open", new { path = (await page.Ask("map.startup")).GetString() });
        var ahead = await page.Ask("terrain.scene", new { mode = "sd" });
        var things = await page.Core.File("/terrain/things", "?number=" + ahead.GetProperty("ground").GetInt32());

        using var other = new Page(Page.OfInstall);
        await other.Core.Start();
        await other.Ask("map.open", new { path = files.Map });
        var scene = await other.Ask("terrain.scene", new { mode = "sd" });
        Assert.Equal(scene.GetRawText(), ahead.GetRawText());
        Assert.Equal((await other.Core.File("/terrain/things", "?number=1"))!.Bytes, things!.Bytes);
    }

    // The window's thread starts the core, and may have ended by the time the game's data is there.
    [Fact]
    public async Task Once_started_it_does_without_the_thread_it_was_started_on()
    {
        using var page = new Page();
        var thread = new WindowsThread();
        var own = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(thread);
        var started = page.Core.Start();
        SynchronizationContext.SetSynchronizationContext(own);

        await started;
        await page.Core.Idle();

        Assert.Equal(0, thread.Asked);
    }

    // The contract has only the codes that a subject lists, also those another subject refuses it with (Page.Refused looks).
    [Fact]
    public async Task Without_a_map_or_the_games_data_a_command_is_refused_with_a_code_its_subject_lists()
    {
        using var files = TempMap.Of("we-3.0");
        using var page = new Page();

        Assert.Equal("noMap", await page.Refused("objects.tree", new { kind = "unit" }));
        Assert.Equal("noMap", await page.Refused("terrain.sounds"));
        Assert.Equal("noMap", await page.Refused("triggers.tree"));
        Assert.Equal("gameDataMissing", await page.Refused("triggers.catalog"));
        Assert.Equal("gameDataMissing", await page.Refused("map.open", new { path = files.Map }));
    }

    [Fact]
    public async Task A_folder_without_the_game_says_so_and_another_can_be_chosen()
    {
        using var files = TempMap.Of("we-3.0");
        using var page = new Page(Page.OfInstall with
        {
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
        var things = await page.Things();

        Assert.Equal((17, 13), (scene.GetProperty("columns").GetInt32(), scene.GetProperty("rows").GetInt32()));
        Assert.Equal(0, scene.GetProperty("problems").GetArrayLength());
        Assert.Equal("sd", Text(scene, "mode"));
        Assert.Contains(things, thing => Text(thing.Look, "kind") == "startLocation");
        Assert.Equal((await page.Ask("terrain.things", new { mode = "sd" })).GetRawText(), Encoding.UTF8.GetString((await File("things", scene))!.Bytes));
        var ground = await Ground(scene);
        Assert.Equal([0, 0, 17, 13], Enumerable.Range(0, 4).Select(at => BitConverter.ToInt32(ground!.Bytes, at * 4)));
        Assert.Equal(64 * 48 + 8, (await page.Core.File("/terrain/pathing", ""))!.Bytes.Length);

        // The files of the last few scenes are kept, and each scene has a number of its own.
        var second = await page.Ask("terrain.scene", new { mode = "de" });
        Assert.NotNull(await Ground(scene));
        for (var i = 0; i < 3; i++)
        {
            await page.Ask("terrain.scene", new { mode = "de" });
        }

        Assert.Null(await Ground(scene));
        Assert.Null(await File("things", scene));
        Assert.NotEqual(scene.GetProperty("ground").GetInt32(), second.GetProperty("ground").GetInt32());

        Task<Bridge.PageFile?> Ground(JsonElement of) => File("ground", of);
        Task<Bridge.PageFile?> File(string name, JsonElement of) =>
            page.Core.File("/terrain/" + name, "?number=" + of.GetProperty("ground").GetInt32());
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
    public async Task A_number_too_large_for_a_place_is_refused_and_the_map_still_shows()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var number = (await page.Things())[0].Number;

        Assert.Equal("badRequest", await page.Refused("terrain.setProperties", new { numbers = new[] { number }, values = new { x = 1e39 } }));

        Assert.NotEmpty(await page.Things());
    }

    [Fact]
    public async Task A_region_with_an_edge_that_is_no_number_does_not_hide_the_map()
    {
        using var files = TempMap.Of("small-terrain");
        var path = Path.Combine(files.Folder, MapRegions.FileName);
        using (var reader = new BinaryReader(new MemoryStream(File.ReadAllBytes(path))))
        {
            var regions = reader.ReadMapRegions();
            regions.Regions.Add(new Region { Name = "Broken", Left = float.NaN, AmbientSound = "" });
            using var writer = new BinaryWriter(File.Create(path));
            writer.Write(regions);
        }

        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        var scene = await page.Ask("terrain.scene", new { mode = "sd" });

        Assert.Contains(scene.GetProperty("regions").EnumerateArray(), region => Text(region, "name") == "Broken");
    }

    [Fact]
    public async Task Renaming_an_object_leaves_the_maps_name()
    {
        // This map's info has its name as TRIGSTR_001.
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page();
        await page.Core.Start();
        async Task<string?> MapName()
        {
            await page.Ask("map.open", new { path = files.Map });
            return Text((await page.Ask("map.current")).GetProperty("state"), "title");
        }

        Task Rename(string value) =>
            page.Ask("objects.set", new { kind = "unit", id = "hfoo", values = new[] { new { field = "unam", level = 0, value } } });

        var name = await MapName();
        await Rename("TRIGSTR_001");
        await page.Ask("map.save");
        Assert.Equal(name, await MapName());

        await Rename("Guard");
        await page.Ask("map.save");

        Assert.Equal(name, await MapName());
        Assert.Equal("Guard", Text(await page.Ask("objects.object", new { kind = "unit", id = "hfoo" }), "name"));
    }

    [InstallFact]
    public async Task What_would_hold_the_script_back_is_told_before_it_is_done()
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var root = (await page.Ask("triggers.tree")).GetProperty("items")[0].GetProperty("id").GetInt32();
        var parent = (await page.Ask("triggers.add", new { kind = "category", parent = root })).GetInt32();
        var delay = new { name = "Delay", type = "real", isArray = false, size = 1, initial = "" };
        var id = (await page.Ask("triggers.addVariable", new { parent, variable = delay })).GetInt32();
        var trigger = (await page.Ask("triggers.add", new { kind = "trigger", parent })).GetInt32();
        await page.Ask("triggers.rename", new { id = trigger, name = "Waits" });
        await page.Ask("triggers.addFunction", new { trigger, place = new { }, kind = "action", name = "TriggerSleepAction" });
        await page.Ask("triggers.setParameter", new { trigger, path = "0/p0", kind = "variable", value = "Delay" });
        await page.Ask("map.save");
        page.Heard("map.changed");

        var byDelete = await page.Ask("triggers.emptiedByDelete", new { id });
        var byType = await page.Ask("triggers.emptiedBySetVariable", new { id, variable = delay with { type = "integer" } });
        var byName = await page.Ask("triggers.emptiedBySetVariable", new { id, variable = delay with { name = "Pause" } });

        Assert.All([byDelete, byType], names => Assert.Equal("Waits", Assert.Single(names.EnumerateArray()).GetString()));
        Assert.Empty(byName.EnumerateArray());
        Assert.Empty(page.Heard("map.changed"));

        await page.Ask("triggers.delete", new { id });
        Assert.Contains("\"Waits\"", Text(await page.Ask("map.save"), "note"));
    }

    [InstallFact]
    public async Task A_trigger_is_made_undone_and_saved()
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        Assert.Equal("noMap", await page.Refused("triggers.tree"));
        await page.Ask("map.open", new { path = files.Map });
        var tree = await page.Ask("triggers.tree");
        Assert.Equal("lua", Text(tree, "language"));
        Assert.Null(Text(tree, "problem"));
        var root = tree.GetProperty("items")[0].GetProperty("id").GetInt32();
        page.Heard("map.changed");

        // A trigger that shows a unit when it dies.
        var category = (await page.Ask("triggers.add", new { kind = "category", parent = root })).GetInt32();
        var id = (await page.Ask("triggers.add", new { kind = "trigger", parent = category })).GetInt32();
        await page.Ask("triggers.rename", new { id, name = "Café" });
        await page.Ask("triggers.setOptions", new { id, options = new { description = "Shows it." } });
        var path = (await page.Ask("triggers.addFunction", new { trigger = id, place = new { }, kind = "action", name = "ShowUnitShow" }))
            .GetString();
        Assert.StartsWith("#", path);
        var choices = await page.Ask("triggers.choices", new { trigger = id, path = $"{path}/p0" });
        Assert.Contains(choices.GetProperty("functions").EnumerateArray(), each => Text(each, "value") == "GetTriggerUnit");
        Assert.Equal("unit", Text(choices.GetProperty("clicks")[0], "what"));
        await page.Ask("triggers.setParameter", new { trigger = id, path = $"{path}/p0", kind = "function", value = "GetTriggerUnit" });
        Assert.Equal("notThere", await page.Refused(
            "triggers.setParameter", new { trigger = id, path = $"{path}/p0", kind = "value", value = "3" }));

        var states = page.Heard("map.changed");
        Assert.Equal(6, states.Count);
        Assert.Equal(2, states[^1].GetProperty("parts").GetProperty("triggers").GetProperty("changes").GetInt32());
        var card = Assert.Single((await page.Ask("triggers.cards", new { category })).EnumerateArray());
        Assert.Equal("Café", Text(card, "name"));
        var action = Assert.Single(card.GetProperty("trigger").GetProperty("actions").EnumerateArray());
        Assert.Equal("Unhide - Unhide (Triggering unit)", Text(action, "title") + " - " + string.Concat(
            action.GetProperty("sentence").EnumerateArray().Select(part => Text(part, "text"))));

        Assert.True((await page.Ask("map.undo")).GetBoolean());
        Assert.True((await page.Ask("map.redo")).GetBoolean());
        var report = await page.Ask("map.save");

        Assert.Equal(
            ["war3map.lua", "war3map.wtg", "war3map.wct"],
            report.GetProperty("written").EnumerateArray().Select(name => name.GetString()));
        Assert.Equal("", Text(report, "note"));
        var script = Encoding.UTF8.GetString(MapStore.Open(files.Map).Read("war3map.lua")!);
        Assert.Contains("ShowUnitShow(GetTriggerUnit())", script);
        Assert.Contains("gg_trg_Caf__u = CreateTrigger()", script);

        var catalog = await page.Ask("triggers.catalog");
        Assert.InRange(catalog.GetProperty("functions").GetArrayLength(), 500, 2000);
    }

    [InstallTheory]
    [InlineData(InstallMaps.WarChasers, "war3map.j")]
    [InlineData(InstallMaps.ForgottenHollow, "war3map.lua")]
    public async Task What_the_terrain_tools_place_can_be_named_by_a_trigger_at_once_and_is_made_by_the_script(string map, string script)
    {
        using var files = TempMap.OfInstall(map);
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        async Task<string> Place(string kind, string typeId, int x)
        {
            var spots = new[] { new { x, y = 0 } };
            var numbers = await page.Ask("terrain.place", new { kind, typeId, owner = 0, spots });
            return Text((await page.Ask("terrain.properties", new { numbers = new[] { numbers[0].GetInt32() } })).GetProperty("shown"), "ref")!;
        }

        var unit = await Place("unit", "hfoo", 0);
        var tree = await Place("destructable", "LTlt", 256);
        await page.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 64, top = 64, name = "Drawn Here" });
        await page.Ask("terrain.setCamera", new { x = 0, y = 0, name = "Looks Here" });
        var parent = (await page.Ask("triggers.tree")).GetProperty("items")[0].GetProperty("id").GetInt32();
        var trigger = (await page.Ask("triggers.add", new { kind = "trigger", parent })).GetInt32();
        await Name("event", "TriggerRegisterEnterRectSimple", "gg_rct_Drawn_Here", "Drawn Here <gen>");
        await Name("action", "CameraSetupApplyForPlayer", "gg_cam_Looks_Here", "Looks Here <gen>", 1);
        await Name("action", "KillUnit", unit);
        await Name("action", "KillDestructable", tree);
        var report = await page.Ask("map.save");

        Assert.Equal("", Text(report, "note"));
        Assert.Equal(script, report.GetProperty("written")[0].GetString());
        var written = Encoding.UTF8.GetString(MapStore.Open(files.Map).Read(script)!);
        foreach (var made in new[] { "gg_rct_Drawn_Here = Rect(", "gg_cam_Looks_Here = CreateCameraSetup(", unit + " = ", tree + " = " })
        {
            Assert.Contains(made, written);
        }

        Assert.False(page.Core.Dirty);
        Assert.True(IsScripts(files.Map, tree));

        async Task Name(string kind, string name, string thing, string? shown = null, int parameter = 0)
        {
            var path = (await page.Ask("triggers.addFunction", new { trigger, place = new { }, kind, name })).GetString() + "/p" + parameter;
            var offered = (await page.Ask("triggers.choices", new { trigger, path })).GetProperty("variables");
            Assert.Equal(shown != null, offered.EnumerateArray().Any(each => Text(each, "value") == thing && Text(each, "text") == shown));
            await page.Ask("triggers.setParameter", new { trigger, path, kind = "variable", value = thing });
        }
    }

    [Fact]
    public async Task A_file_that_cannot_be_read_stays_as_it_is_and_the_user_hears_why()
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        const string Units = "war3mapUnits.doo";
        var broken = MapStore.Open(files.Map).Read(Units)![..^3];
        MapStore.Open(files.Map).Write([(Units, broken)]);
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        var problems = (await page.Ask("terrain.scene", new { mode = "sd" })).GetProperty("problems");
        Assert.StartsWith(Units + " could not be read: ", Assert.Single(problems.EnumerateArray()).GetString());
        Assert.Equal("terrainFile", await page.Refused(
            "terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots = new[] { new { x = 0, y = 0 } } }));

        // The minimap's marks are made from the units, and a smaller map takes off those outside.
        Assert.Equal("terrainFile", await page.Refused(
            "terrain.setMinimap", new { pixels = Convert.ToBase64String(new byte[256 * 256 * 4]) }));
        Assert.Equal("terrainFile", await page.Refused(
            "terrain.setBounds", new { addLeft = -32, addBottom = 0, addRight = 0, addTop = 0, left = 4, bottom = 4, right = 4, top = 4 }));
        await page.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 64, top = 64, name = "Drawn Here" });
        var report = await page.Ask("map.save");

        // What the script has of the units could have to follow the region, so the save says that it did not.
        Assert.StartsWith(Texts.Get("script.partFailed", ("part", Texts.Get("script.part.units")), ("reason", "")), Text(report, "note"));
        Assert.Equal(["war3map.lua", "war3map.w3r"], report.GetProperty("written").EnumerateArray().Select(name => name.GetString()));
        Assert.Equal(broken, MapStore.Open(files.Map).Read(Units));
        Assert.Contains("gg_rct_Drawn_Here = Rect(", Encoding.UTF8.GetString(MapStore.Open(files.Map).Read("war3map.lua")!));
    }

    [InstallFact]
    public async Task A_destructable_that_a_trigger_names_is_the_scripts_and_the_terrain_can_be_edited_after_it()
    {
        using var files = TempMap.OfInstall(InstallMaps.LostTemple);
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var number = (await page.Things()).First(thing => Text(thing.Look, "kind") == "destructable").Number;
        var tree = Text((await page.Ask("terrain.properties", new { numbers = new[] { number } })).GetProperty("shown"), "ref")!;
        Assert.False(IsScripts(files.Map, tree));

        var parent = (await page.Ask("triggers.tree")).GetProperty("items")[0].GetProperty("id").GetInt32();
        var trigger = (await page.Ask("triggers.add", new { kind = "trigger", parent })).GetInt32();
        var path = (await page.Ask("triggers.addFunction", new { trigger, place = new { }, kind = "action", name = "KillDestructable" })).GetString();
        await page.Ask("triggers.setParameter", new { trigger, path = path + "/p0", kind = "variable", value = tree });
        await page.Ask("map.save");
        Assert.True(IsScripts(files.Map, tree));
        Assert.Equal(1, Made());

        // The terrain was read before the save marked the tree, and has not been edited yet.
        await page.Ask("terrain.place", new { kind = "doodad", typeId = "ZPsh", owner = 0, spots = new[] { new { x = 0, y = 0 } } });
        await page.Ask("terrain.setProperties", new { numbers = new[] { number }, values = new { life = 50 } });
        Assert.Equal("", Text(await page.Ask("map.save"), "note"));
        Assert.True(IsScripts(files.Map, tree));
        Assert.Equal(1, Made());

        await page.Ask("triggers.delete", new { id = trigger });
        await page.Ask("map.save");
        Assert.False(IsScripts(files.Map, tree));
        Assert.Equal(0, Made());
        await page.Ask("terrain.setProperties", new { numbers = new[] { number }, values = new { life = 60 } });
        await page.Ask("map.save");
        Assert.False(IsScripts(files.Map, tree));

        int Made() => Encoding.UTF8.GetString(MapStore.Open(files.Map).Read("war3map.j")!).Split(tree + " = ").Length - 1;
    }

    // The info has both, and two parts of the map count what is changed in it.
    [InstallFact]
    public async Task A_setting_and_a_start_location_that_are_as_they_were_leave_nothing_unsaved()
    {
        using var files = TempMap.Of(null);
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        var path = Path.Combine(files.Root, "made.w3x");
        await page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Lgrs", cliffLevel = 2, path });
        await page.Ask("map.open", new { path });
        var things = await page.Ask("terrain.things", new { mode = "sd" });
        var (number, x, y) = (things.GetProperty("number")[0].GetInt32(), things.GetProperty("x")[0].GetSingle(), things.GetProperty("y")[0].GetSingle());

        await Move(256, 256);
        Assert.Equal(["terrain"], await Changed());
        await Set("0");
        Assert.Equal(["terrain", "mapSettings"], await Changed());
        await Set("1");
        await Move(x, y);

        Assert.Empty(await Changed());
        Assert.False((await State()).GetProperty("dirty").GetBoolean());
        Assert.Empty((await page.Ask("map.save")).GetProperty("written").EnumerateArray());

        Task Move(float toX, float toY) => page.Ask("terrain.move", new { things = new[] { new { number, x = toX, y = toY } } });

        Task Set(string value) => page.Ask("mapSettings.set", new { sheet = "water", values = new[] { new { field = "cliffWaves", level = 0, value } } });

        async Task<JsonElement> State() => (await page.Ask("map.current")).GetProperty("state");

        async Task<IEnumerable<string>> Changed() => (await State()).GetProperty("parts").EnumerateObject()
            .Where(part => part.Value.GetProperty("changes").GetInt32() > 0).Select(part => part.Name);
    }

    [Fact]
    public async Task Without_the_games_functions_the_triggers_say_so()
    {
        using var files = TempMap.Of("small-terrain");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        Assert.Equal("noCatalog", await page.Refused("triggers.tree"));
        Assert.False((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
    }

    [Fact]
    public void The_subjects_have_their_names_once_and_every_code_is_one_subjects()
    {
        using var page = new Page();
        var subjects = page.Core.Subjects;

        Assert.Equal(
            [
                "settings", "window", "updates", "gameData", "assets", "map", "newMap", "objects", "terrain", "mapSettings", "campaign",
                "light", "imports", "sounds", "triggers", "ai", "terminal", "play",
            ],
            subjects.Select(subject => subject.Name));
        var codes = subjects.SelectMany(subject => subject.Errors).Distinct()
            .Append(typeof(Bridge.MessageError))
            .SelectMany(type => Enum.GetNames(type))
            .ToList();
        Assert.Equal(codes.Distinct(), codes);
        Assert.Contains(nameof(GameDataError.GameDataMissing), codes);
    }

    // Whether a destructable is marked in the map's file as made by the script.
    private static bool IsScripts(string map, string name)
    {
        using var reader = new BinaryReader(new MemoryStream(MapStore.Open(map).Read("war3map.doo")!));
        return ScriptMade.Is(reader.ReadMapDoodads().Doodads.Single(each =>
            TriggerNames.Destructable(each.TypeId.ToRawcode(), each.CreationNumber) == name));
    }

    private static object Life(string value) => Values("unit", "hfoo", "uhpm", 0, value);

    private static object Values(string kind, string id, string field, int level, string value) =>
        new { kind, id, values = new[] { new { field, level, value } } };

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    private static JsonElement Field(JsonElement view, string id) =>
        Assert.Single(view.GetProperty("fields").EnumerateArray(), field => Text(field, "id") == id);

    private static (int Version, int Changes) Objects(JsonElement state)
    {
        var part = state.GetProperty("parts").GetProperty("objects");
        return (part.GetProperty("version").GetInt32(), part.GetProperty("changes").GetInt32());
    }

    /// <summary>What a window's thread is to what it awaits. It counts how often it is asked to go on.</summary>
    private sealed class WindowsThread : SynchronizationContext
    {
        private int _asked;

        public int Asked => _asked;

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref _asked);
            base.Post(d, state);
        }
    }
}
