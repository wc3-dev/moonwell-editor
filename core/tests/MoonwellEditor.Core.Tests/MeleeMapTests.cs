using System.Text;
using System.Text.Json;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.Core.Tests;

/// <summary>
/// Which maps a save marks as melee maps: those that World Editor marks. It was given a copy of a melee map for each case here, with that
/// one change, and the mark it wrote is the one expected (3.0.1, 2026-12-29).
/// </summary>
public sealed class MeleeMapTests : IDisposable
{
    private readonly TempMap _files = TempMap.Of(null);
    private readonly Page _page = new(Page.OfInstall);

    // Where the start location stands, which the places in the tests count from.
    private (float X, float Y) _start;
    private int _startsNumber;
    private int _edits;

    public void Dispose()
    {
        _page.Dispose();
        _files.Dispose();
    }

    [InstallFact]
    public async Task A_map_with_triggers_of_its_own_is_no_melee_map()
    {
        await Open();
        var items = (await _page.Ask("triggers.tree")).GetProperty("items").EnumerateArray().ToList();
        int IdOf(string kind) => items.First(item => item.GetProperty("kind").GetString() == kind).GetProperty("id").GetInt32();
        var (root, folder, trigger) = (IdOf("root"), IdOf("category"), IdOf("trigger"));
        var action = (await _page.Ask("triggers.trigger", new { id = trigger })).GetProperty("actions")[0].GetProperty("path").GetString();
        var variable = new { name = "Spare", type = "integer", isArray = false, size = 1, initial = "" };

        const string Own = "triggers of its own";
        await Gone(Own, "triggers.add", new { kind = "category", parent = root });
        await Gone(Own, "triggers.add", new { kind = "trigger", parent = folder });
        await Gone(Own, "triggers.add", new { kind = "comment", parent = folder });
        await Gone(Own, "triggers.add", new { kind = "script", parent = folder });
        await Gone(Own, "triggers.addVariable", new { parent = folder, variable });
        await Gone(Own, "triggers.rename", new { id = trigger, name = "Other Name" });
        await Gone(Own, "triggers.delete", new { id = trigger });
        await Gone(Own, "triggers.setOptions", new { id = trigger, options = new { enabled = false } });
        await Gone(Own, "triggers.setOptions", new { id = trigger, options = new { initiallyOn = false } });
        await Gone(Own, "triggers.enableFunction", new { trigger, path = action, enabled = false });
        await Gone(Own, "triggers.deleteFunction", new { trigger, path = action });

        await Stays("triggers.rename", new { id = folder, name = "Other Folder" });
        await Stays("triggers.setOptions", new { id = trigger, options = new { description = "Other" } });
        await Stays("triggers.setHeader", new { code = "// mine", comment = "mine" });
    }

    [InstallFact]
    public async Task A_map_with_object_data_of_its_own_is_no_melee_map()
    {
        await Open();
        foreach (var (kind, id, name) in new[]
        {
            ("unit", "hfoo", "unit"), ("item", "ratf", "item"), ("destructable", "LTlt", "destructible"), ("doodad", "ZPsh", "doodad"),
            ("ability", "AHtb", "ability"), ("buff", "BPSE", "buff"), ("upgrade", "Rhme", "upgrade"),
        })
        {
            await Gone($"custom {name} data", "objects.create", new { kind, baseId = id, id = (string?)null });
        }

        // The second one is in the skins' file.
        await Gone("custom unit data", "objects.set", Value("uhpm", "777"));
        await Gone("custom unit data", "objects.set", Value("uclr", "10"));

        static object Value(string field, string value) =>
            new { kind = "unit", id = "hfoo", values = new[] { new { field, level = 0, value } } };
    }

    [InstallFact]
    public async Task A_map_with_units_of_players_is_no_melee_map()
    {
        await Open();

        // The second player is not in the game.
        await Gone("units of players", "terrain.place", Placed("unit", "hfoo", 0));
        await Gone("units of players", "terrain.place", Placed("unit", "hfoo", 20));

        await Stays("terrain.place", Placed("unit", "hfoo", 24));
        await Stays("terrain.place", Placed("unit", "hfoo", 27));
        await Stays("terrain.place", Placed("item", "ratf", 27));
        await Stays("terrain.setRegion", new { left = 0, bottom = 0, right = 128, top = 128, name = "Mine" });
        await Stays("terrain.setCamera", new { x = 0, y = 0, name = "Mine" });
    }

