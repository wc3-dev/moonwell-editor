using War3Net.Build.Environment;
using War3Net.Build.Extensions;

namespace MoonwellEditor.Core.Tests;

/// <summary>What an edit of the imported files or of the light does to the map's terrain, through the messages of a page.</summary>
public sealed class TypesAndTerrainTests
{
    // A rock whose pathing texture is 4 by 4 cells, all of them blocked.
    private const string Rock = "LRrk";

    [InstallFact]
    public async Task The_pathing_follows_an_imported_texture_of_a_placed_type()
    {
        using var map = TempMap.Of("small-terrain");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });
        var none = await Blocked();
        await page.Ask("terrain.place", new { kind = "doodad", typeId = Rock, owner = 0, spots = new[] { new { x = 0, y = 0 } }, overlap = true });
        var own = await Blocked();
        var texture = (await page.Ask("objects.object", new { kind = "doodad", id = Rock })).GetProperty("fields").EnumerateArray()
            .Single(field => field.GetProperty("id").GetString() == "dptx").GetProperty("value").GetString()!;

        await Import(texture, 8);
        var imported = await Blocked();
        await page.Ask("imports.remove", new { paths = new[] { texture } });
        var removed = await Blocked();
        await page.Ask("map.undo");
        var again = await Blocked();
        await Import(texture, 2);
        var replaced = await Blocked();

        Assert.True(own > none, $"{none} {own}");
        Assert.True(imported > own, $"{own} {imported}");
        Assert.Equal((own, imported), (removed, again));
        Assert.True(replaced < own, $"{own} {replaced}");

        async Task<int> Blocked()
        {
            await page.Ask("map.save");
            using var reader = new BinaryReader(File.OpenRead(Path.Combine(map.Folder, MapPathingMap.FileName)));
            return reader.ReadMapPathingMap().Cells.Count(cell => cell.HasFlag(PathingType.Walk));
        }

        // A TGA of 24 bits a pixel, all of them magenta.
        async Task Import(string path, byte size)
        {
            byte[] picture =
            [
                0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, size, 0, size, 0, 24, 0,
                .. Enumerable.Range(0, size * size * 3).Select(at => (byte)(at % 3 == 1 ? 0 : 255)),
            ];
            var upload = (await page.Ask("imports.upload", new { bytes = Convert.ToBase64String(picture) })).GetInt32();
            await page.Ask("imports.add", new { files = new[] { new { path, upload } }, replace = true });
        }
    }

    [Fact]
    public async Task The_minimap_is_old_once_the_map_has_another_light_until_that_is_undone_or_saved()
    {
        using var map = await ScriptedMap.Open();
        Assert.False(await IsOld());

        await map.Page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        Assert.True(await IsOld());
        await map.Page.Ask("map.undo");
        Assert.False(await IsOld());
        await map.Page.Ask("map.redo");
        Assert.True(await IsOld());
        await SaveWithPicture(map);
        Assert.False(await IsOld());
        await map.Page.Ask("map.undo");
        Assert.True(await IsOld());

        async Task<bool> IsOld() => (await map.Page.Ask("terrain.minimapIsOld")).GetBoolean();
    }

    [Fact]
    public async Task The_minimap_is_old_once_a_placed_tree_has_another_model_or_a_picture_is_imported()
    {
        using var map = await ScriptedMap.Open();
        await map.Place("LTlt", kind: "destructable");
        await SaveWithPicture(map);

        await Set("bfil", @"Doodads\Terrain\Other\Other");
        Assert.True(await IsOld());
        await SaveWithPicture(map);
        Assert.False(await IsOld());
        await Set("bnam", "A tree");
        Assert.False(await IsOld());

        await Import("sounds.txt");
        Assert.False(await IsOld());
        await Import("bark.blp");
        Assert.True(await IsOld());

        Task Set(string field, string value) =>
            map.Page.Ask("objects.set", new { kind = "destructable", id = "LTlt", values = new[] { new { field, level = 0, value } } });

        async Task Import(string path)
        {
            var upload = (await map.Page.Ask("imports.upload", new { bytes = "AQ==" })).GetInt32();
            await map.Page.Ask("imports.add", new { files = new[] { new { path, upload } } });
        }

        async Task<bool> IsOld() => (await map.Page.Ask("terrain.minimapIsOld")).GetBoolean();
    }

    // As the page does it: it draws the picture before each save.
    private static async Task SaveWithPicture(ScriptedMap map)
    {
        await map.Page.Ask("terrain.keepMinimap", new { pixels = new byte[256 * 256 * 4] });
        await map.Save();
    }
}
