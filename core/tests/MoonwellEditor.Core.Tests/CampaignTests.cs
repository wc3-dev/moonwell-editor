using System.Text;
using System.Text.Json;
using MoonwellEditor.Files;
using MoonwellEditor.Session;
using MoonwellEditor.MapScript;
using War3Net.Build.Info;

namespace MoonwellEditor.Core.Tests;

/// <summary>Campaigns and the maps in them, as the page asks for them.</summary>
public sealed class CampaignTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "campaigns", Guid.NewGuid().ToString("N"));

    public CampaignTests() => Directory.CreateDirectory(_folder);

    private string Saga => Path.Combine(_folder, "Saga.w3n");

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public async Task A_new_campaign_is_as_World_Editor_makes_one()
    {
        using var page = await Started();

        var opened = await page.Ask("map.open", new { path = Saga });

        Assert.True(opened.GetProperty("isCampaign").GetBoolean());
        Assert.Equal("Just another Warcraft III campaign", (await page.Ask("map.current")).GetProperty("state").GetProperty("title").GetString());
        Assert.Empty(opened.GetProperty("problems").EnumerateArray());
        var view = await page.Ask("campaign.view");
        Assert.Equal(JsonValueKind.Null, view.GetProperty("readOnly").ValueKind);
        Assert.All(view.GetProperty("general").EnumerateArray().Concat(view.GetProperty("screen").EnumerateArray()), field => Assert.False(field.GetProperty("changed").GetBoolean()));
        Assert.Empty(view.GetProperty("maps").EnumerateArray());
        Assert.Equal(["war3campaign.w3f", "war3campaign.wts"], NamesIn(Saga));
        Assert.Equal("mapExists", await page.Refused("newMap.campaign", new { path = Saga }));
    }

    /// <summary>World Editor and the game find them only by a campaign's names.</summary>
    [Fact]
    public async Task What_a_map_has_too_is_saved_by_a_campaigns_names()
    {
        using var page = await Opened();
        await page.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id = "h600" });
        await page.Ask("objects.set", new { kind = "unit", id = "h600", values = new[] { new { field = "unam", level = 0, value = "Guard" } } });
        await page.Ask("mapSettings.set", new { sheet = "constants", values = new[] { new { field = Constant(await page.Ask("mapSettings.sheet", new { sheet = "constants" })), level = 0, value = "7" } } });
        await page.Ask("imports.add", new { files = new[] { new { path = @"war3campImported\Cover.tga", source = Put("Cover.tga", [1, 2, 3]) } } });

        await page.Ask("map.save");

        Assert.Equal(
            [@"war3campImported\Cover.tga", "war3campaign.imp", "war3campaign.w3f", "war3campaign.w3u", "war3campaign.wts", "war3campaignMisc.txt", "war3campaignSkin.w3u"],
            NamesIn(Saga));
        Assert.Equal(@"war3campImported\", (await page.Ask("imports.list")).GetProperty("folder").GetString());
        await page.Ask("map.reload");
        Assert.Contains((await page.Ask("objects.tree", new { kind = "unit" })).EnumerateArray(), unit => unit.GetProperty("name").GetString() == "Guard");
        Assert.False((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
    }

    [Fact]
    public async Task Its_settings_are_in_its_file()
    {
        using var page = await Opened();

        await page.Ask("campaign.set", new
        {
            values = new object[]
            {
                new { field = "name", level = 0, value = "The Long Way" },
                new { field = "variableDifficulty", level = 0, value = "1" },
                new { field = "imageFile", level = 0, value = @"war3campImported\Cover.tga" },
                new { field = "background", level = 0, value = "3" },
                new { field = "cursor", level = 0, value = "2" },
                new { field = "soundFile", level = 0, value = @"war3campImported\Loop.mp3" },
                new { field = "fog", level = 0, value = "1" },
                new { field = "fogStyle", level = 0, value = "2" },
                new { field = "fogColor", level = 0, value = "#102030" },
            },
        });
        await page.Ask("map.save");

        var info = InfoOf(Saga);
        Assert.Equal("TRIGSTR_001", info.CampaignName);
        Assert.Contains("The Long Way", Encoding.UTF8.GetString(MapArchive.Open(Saga).Read("war3campaign.wts")!), StringComparison.Ordinal);
        Assert.Equal(CampaignFlags.VariableDifficultyLevels, info.CampaignFlags);
        Assert.Equal((@"war3campImported\Cover.tga", 3, "", CampaignRace.Undead), (info.MinimapPath, info.CampaignBackgroundNumber, info.BackgroundScreenPath, info.Race));
        Assert.Equal((-1, @"war3campImported\Loop.mp3"), (info.AmbientSoundNumber, info.AmbientSoundPath));
        Assert.Equal((FogStyle.Exponential2, 5000, (byte)0x20), (info.FogStyle, info.FogEndZ, info.FogColor.G));
        Assert.True((await page.Ask("map.undo")).GetBoolean());
        Assert.Equal("Just another Warcraft III campaign", ValueOf(await page.Ask("campaign.view"), "general", "name"));
        await page.Ask("campaign.set", new { values = new[] { new { field = "fog", level = 0, value = "0" } } });
        Assert.DoesNotContain((await page.Ask("campaign.view")).GetProperty("screen").EnumerateArray(), field => field.GetProperty("id").GetString() == "fogStyle");
        Assert.Equal("noSetting", await page.Refused("campaign.set", new { values = new[] { new { field = "other", level = 0, value = "1" } } }));
        Assert.Equal("badValue", await page.Refused("campaign.set", new { values = new[] { new { field = "cursor", level = 0, value = "9" } } }));
    }

    /// <summary>As World Editor 3.0.1 does at each save of a campaign that was changed (seen, 2027-01-01).</summary>
    [Fact]
    public async Task Each_save_that_changes_something_counts_the_version_up()
    {
        using var page = await Opened();
        await page.Ask("map.save");
        Assert.Equal((1, "1"), await Versions());

        // Of another part of the campaign, before anything of its own file is changed.
        await page.Ask("imports.add", new { files = new[] { new { path = @"war3campImported\Cover.tga", source = Put("Cover.tga", [1, 2, 3]) } } });
        await page.Ask("map.save");
        Assert.Equal((2, "2"), await Versions());

        await page.Ask("campaign.set", new { values = new[] { new { field = "name", level = 0, value = "The Long Way" } } });
        Assert.Equal("2", (await Versions()).Shown);
        await page.Ask("map.save");
        Assert.Equal((3, "3"), await Versions());
        await page.Ask("map.save");
        Assert.Equal((3, "3"), await Versions());

        // It is no edit: none to undo, and none that is not saved.
        Assert.False((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
        await page.Ask("map.undo");
        await page.Ask("map.undo");
        Assert.Equal("Just another Warcraft III campaign", ValueOf(await page.Ask("campaign.view"), "general", "name"));
        await page.Ask("map.save");
        Assert.Equal((4, "4"), await Versions());
        await page.Ask("campaign.addButton");
        await page.Ask("map.save");
        Assert.Equal((5, "5"), await Versions());

        var copy = Path.Combine(_folder, "Copy.w3n");
        await page.Ask("campaign.addButton");
        await page.Ask("map.saveAs", new { path = copy });
        Assert.Equal((5, 6), (InfoOf(Saga).CampaignVersion, InfoOf(copy).CampaignVersion));

        async Task<(int Saved, string Shown)> Versions() =>
            (InfoOf(Saga).CampaignVersion, (await page.Ask("campaign.view")).GetProperty("facts")[0].GetProperty("value").GetString()!);
    }

    [Fact]
    public async Task Its_settings_follow_a_file_that_gets_another_name()
    {
        using var page = await Opened();
        var names = new[] { "Cover.tga", "Back.mdx", "Loop.mp3" };
        await page.Ask("imports.add", new { files = names.Select(name => new { path = @"war3campImported\" + name, source = Put(name, [1, 2, 3]) }) });
        await page.Ask("campaign.set", new
        {
            values = new[] { ("imageFile", "Cover.tga"), ("backgroundFile", "Back.mdx"), ("soundFile", "Loop.mp3") }
                .Select(each => new { field = each.Item1, level = 0, value = @"war3campImported\" + each.Item2 }),
        });

        await page.Ask("imports.move", new { files = names.Select(name => new { path = @"war3campImported\" + name, name = @"Menu\" + name }) });
        await page.Ask("map.save");

        var info = InfoOf(Saga);
        Assert.Equal((@"Menu\Cover.tga", @"Menu\Back.mdx", @"Menu\Loop.mp3"), (info.MinimapPath, info.BackgroundScreenPath, info.AmbientSoundPath));
    }

    [Fact]
    public async Task A_campaign_that_another_program_changed_is_not_saved_over()
    {
        using var page = await Opened();
        await page.Ask("campaign.addButton");
        var info = InfoOf(Saga);
        info.CampaignBackgroundNumber = 2;
        MapStore.Open(Saga).Write([(CampaignFile.FileName, CampaignFile.Bytes(info))]);

        Assert.Equal("changedOnDisk", await page.Refused("map.save"));
        Assert.Equal(2, InfoOf(Saga).CampaignBackgroundNumber);
    }

    /// <summary>A file of an older format has no place for some settings: what World Editor would give those is not left at 0.</summary>
    [Fact]
    public async Task A_setting_of_a_newer_format_makes_the_file_one_with_what_it_has()
    {
        using var page = await Started();
        var old = InfoOf(Saga);
        (old.FormatVersion, old.FogStyle) = (CampaignInfoFormatVersion.v1, FogStyle.Linear);

        // Only whether it is shown counts in such a file.
        old.MapButtons.Add(new CampaignMapButton { IsVisibleInitially = 7, Chapter = "", Title = "", MapFilePath = "" });
        MapStore.Open(Saga).Write([(CampaignFile.FileName, CampaignFile.Bytes(old))]);
        await page.Ask("map.open", new { path = Saga });

        await page.Ask("campaign.set", new { values = new[] { new { field = "cursor", level = 0, value = "2" } } });
        await page.Ask("map.save");
        Assert.Equal((CampaignInfoFormatVersion.v1, 7), (InfoOf(Saga).FormatVersion, InfoOf(Saga).MapButtons.Single().IsVisibleInitially));

        await page.Ask("campaign.set", new { values = new[] { new { field = "fogHeightEnd", level = 0, value = "70" } } });
        await page.Ask("map.save");
        var info = InfoOf(Saga);
        Assert.Equal(CampaignInfoFormatVersion.v3, info.FormatVersion);
        Assert.Equal(1, info.MapButtons.Single().IsVisibleInitially);
        Assert.Equal((70, 10000, 10000, 1), (info.FogHeightEnd, info.FogLinearStart, info.FogLinearEnd, info.FogMaxOpacity));
    }

    [Fact]
    public async Task Maps_come_with_the_campaign_and_buttons_open_them()
    {
        using var page = await Opened();
        var (one, two) = (NewMap("One.w3x"), NewMap("Two.w3x", lua: true));

        var added = await page.Ask("campaign.addMaps", new { files = new[] { one, two, one, Put("Not a map.w3x", [1, 2, 3]), Saga } });
        Assert.Equal(["One.w3x", "Two.w3x"], added.GetProperty("added").EnumerateArray().Select(name => name.GetString()));
        Assert.Equal([true, false, false], added.GetProperty("left").EnumerateArray().Select(left => left.GetProperty("taken").GetBoolean()));
        Assert.Equal(0, (await page.Ask("campaign.addButton")).GetInt32());
        Assert.Equal(1, (await page.Ask("campaign.addButton")).GetInt32());
        await page.Ask("campaign.setButton", new { button = 1, chapter = "Chapter Two", title = "The Pass", visible = false, cinematic = true });
        await page.Ask("campaign.moveButton", new { button = 1, to = 0 });
        await page.Ask("campaign.moveMap", new { map = "two.w3x", to = 0 });
        await page.Ask("campaign.renameMap", new { map = "Two.w3x", name = "Pass" });
        await page.Ask("map.save");

        var info = InfoOf(Saga);
        Assert.Equal(["Pass.w3x", "One.w3x"], info.Maps.Select(map => map.MapFilePath));
        Assert.Equal([("Pass.w3x", 2), ("One.w3x", 1)], info.MapButtons.Select(button => (button.MapFilePath, button.IsVisibleInitially)));
        Assert.Equal(File.ReadAllBytes(two), MapArchive.Open(Saga).Read("Pass.w3x"));
        Assert.Empty(ImportList.Paths(MapArchive.Open(Saga).Read("war3campaign.imp")));
        Assert.Empty((await page.Ask("imports.list")).GetProperty("files").EnumerateArray());
        var view = await page.Ask("campaign.view");
        Assert.Equal(["The Pass", "Untitled Button"], view.GetProperty("buttons").EnumerateArray().Select(button => button.GetProperty("title").GetString()));
        Assert.Equal([1, 1], view.GetProperty("maps").EnumerateArray().Select(map => map.GetProperty("buttons").GetInt32()));

        await page.Ask("campaign.removeMap", new { map = "Pass.w3x" });
        view = await page.Ask("campaign.view");
        Assert.True(view.GetProperty("buttons")[0].GetProperty("missing").GetBoolean());
        Assert.Equal("noCampaignMap", await page.Refused("campaign.setButton", new { button = 1, map = "Pass.w3x" }));
        Assert.Equal("noButton", await page.Refused("campaign.removeButton", new { button = 2 }));
        await page.Ask("map.undo");
        var copy = Path.Combine(_folder, "Exported.w3x");
        await page.Ask("campaign.exportMap", new { map = "Pass.w3x", file = copy });
        Assert.Equal(File.ReadAllBytes(two), File.ReadAllBytes(copy));
        await page.Ask("campaign.replaceMap", new { map = "Pass.w3x", file = one });
        await page.Ask("map.save");
        Assert.Equal(File.ReadAllBytes(one), MapArchive.Open(Saga).Read("Pass.w3x"));
    }

    /// <summary>
    /// The map's file has only what is other in it, as in campaigns that World Editor has made (seen in one with 12 maps, 2026-12-31).
    /// </summary>
    [Fact]
    public async Task A_map_in_a_campaign_has_its_objects_and_changes_them_for_itself()
    {
        using var page = await Opened();
        await page.Ask("campaign.addMaps", new { files = new[] { NewMap("One.w3x") } });
        await page.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id = "h600" });
        await Set(page, "h600", "unam", "Guard");
        await Set(page, "h600", "uhpm", "500");
        await Set(page, "hfoo", "uhpm", "300");
        await page.Ask("imports.add", new { files = new[] { new { path = @"war3campImported\Cover.tga", source = Put("Cover.tga", [1, 2, 3]) } } });
        await page.Ask("map.save");
        var before = MapArchive.Open(Saga).Read("war3campaign.w3u");

        var inside = (await page.Ask("campaign.view")).GetProperty("maps")[0].GetProperty("path").GetString()!;
        var opened = await page.Ask("map.open", new { path = inside });

        Assert.Equal((Saga, "One.w3x", false), (opened.GetProperty("campaign").GetString(), opened.GetProperty("name").GetString(), opened.GetProperty("isCampaign").GetBoolean()));
        var guard = (await page.Ask("objects.tree", new { kind = "unit" })).EnumerateArray().Single(unit => unit.GetProperty("id").GetString() == "h600");
        Assert.Equal(("Guard", "Campaign", false), (guard.GetProperty("name").GetString(), guard.GetProperty("path")[0].GetString(), guard.GetProperty("changed").GetBoolean()));
        Assert.Equal(("500", "500", false), await Field(page, "h600", "uhpm"));
        Assert.Equal(("300", "300", false), await Field(page, "hfoo", "uhpm"));
        Assert.Equal("ofCampaign", await page.Refused("objects.delete", new { kind = "unit", id = "h600" }));
        Assert.False((await page.Ask("map.save")).GetProperty("written").EnumerateArray().Any());

        await Set(page, "h600", "uhpm", "900");
        await Set(page, "hfoo", "umvs", "111");
        Assert.Equal(("900", "500", true), await Field(page, "h600", "uhpm"));
        await page.Ask("map.save");
        await page.Ask("map.save");
        var store = MapStore.Open(Saga);
        Assert.Equal(before, MapArchive.Open(Saga).Read("war3campaign.w3u"));
        var alone = Path.Combine(_folder, "Alone.w3x");
        File.WriteAllBytes(alone, store.Read("One.w3x")!);
        var units = Moonwell.MapFiles.ObjectFile.ReadExact(Moonwell.GameData.Kind.Unit, MapStore.Open(alone).Read("war3map.w3u")!, "");
        Assert.Equal(["h600: uhpm", "hfoo: umvs"], units.Custom.Concat(units.Original).Select(entry => $"{(entry.Id == "" ? entry.BaseId : entry.Id)}: {string.Join(' ', entry.Mods.Select(mod => mod.Field))}"));

        await page.Ask("map.reload");
        Assert.Equal(("900", "500", true), await Field(page, "h600", "uhpm"));
        Assert.Equal(1, (await page.Ask("objects.reset", new { kind = "unit", id = "h600" })).GetInt32());
        Assert.Equal(("500", "500", false), await Field(page, "h600", "uhpm"));
        await page.Ask("map.save");
        await Set(page, "h600", "uhpm", "900");

        var path = Path.Combine(_folder, "Copy.w3x");
        var saved = await page.Ask("map.saveAs", new { path });
        Assert.Contains("campaign", saved.GetProperty("note").GetString(), StringComparison.Ordinal);
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("map").GetProperty("campaign").ValueKind);
        Assert.Equal("900", (await Field(page, "h600", "uhpm")).Value);
        Assert.Contains((await page.Ask("objects.tree", new { kind = "unit" })).EnumerateArray(), unit => unit.GetProperty("name").GetString() == "Guard" && unit.GetProperty("path")[0].GetString() == "Custom");
        Assert.Equal([@"war3campImported\Cover.tga"], (await page.Ask("imports.list")).GetProperty("files").EnumerateArray().Select(file => file.GetProperty("path").GetString()));
    }

    /// <summary>A unit of the map's whose id the campaign has too, for one made from another unit, with one value that is the same.</summary>
    [Fact]
    public async Task A_maps_own_object_keeps_its_values_where_the_campaign_has_another_by_its_id()
    {
        using var page = await Opened();
        var map = NewMap("One.w3x");
        await page.Ask("map.open", new { path = map });
        foreach (var (id, life) in new[] { ("h600", "900"), ("h601", "100") })
        {
            await page.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id });
            await Set(page, id, "uhpm", life);
        }

        await page.Ask("map.save");
        await page.Ask("map.open", new { path = Saga });
        await page.Ask("campaign.addMaps", new { files = new[] { map } });
        await page.Ask("objects.create", new { kind = "unit", baseId = "Hpal", id = "h600" });
        await Set(page, "h600", "uhpm", "900");
        await Set(page, "h600", "umvs", "111");
        await page.Ask("map.save");
        await page.Ask("map.open", new { path = Inside("One.w3x") });

        var unit = (await page.Ask("objects.tree", new { kind = "unit" })).EnumerateArray().Single(each => each.GetProperty("id").GetString() == "h600");
        Assert.Equal(("hfoo", "Custom", true), (unit.GetProperty("baseId").GetString(), unit.GetProperty("path")[0].GetString(), unit.GetProperty("changed").GetBoolean()));
        var (_, standard, _) = await Field(page, "hfoo", "uhpm");
        Assert.Equal(("900", standard, true), await Field(page, "h600", "uhpm"));
        Assert.False((await Field(page, "h600", "umvs")).Changed);

        await Set(page, "h601", "uhpm", "200");
        await page.Ask("map.save");
        await page.Ask("map.reload");
        Assert.Equal(("900", standard, true), await Field(page, "h600", "uhpm"));

        // It goes back to the game's values and not to the campaign's, and can be deleted.
        await page.Ask("objects.reset", new { kind = "unit", id = "h600" });
        Assert.Equal((standard, standard, false), await Field(page, "h600", "uhpm"));
        await Set(page, "h600", "uhpm", "900");
        await page.Ask("objects.set", new { kind = "unit", id = "h600", values = new[] { new { field = "uhpm", level = 0, value = (string?)null } } });
        Assert.Equal((standard, standard, false), await Field(page, "h600", "uhpm"));
        await page.Ask("objects.delete", new { kind = "unit", id = "h600" });
    }

    [Fact]
    public async Task It_stays_open_beside_its_map_with_the_edits_of_each()
    {
        using var page = await WithMap("One.w3x");
        await Set(page, "hfoo", "uhpm", "300");

        // What is not saved of the campaign is no reason to keep a map from being opened.
        await page.Ask("map.open", new { path = Inside("One.w3x") });
        await page.Ask("imports.add", new { files = new[] { new { path = "Rock.mdx", source = Put("Rock.mdx", [1, 2, 3]) } } });
        await page.Ask("map.save");
        await Set(page, "hfoo", "umvs", "111");
        var now = await page.Ask("map.current");
        Assert.Equal(("One.w3x", "Saga.w3n"), (NameOf(now), NameOf(now.GetProperty("beside"))));
        Assert.Equal("unsaved", await page.Refused("map.open", new { path = NewMap("Other.w3x") }));

        var shown = await page.Ask("map.show", new { campaign = true });
        Assert.Equal((JsonValueKind.Null, ""), (shown.GetProperty("readAgain").ValueKind, shown.GetProperty("note").GetString()));
        Assert.Equal("300", (await Field(page, "hfoo", "uhpm")).Value);
        Assert.NotEqual("111", (await Field(page, "hfoo", "umvs")).Value);
        Assert.Empty((await page.Ask("imports.list")).GetProperty("files").EnumerateArray());

        // The page may still be drawing the map.
        Assert.Equal([1, 2, 3], (await page.Core.File("/assets/file", "?path=Rock.mdx&exact=true"))?.Bytes);
        await page.Ask("map.undo");
        Assert.False((await Field(page, "hfoo", "uhpm")).Changed);
        Assert.False((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
        Assert.True(page.Core.Dirty);

        await page.Ask("map.show", new { campaign = false });
        Assert.Equal("111", (await Field(page, "hfoo", "umvs")).Value);
        await page.Ask("map.undo");
        Assert.NotEqual("111", (await Field(page, "hfoo", "umvs")).Value);
        Assert.False(page.Core.Dirty);
    }

    /// <summary>A map is a file of the campaign's archive, which has one stamp for all of them.</summary>
    [Fact]
    public async Task Each_is_saved_after_the_other()
    {
        using var page = await WithMap("One.w3x");
        await page.Ask("campaign.exportMap", new { map = "One.w3x", file = Path.Combine(_folder, "Before.w3x") });
        await page.Ask("campaign.addButton");
        var before = await VersionOfImports();

        await page.Ask("map.open", new { path = Inside("One.w3x") });
        await Set(page, "hfoo", "uhpm", "300");
        await page.Ask("map.save");
        await Set(page, "hfoo", "uhpm", "400");
        await page.Ask("map.show", new { campaign = true });
        Assert.NotEqual(before, await VersionOfImports());
        await page.Ask("map.save");
        await page.Ask("campaign.addButton");
        await page.Ask("map.show", new { campaign = false });
        await page.Ask("map.save");
        await page.Ask("map.show", new { campaign = true });
        await page.Core.Save();

        Assert.False(page.Core.Dirty);
        Assert.Equal(2, InfoOf(Saga).MapButtons.Count);
        await page.Ask("map.show", new { campaign = false });
        await page.Ask("map.reload");
        Assert.Equal("400", (await Field(page, "hfoo", "uhpm")).Value);

        async Task<int> VersionOfImports() => (await page.Ask("map.current")).GetProperty("state").GetProperty("parts").GetProperty("imports").GetProperty("version").GetInt32();
    }

    [Fact]
    public async Task A_window_that_closes_saves_both()
    {
        using var page = await WithMap("One.w3x");
        await page.Ask("campaign.addButton");
        await page.Ask("map.open", new { path = Inside("One.w3x") });
        await Set(page, "hfoo", "uhpm", "300");

        await page.Core.Save();

        Assert.False(page.Core.Dirty);
        Assert.Single(InfoOf(Saga).MapButtons);
        await page.Ask("map.reload");
        Assert.Equal("300", (await Field(page, "hfoo", "uhpm")).Value);
    }

    /// <summary>The map is saved by the campaign's objects that it was opened with: those of now would become changes of its own.</summary>
    [Fact]
    public async Task Its_map_has_its_new_objects_and_files_once_it_is_saved()
    {
        using var page = await WithMap("One.w3x");
        await Set(page, "hfoo", "uhpm", "300");
        await page.Ask("map.save");
        await page.Ask("map.open", new { path = Inside("One.w3x") });

        await ChangeCampaign("350");
        var shown = await page.Ask("map.show", new { campaign = false });
        Assert.Equal("One.w3x", NameOf(shown.GetProperty("readAgain")));
        Assert.Equal(("350", "350", false), await Field(page, "hfoo", "uhpm"));

        await Set(page, "hfoo", "umvs", "111");
        await ChangeCampaign("400");
        shown = await page.Ask("map.show", new { campaign = false });
        Assert.Equal(JsonValueKind.Null, shown.GetProperty("readAgain").ValueKind);
        Assert.Contains("campaign", shown.GetProperty("note").GetString(), StringComparison.Ordinal);
        await page.Ask("map.save");
        await page.Ask("map.reload");
        Assert.Equal(("400", "400", false), await Field(page, "hfoo", "uhpm"));
        Assert.Equal("111", (await Field(page, "hfoo", "umvs")).Value);

        await page.Ask("map.show", new { campaign = true });
        await page.Ask("campaign.addButton");
        await page.Ask("map.save");
        Assert.Equal(JsonValueKind.Null, (await page.Ask("map.show", new { campaign = false })).GetProperty("readAgain").ValueKind);
        await page.Ask("map.show", new { campaign = true });
        await page.Ask("imports.add", new { files = new[] { new { path = @"war3campImported\Cover.tga", source = Put("Cover.tga", [1, 2, 3]) } } });
        await page.Ask("map.save");
        Assert.Equal("One.w3x", NameOf((await page.Ask("map.show", new { campaign = false })).GetProperty("readAgain")));

        async Task ChangeCampaign(string life)
        {
            await page.Ask("map.show", new { campaign = true });
            await Set(page, "hfoo", "uhpm", life);
            await page.Ask("map.save");
        }
    }

    [Fact]
    public async Task A_map_that_is_open_keeps_its_place_in_the_campaign()
    {
        using var page = await WithMap("One.w3x");
        await page.Ask("campaign.renameMap", new { map = "One.w3x", name = "First" });
        await page.Ask("map.save");
        await page.Ask("map.open", new { path = Inside("First.w3x") });
        await page.Ask("map.show", new { campaign = true });

        Assert.Equal("mapIsOpen", await page.Refused("campaign.renameMap", new { map = "first.w3x", name = "Other" }));
        Assert.Equal("mapIsOpen", await page.Refused("campaign.removeMap", new { map = "First.w3x" }));
        Assert.Equal("mapIsOpen", await page.Refused("campaign.replaceMap", new { map = "First.w3x", file = NewMap("Other.w3x") }));
        await page.Ask("map.undo");
        Assert.Equal("openBeside", await page.Refused("map.save"));

        await page.Ask("map.show", new { campaign = false });
        await Set(page, "hfoo", "uhpm", "300");
        Assert.Equal("unsaved", await page.Refused("map.close"));
        await page.Ask("map.close", new { discard = true });
        Assert.Equal("noMap", await page.Refused("map.save"));
        Assert.Equal("noMap", await page.Refused("map.show", new { campaign = false }));
        await page.Ask("map.show", new { campaign = true });
        await page.Ask("map.save");
        Assert.Equal(["One.w3x"], InfoOf(Saga).Maps.Select(map => map.MapFilePath));
        await page.Ask("map.close");
        Assert.Equal(JsonValueKind.Null, (await page.Ask("map.current")).ValueKind);
    }

    [Fact]
    public async Task A_map_that_is_open_has_no_campaign_to_edit()
    {
        using var page = await Started();
        await page.Ask("map.open", new { path = NewMap("One.w3x") });

        Assert.NotEqual(JsonValueKind.Null, (await page.Ask("campaign.view")).GetProperty("readOnly").ValueKind);
        Assert.Equal("noCampaign", await page.Refused("campaign.addButton"));
    }

    /// <summary>Their files are not kept as they were opened, so another one would have the other program's in it.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task What_another_program_has_changed_is_not_saved_as_another_one_either(bool isMap)
    {
        using var page = await WithMap("One.w3x");
        var open = isMap ? Inside("One.w3x") : Saga;
        await page.Ask("map.open", new { path = open });
        await page.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id = "h600" });
        var map = page.Core.Subjects.OfType<MapSubject>().Single().Need();
        map.Remember();
        Assert.False(map.Remembers);
        using (var other = new Page())
        {
            await other.Core.Start();
            await other.Ask("map.open", new { path = open });
            await other.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id = "h601" });
            await other.Ask("map.save");
        }

        var path = Path.Combine(_folder, isMap ? "Other.w3x" : "Other.w3n");
        Assert.Equal("changedOnDisk", await page.Refused("map.saveAs", new { path }));
        Assert.False(File.Exists(path));
        Assert.Equal("changedOnDisk", await page.Refused("map.save"));
    }

    private static string? NameOf(JsonElement map) => map.GetProperty("map").GetProperty("name").GetString();

    private string Inside(string map) => MapInCampaign.PathOf(Saga, map);

    private static string Constant(JsonElement sheet) =>
        sheet.GetProperty("fields").EnumerateArray().First(field => field.GetProperty("type").GetString() == "int").GetProperty("id").GetString()!;

    private static async Task Set(Page page, string id, string field, string value) =>
        await page.Ask("objects.set", new { kind = "unit", id, values = new[] { new { field, level = 0, value } } });

    private static async Task<(string Value, string Base, bool Changed)> Field(Page page, string id, string field)
    {
        var found = (await page.Ask("objects.object", new { kind = "unit", id })).GetProperty("fields").EnumerateArray().Single(each => each.GetProperty("id").GetString() == field);
        return (found.GetProperty("value").GetString()!, found.GetProperty("base").GetString()!, found.GetProperty("changed").GetBoolean());
    }

    private static string? ValueOf(JsonElement view, string group, string field) =>
        view.GetProperty(group).EnumerateArray().Single(each => each.GetProperty("id").GetString() == field).GetProperty("value").GetString();

    private static IEnumerable<string> NamesIn(string archive) =>
        MapArchive.Open(archive).Sizes().Keys.Where(name => name[0] != '(').Order(StringComparer.Ordinal);

    private static CampaignInfo InfoOf(string archive) => CampaignFile.Read(MapArchive.Open(archive).Read(CampaignFile.FileName))!;

    private string NewMap(string name, bool lua = false) => Put(name, BlankMap.Bytes(lua));

    private string Put(string name, byte[] bytes)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private async Task<Page> Started()
    {
        var page = new Page();
        await page.Core.Start();
        await page.Ask("newMap.campaign", new { path = Saga });
        return page;
    }

    // The campaign with one map, all of it saved.
    private async Task<Page> WithMap(string name)
    {
        var page = await Opened();
        await page.Ask("campaign.addMaps", new { files = new[] { NewMap(name) } });
        await page.Ask("map.save");
        return page;
    }

    private async Task<Page> Opened()
    {
        var page = await Started();
        await page.Ask("map.open", new { path = Saga });
        return page;
    }
}