    // A tree is 128 across, and so are the tiles of a corner painted with rock, on which nothing is built.
    [InstallFact]
    public async Task A_start_location_needs_room_for_a_town()
    {
        await Open();
        const string NoRoom = "a start location with no room for a town";

        await Gone(NoRoom, "terrain.place", Placed("destructable", "LTlt", 27, 192, 0));
        await Gone(NoRoom, "terrain.place", Placed("destructable", "LTlt", 27, -256, -256));
        await Stays("terrain.place", Placed("destructable", "LTlt", 27, 320, 0));
        await Stays("terrain.place", Placed("destructable", "LTlt", 27, 320, 256));
        await Gone(NoRoom, "terrain.place", Placed("unit", "ngol", 27, 704, 0));
        await Gone(NoRoom, "terrain.place", Placed("unit", "ngol", 27, 704, 256));
        await Stays("terrain.place", Placed("unit", "ngol", 27, 768, 0));
        await Stays("terrain.place", Placed("unit", "ngol", 27, 704, 320));
        await Stays("terrain.place", Placed("unit", "nthl", 27));
        await Stays("terrain.place", Placed("unit", "nggr", 24));

        await Gone(NoRoom, "terrain.stroke", Rock(256, 0));
        await Gone(NoRoom, "terrain.stroke", Rock(-256, 0));
        await Gone(NoRoom, "terrain.stroke", Rock(256, 256));
        await Stays("terrain.stroke", Rock(384, 0));
        await Gone(NoRoom, "terrain.move", new { things = new[] { new { number = _startsNumber, x = -1280, y = 0 } } });

        // A map with no start location at all still is one.
        await Stays("terrain.remove", new { numbers = new[] { _startsNumber } });
    }

    // Units go over a bridge, but no town is built on one: not on its walls, nor on the way between them. The slanted one has empty corners.
    [InstallFact]
    public async Task A_bridge_leaves_no_room_for_a_town()
    {
        await Open();
        const string NoRoom = "a start location with no room for a town";

        await Gone(NoRoom, "terrain.place", Placed("destructable", "YT16", 27, 32, 0));
        await Gone(NoRoom, "terrain.place", Placed("destructable", "YT16", 27, 480, 0));
        await Stays("terrain.place", Placed("destructable", "YT16", 27, 544, 0));
        await Gone(NoRoom, "terrain.place", Placed("destructable", "YT16", 27, 32, 704));
        await Stays("terrain.place", Placed("destructable", "YT16", 27, 32, 768));
        await Gone(NoRoom, "terrain.place", Placed("destructable", "YT17", 27, 576, 576));
        await Stays("terrain.place", Placed("destructable", "YT17", 27, -512, 512));
        await Gone(NoRoom, "terrain.place", Placed("destructable", "DTrf", 27, 320, 0));
        await Stays("terrain.place", Placed("destructable", "DTrf", 27, 384, 0));

        // What is left of a broken one lies wider.
        var numbers = await _page.Ask("terrain.place", Placed("destructable", "YT17", 27, 0, 768));
        Assert.Equal("", await Save());
        Assert.True(Marked);
        await Gone(NoRoom, "terrain.setProperties", new { numbers, values = new { life = 0 } });
    }

    // Under Frozen Throne the game has other tables for a melee map.
    [InstallFact]
    public async Task A_map_that_is_saved_at_its_own_place_has_the_options_of_after_the_save()
    {
        await Open();
        Change(info => info.GameDataVersion = GameDataVersion.TFT);
        async Task<string> Options() => (await _page.Ask("map.current")).GetProperty("state").GetProperty("options").GetRawText();
        await _page.Ask("map.open", new { path = _files.Map, discard = true });
        var before = await Options();
        await _page.Ask("terrain.place", Placed("unit", "hfoo", 0));

        await _page.Ask("map.saveAs", new { path = _files.Map });

        Assert.False(Marked);
        Assert.NotEqual(before, await Options());
    }

