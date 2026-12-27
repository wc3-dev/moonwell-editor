using System.Text;
using System.Text.Json;
using MoonwellEditor.Files;

namespace MoonwellEditor.Core.Tests;

/// <summary>A trigger that uses something on the map which gets another name in the script.</summary>
public sealed class RenamedThingsTests
{
    [InstallFact]
    public Task It_follows_a_region() => Follows(
        async page =>
        {
            var number = (await page.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 128, top = 128, name = "Old" })).GetInt32();
            return ("gg_rct_Old", () => page.Ask("terrain.setRegion", new { number, name = "New" }));
        },
        "MoveRectToLoc",
        "p0",
        "gg_rct_New",
        "New <gen>");

    [InstallFact]
    public Task It_follows_a_camera() => Follows(
        async page =>
        {
            var number = (await page.Ask("terrain.setCamera", new { x = 0, y = 0, name = "Old" })).GetInt32();
            return ("gg_cam_Old", () => page.Ask("terrain.setCamera", new { number, name = "New" }));
        },
        "CameraSetupApplyForPlayer",
        "p1",
        "gg_cam_New",
        "New <gen>");

    [InstallFact]
    public Task It_follows_a_unit_of_another_type() => Follows(
        async page =>
        {
            var spots = new[] { new { x = 0, y = 0 } };
            var number = (await page.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots }))[0].GetInt32();
            return (
                (await page.Ask("terrain.properties", new { numbers = new[] { number } })).GetProperty("shown").GetProperty("ref").GetString()!,
                () => page.Ask("terrain.replaceThings", new { kind = "unit", from = "hfoo", to = "hrif", swap = false, vary = false }));
        },
        "KillUnit",
        "p0",
        "gg_unit_hrif_0001",
        "Rifleman 0001 <gen>");

    [InstallFact]
    public async Task A_region_that_a_save_as_left_out_of_the_script_gets_in_once_the_code_fits()
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var folder = TempMap.Of(null);
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var number = (await page.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 128, top = 128, name = "Old" })).GetInt32();
        var id = (await page.Ask("triggers.add", new { kind = "script", parent = 0 })).GetInt32();
        await page.Ask("triggers.setCode", new { id, code = "function Mine()\nRemoveRect(gg_rct_Old)\nend" });
        await page.Ask("map.save");

        await page.Ask("terrain.setRegion", new { number, name = "New" });
        await page.Ask("map.saveAs", new { path = Path.Combine(folder.Folder, "second.w3x") });
        await page.Ask("triggers.setCode", new { id, code = "function Mine()\nRemoveRect(gg_rct_New)\nend" });

        Assert.Equal("", (await page.Ask("map.save")).GetProperty("note").GetString());
    }

    // Puts something on the map, uses it in a trigger, and gives it another name.
    private static async Task Follows(
        Func<Page, Task<(string Name, Func<Task> Rename)>> put, string function, string parameter, string renamed, string shown)
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var (name, rename) = await put(page);
        var trigger = (await page.Ask("triggers.add", new { kind = "trigger", parent = 0 })).GetInt32();
        var action = (await page.Ask("triggers.addFunction", new { trigger, place = new { }, kind = "action", name = function })).GetString();
        var path = $"{action}/{parameter}";
        await page.Ask("triggers.setParameter", new { trigger, path, kind = "variable", value = name });
        if (function == "MoveRectToLoc")
        {
            await page.Ask("triggers.setPoint", new { trigger, path = $"{action}/p1", x = 0, y = 0 });
        }

        Assert.Equal("", await Save());
        Assert.Contains(name, Script());

        await rename();

        Assert.Equal((renamed, shown), await Held());
        Assert.Equal("", await Save());
        Assert.DoesNotContain(name, Script());
        Assert.Matches($@"\b{renamed} = ", Script());
        Assert.Matches($@"[(,] ?{renamed}\b", Script());

        await page.Ask("map.undo");
        Assert.Equal(name, (await Held()).Value);
        await page.Ask("map.redo");
        Assert.Equal(renamed, (await Held()).Value);

        async Task<string> Save() => (await page.Ask("map.save")).GetProperty("note").GetString()!;
        string Script() => Encoding.UTF8.GetString(MapStore.Open(files.Map).Read("war3map.lua")!);
        async Task<(string Value, string Text)> Held()
        {
            var used = (await page.Ask("triggers.trigger", new { id = trigger })).GetProperty("actions")[0].GetProperty("sentence")
                .EnumerateArray()
                .Select(part => part.TryGetProperty("parameter", out var held) ? held : default)
                .Single(held => held.ValueKind == JsonValueKind.Object && held.GetProperty("path").GetString() == path);
            return (used.GetProperty("value").GetString()!, used.GetProperty("text").GetString()!);
        }
    }
}
