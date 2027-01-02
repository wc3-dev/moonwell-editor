using System.Diagnostics;
using MoonwellEditor.Files;
using MoonwellEditor.Session;

namespace MoonwellEditor.Core.Tests;

/// <summary>Save As with all parts of a map, once another program has saved the map that is open. That program is a second editor here.</summary>
public sealed class SaveAsAfterAnotherProgramTests : IDisposable
{
    private const string Icon = @"war3mapImported\BTNSword.blp";
    private const string Moved = @"war3mapImported\BTNAxe.blp";

    private readonly TempMap _files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");

    public void Dispose() => _files.Dispose();

    /// <summary>
    /// The script is made from all other files, so it shows whether one of them is the other program's.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_other_map_is_what_it_would_be_had_nobody_changed_this_one(bool folder)
    {
        var (mine, untouched) = (Copy("Mine.w3x", folder), Copy("Untouched.w3x", folder));
        using var page = await Opened(mine);
        await Edit(page);
        using (var other = await Opened(mine))
        {
            await other.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 1, spots = new[] { new { x = 512, y = 512 } } });
            await other.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 256, top = 256, name = "Theirs" });
            await other.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id = "h600" });
            await other.Ask("mapSettings.addForce");
            await Import(other, Icon, [4, 5, 6]);
            await other.Ask("map.save");
        }

        var theirs = Files(mine);
        Assert.Equal("changedOnDisk", await page.Refused("map.save"));

        var saved = await page.Ask("map.saveAs", new { path = At("Copy.w3x") });

        Assert.Contains("none of those changes", saved.GetProperty("note").GetString());
        Assert.Equal(theirs, Files(mine));
        using var control = await Opened(untouched);
        await Edit(control);
        await control.Ask("map.saveAs", new { path = At("Expected.w3x") });
        Assert.Equal(Files(At("Expected.w3x")), Files(At("Copy.w3x")));
        Assert.NotEqual(theirs, Files(At("Copy.w3x")));
    }

    [Fact]
    public async Task An_imported_file_that_is_gone_is_missed_only_while_the_map_has_it()
    {
        var mine = Copy("Mine.w3x", folder: false);
        MapStore.Open(mine).Write([(Icon, [1, 2, 3])]);
        using var page = await Opened(mine);
        await page.Ask("imports.move", new { files = new[] { new { path = Icon, name = Moved } } });
        MapStore.Open(mine).Write([(Icon, null), ("war3map.w3u", [0])]);

        // It is under another name here, and would be lost without a word.
        Assert.Equal("changedOnDisk", await page.Refused("map.saveAs", new { path = At("Copy.w3x") }));
        Assert.False(File.Exists(At("Copy.w3x")));

        await page.Ask("imports.remove", new { paths = new[] { Moved } });
        await page.Ask("map.saveAs", new { path = At("Copy.w3x") });
        Assert.DoesNotContain(Files(At("Copy.w3x")), file => file.Name is Icon or Moved);
    }

    /// <summary>An edit that could not be saved is refused as it is made, and what is only looked at is of the map that is open.</summary>
    [Fact]
    public async Task What_is_first_opened_after_the_change_is_as_it_was()
    {
        var mine = Copy("Mine.w3x", folder: false);
        using var page = await Opened(mine);
        await page.Ask("objects.set", new { kind = "unit", id = "hfoo", values = new[] { new { field = "uhpm", level = 0, value = "500" } } });
        using (var other = await Opened(mine))
        {
            await other.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 1, spots = new[] { new { x = 512, y = 512 } } });
            await other.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id = "h600" });
            await other.Ask("map.save");
        }

        Assert.Equal("changedOnDisk", await page.Refused(
            "terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots = new[] { new { x = 0, y = 0 } } }));
        await page.Ask("map.saveAs", new { path = At("Copy.w3x") });
        Assert.Equal(MapStore.Open(_files.Map).Read("war3mapUnits.doo"), MapStore.Open(At("Copy.w3x")).Read("war3mapUnits.doo"));
    }

    private static async Task Edit(Page page)
    {
        await page.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots = new[] { new { x = 0, y = 0 } } });
        await page.Ask("objects.set", new { kind = "unit", id = "hfoo", values = new[] { new { field = "uhpm", level = 0, value = "500" } } });
        await Import(page, Icon, [1, 2, 3]);
    }

    private static async Task Import(Page page, string path, byte[] bytes)
    {
        var upload = (await page.Ask("imports.upload", new { bytes = Convert.ToBase64String(bytes) })).GetInt32();
        await page.Ask("imports.add", new { files = new[] { new { path, upload } } });
    }

    // A map that is open, once its files are kept: that is a moment after it was opened.
    private static async Task<Page> Opened(string map)
    {
        var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map });
        var subject = page.Core.Subjects.OfType<MapSubject>().Single();
        for (var clock = Stopwatch.StartNew(); !subject.Need().Remembers;)
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), "The map's files are not kept.");
            await Task.Delay(20);
        }

        return page;
    }

    private string At(string name) => Path.Combine(_files.Root, name);

    private string Copy(string name, bool folder)
    {
        MapCopy.Write(MapStore.Open(_files.Map), [], new MapPlace(At(name), folder));
        return At(name);
    }

    private static List<(string Name, string Bytes)> Files(string map) =>
        [.. MapStore.Open(map) is var store ? store.Sizes().Keys.Where(name => !name.StartsWith('('))
            .Order(StringComparer.OrdinalIgnoreCase).Select(name => (name, Convert.ToHexString(store.Read(name)!))) : []];
}