    // What the editor cannot change yet.
    [InstallFact]
    public async Task The_info_and_the_text_files_count_too()
    {
        foreach (var (name, change) in new (string, Action<MapInfo>)[]
        {
            ("a hidden minimap", info => info.MapFlags |= MapFlags.HideMinimapInPreviewScreens),
            ("black masked areas", info => info.MapFlags &= ~MapFlags.MaskedAreasArePartiallyVisible),
            ("custom forces", info => info.MapFlags |= MapFlags.UseCustomForces),
            ("fixed start locations", info => info.Players[0].Flags |= PlayerFlags.FixedStartPosition),
            ("a data set other than Default", info => info.GameDataSet = GameDataSet.Custom),
            ("a data set other than Default", info => info.GameDataSet = GameDataSet.Melee),
            ("custom technology", info => info.TechData.Add(new TechData { Players = new Bitmask32(1) })),
            ("custom upgrade levels", info => info.UpgradeData.Add(new UpgradeData { Players = new Bitmask32(1) })),
        })
        {
            await Open();
            Change(change);
            await Saved(marked: false, name);
        }

        // These alone say nothing.
        await Open();
        Change(info => info.MapFlags |= MapFlags.UseCustomTechtree | MapFlags.UseCustomAbilities | MapFlags.UseCustomUpgrades);
        await Saved(marked: true);

        foreach (var (file, name) in new[] { ("war3mapMisc.txt", "custom gameplay constants"), ("war3mapSkin.txt", "a custom game interface") })
        {
            await Open();
            OnDisk.Write([(file, "[Misc]\r\nMaxHeroLevel=20\r\n"u8.ToArray())]);
            await Saved(marked: false, name);
            await Open();
            OnDisk.Write([(file, "[Misc]\r\n"u8.ToArray())]);
            await Saved(marked: true);
        }

        async Task Saved(bool marked, string? reason = null)
        {
            await _page.Ask("map.open", new { path = _files.Map });
            await Edit();
            var note = await Save();
            Assert.Equal(marked, Marked);
            Assert.Equal(reason == null ? "" : $"The map is no longer a melee map. It has {reason}.", note);
        }
    }

    [InstallFact]
    public async Task A_map_that_lost_the_mark_gets_it_back()
    {
        await Open();
        Change(info => info.MapFlags &= ~MapFlags.MeleeMap);
        await _page.Ask("map.open", new { path = _files.Map });

        // A save with nothing to write leaves it.
        Assert.Equal("", await Save());
        Assert.False(Marked);

        await Edit();
        Assert.Equal("The map counts as a melee map now.", await Save());
        Assert.True(Marked);

        // Nobody can say what the triggers of a map without a file for them are.
        OnDisk.Write([("war3map.wtg", null)]);
        Change(info => info.MapFlags &= ~MapFlags.MeleeMap);
        await _page.Ask("map.open", new { path = _files.Map });
        await Edit();
        await Save();
        Assert.False(Marked);
    }

    // The game reads other tables then, where the data version is not the newest.
    [InstallFact]
    public async Task The_standard_values_follow_the_mark()
    {
        await Open();
        Change(info => info.GameDataVersion = GameDataVersion.RoC);
        await _page.Ask("map.open", new { path = _files.Map });
        Assert.Equal("700", await LifeOfGrunt());
        var version = await VersionOfObjects();

        await _page.Ask("triggers.add", new { kind = "category", parent = 0 });
        await Save();
        Assert.False(Marked);
        Assert.Equal("680", await LifeOfGrunt());
        Assert.NotEqual(version, await VersionOfObjects());

        // As they are when the map is opened again.
        await _page.Ask("map.open", new { path = _files.Map });
        Assert.Equal("680", await LifeOfGrunt());

        async Task<int> VersionOfObjects() => (await _page.Ask("map.current")).GetProperty("state").GetProperty("parts")
            .GetProperty("objects").GetProperty("version").GetInt32();
    }

    // Only a save changes the mark, whatever is done to the info meanwhile. The Grunt has 700 hit points in a melee map and else 680.
    [InstallFact]
    public async Task The_standard_values_stay_when_a_setting_is_changed_after_the_mark_is_gone()
    {
        await Open();
        Change(info => info.GameDataVersion = GameDataVersion.RoC);
        await _page.Ask("map.open", new { path = _files.Map });
        await Set("water", "waterEdge", "40");
        Assert.Equal("700", await LifeOfGrunt());
        await _page.Ask("triggers.add", new { kind = "category", parent = 0 });
        await Save();
        Assert.Equal("680", await LifeOfGrunt());

        await Set("water", "waterEdge", "60");
        Assert.Equal("680", await LifeOfGrunt());
        await _page.Ask("map.undo");
        Assert.Equal("680", await LifeOfGrunt());

        // Another data version has other ones at once, and an undo those of before.
        await Set("options", "dataVersion", "1");
        Assert.Equal("700", await LifeOfGrunt());
        await _page.Ask("map.undo");
        Assert.Equal("680", await LifeOfGrunt());

        // Of before that save.
        for (var steps = 0; steps < 2; steps++)
        {
            await _page.Ask("map.undo");
            Assert.Equal("680", await LifeOfGrunt());
        }

        // So a value that is the standard one of a melee map alone is no standard one here.
        await _page.Ask("map.redo");
        await _page.Ask("map.redo");
        await _page.Ask("objects.set", new { kind = "unit", id = "ogru", values = new[] { new { field = "uhpm", level = 0, value = "700" } } });
        await Save();
        await _page.Ask("map.open", new { path = _files.Map });
        Assert.Equal("700", await LifeOfGrunt());
    }

