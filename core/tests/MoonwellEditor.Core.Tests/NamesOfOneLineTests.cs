using System.Text;
using MoonwellEditor.Files;

namespace MoonwellEditor.Core.Tests;

public sealed class NamesOfOneLineTests
{
    // War3Net writes no text with a NUL in it, so one that is taken would keep the map from being saved.
    [Theory]
    [InlineData("terrain.setRegion")]
    [InlineData("terrain.setCamera")]
    [InlineData("terrain.setTables")]
    public async Task A_name_with_a_NUL_is_refused_and_the_map_can_be_saved(string command)
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        await Give(page, command, command switch
        {
            "terrain.setRegion" => new { left = 0, bottom = 0, right = 128, top = 128, name = "Camp\0Two" },
            "terrain.setCamera" => new { x = 0, y = 0, name = "Camp\0Two" },
            _ => Groups("Camp\0Two"),
        });

        await page.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 128, top = 128, name = "Another" });
        Assert.NotEmpty((await page.Ask("map.save")).GetProperty("written").EnumerateArray());
    }

    // The script has a group's name in a comment, which ends with the line: the rest would be code.
    [Fact]
    public async Task A_line_break_in_a_groups_name_does_not_reach_the_script()
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        await Give(page, "terrain.setTables", Groups("Camp\nTwo"));

        Assert.Equal("", (await page.Ask("map.save")).GetProperty("note").GetString());
        Assert.DoesNotContain("Two", Script(files).Split('\n').Select(line => line.Trim()));
    }

    // The script plays a region's sound by the variable of that name.
    [Fact]
    public async Task A_region_has_only_a_sound_of_the_maps()
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        Assert.Empty((await page.Ask("terrain.sounds")).EnumerateArray());

        await Give(page, "terrain.setRegion", new { left = 0, bottom = 0, right = 128, top = 128, name = "Camp", sound = "gg_snd_Waterfall" });
        await page.Ask("map.save");

        Assert.DoesNotContain("gg_snd_Waterfall", Script(files));
    }

    private static object Groups(string name) => new
    {
        items = Array.Empty<object>(),
        groups = new[] { new { number = 0, name, positions = new[] { "unit" }, lines = new[] { new { percent = 100, ids = new[] { "hfoo" } } } } },
    };

    private static string Script(TempMap files) => Encoding.UTF8.GetString(MapStore.Open(files.Map).Read("war3map.lua")!);

    // Sends what may be refused; a "failed" is no refusal.
    private static async Task Give(Page page, string command, object args)
    {
        try
        {
            await page.Ask(command, args);
        }
        catch (InvalidOperationException refused) when (!refused.Message.Contains("\"failed\"", StringComparison.Ordinal))
        {
        }
    }
}