    // The terrain has the info too, and does not take the mark that a save wrote for a change of another program's.
    [InstallFact]
    public async Task The_terrain_can_be_edited_after_the_mark_changed()
    {
        await Open();
        await _page.Ask("terrain.scene", new { mode = "sd" });
        await _page.Ask("triggers.add", new { kind = "category", parent = 0 });
        await Save();
        Assert.False(Marked);

        // It writes the info again for a start location, as it was when the map was opened but for that.
        await _page.Ask("terrain.move", new { things = new[] { new { number = _startsNumber, x = 64, y = 64 } } });
        Assert.Equal("", await Save());

        Assert.False(Marked);
        Assert.False((await _page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
    }

    private async Task<string?> LifeOfGrunt() => (await _page.Ask("objects.object", new { kind = "unit", id = "ogru" }))
        .GetProperty("fields").EnumerateArray().Single(field => field.GetProperty("id").GetString() == "uhpm")
        .GetProperty("value").GetString();

    private Task Set(string sheet, string field, string value) =>
        _page.Ask("mapSettings.set", new { sheet, values = new[] { new { field, level = 0, value } } });

    private IMapStore OnDisk => MapStore.Open(_files.Map);

    private bool Marked => MeleeInfo.Read(OnDisk.Read(MeleeInfo.FileName))!.Marked;

    // A new melee map, in a folder.
    private async Task Open()
    {
        await _page.Core.Start();
        var path = Path.Combine(_files.Root, Guid.NewGuid().ToString("N") + ".w3x");
        await _page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Lgrs", cliffLevel = 2, path });
        foreach (var file in Directory.GetFiles(_files.Map))
        {
            File.Delete(file);
        }

        var made = MapStore.Open(path);
        OnDisk.Write([.. made.Sizes().Keys.Where(name => name[0] != '(').Select(name => (name, made.Read(name)))]);
        File.Delete(path);
        await _page.Ask("map.open", new { path = _files.Map, discard = true });
        Assert.True(Marked);

        // The one thing on it.
        var things = await _page.Ask("terrain.things", new { mode = "sd" });
        _startsNumber = things.GetProperty("number")[0].GetInt32();
        _start = (things.GetProperty("x")[0].GetSingle(), things.GetProperty("y")[0].GetSingle());
    }

    // An edit takes the mark away, and its undo gives it back.
    private async Task Gone(string reason, string command, object args)
    {
        await _page.Ask(command, args);
        Assert.Equal($"The map is no longer a melee map. It has {reason}.", await Save());
        Assert.False(Marked, $"{command} {args}");
        await _page.Ask("map.undo");
        Assert.Equal("The map counts as a melee map now.", await Save());
        Assert.True(Marked, $"{command} {args}");
    }

    private async Task Stays(string command, object args)
    {
        await _page.Ask(command, args);
        Assert.Equal("", await Save());
        Assert.True(Marked, $"{command} {args}");
        await _page.Ask("map.undo");
        await Save();
    }

    // Something to save that does not matter.
    private Task Edit() => _page.Ask("terrain.setCamera", new { x = 0, y = 0, name = $"Any {++_edits}" });

    private async Task<string> Save() => (await _page.Ask("map.save")).GetProperty("note").GetString()!;

    private void Change(Action<MapInfo> change)
    {
        using var reader = new BinaryReader(new MemoryStream(OnDisk.Read(MapInfo.FileName)!));
        var info = reader.ReadMapInfo();
        change(info);
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(info);
        }

        OnDisk.Write([(MapInfo.FileName, stream.ToArray())]);
    }

    private object Placed(string kind, string typeId, int owner, int x = 0, int y = 0) =>
        new { kind, typeId, owner, overlap = true, spots = new[] { new { x = _start.X + x, y = _start.Y + y } } };

    private object Rock(int x, int y) => new
    {
        stroke = ++_edits, tool = "paint", points = new[] { new { x = _start.X + x, y = _start.Y + y } }, brush = new { shape = "square", size = 1, strength = 1 }, tile = "Lrok", cliffType = 0,
    };
}
