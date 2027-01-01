using MoonwellEditor.Files;

namespace MoonwellEditor.Core.Tests;

/// <summary>A map that gets another data version, and its script.</summary>
public sealed class OtherDataVersionTests : IDisposable
{
    private readonly TempMap _files = TempMap.Of(null);
    private readonly Page _page = new(Page.OfInstall);

    private string MapPath => Path.Combine(_files.Root, "made.w3x");

    public void Dispose()
    {
        _page.Dispose();
        _files.Dispose();
    }

    [InstallTheory]
    [InlineData("dataVersion", "0")]
    [InlineData("dataVersion", "1")]
    [InlineData("dataSet", "1")]
    [InlineData("dataSet", "2")]
    public async Task What_is_placed_after_another_data_version_was_chosen_is_in_the_script(string field, string value)
    {
        await Made();
        await Place("item", "ratf", 27, 0);
        Assert.DoesNotContain("script", await Save(), StringComparison.Ordinal);
        Assert.Contains("'ratf'", Script(), StringComparison.Ordinal);

        await _page.Ask("mapSettings.set", new { sheet = "options", values = new[] { new { field, level = 0, value } } });
        await Place("unit", "hfoo", 0, 256);
        var note = await Save();

        Assert.True(Script().Contains("'hfoo'", StringComparison.Ordinal), $"The footman is not in the script: {note}");
    }

    [InstallTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_script_gets_it_with_a_later_save_also_once_the_map_was_opened_anew(bool saved)
    {
        await Made();
        await Place("item", "ratf", 27, 0);
        await Save();
        await _page.Ask("mapSettings.set", new { sheet = "options", values = new[] { new { field = "dataVersion", level = 0, value = "0" } } });
        if (saved)
        {
            await Save();
        }

        await Place("unit", "hfoo", 0, 256);
        await Save();

        await _page.Ask("map.open", new { path = MapPath });
        Assert.Equal("[]", (await _page.Ask("map.save")).GetProperty("written").GetRawText());
        await Place("unit", "hkni", 0, 512);
        var note = await Save();

        Assert.True(Script().Contains("'hkni'", StringComparison.Ordinal), $"Neither unit is in the script: {note}");
    }

    // Under Frozen Throne a melee map has other standard values, and the save that takes its mark makes the script by those of after it.
    [InstallTheory]
    [InlineData("terrain.place")]
    [InlineData("triggers.add")]
    [InlineData("objects.create")]
    public async Task The_script_follows_a_melee_map_that_is_none_any_more(string command)
    {
        await Made();
        await _page.Ask("mapSettings.set", new { sheet = "options", values = new[] { new { field = "dataVersion", level = 0, value = "1" } } });
        await Place("item", "ratf", 27, 0);
        Assert.Equal("", await Save());

        await _page.Ask(command, command switch
        {
            "terrain.place" => Placed("unit", "hfoo", 0, 256),
            "triggers.add" => new { kind = "category", parent = 0 },
            _ => new { kind = "unit", baseId = "hfoo", id = (string?)null },
        });
        Assert.StartsWith("The map is no longer a melee map.", await Save(), StringComparison.Ordinal);
        await Place("unit", "hkni", 0, 512);
        Assert.Equal("", await Save());
        Assert.Contains("'hkni'", Script(), StringComparison.Ordinal);

        // And as it becomes one again.
        for (var steps = 0; steps < 2; steps++)
        {
            await _page.Ask("map.undo");
        }

        Assert.Equal("The map counts as a melee map now.", await Save());
        await _page.Ask("map.open", new { path = MapPath });
        await Place("item", "ratc", 27, 768);
        Assert.Equal("", await Save());
        Assert.Contains("'ratc'", Script(), StringComparison.Ordinal);
    }

    [InstallFact]
    public async Task An_undone_change_of_the_data_version_leaves_the_script_as_it_was()
    {
        await Made();
        await Place("item", "ratf", 27, 0);
        await Save();
        var before = Script();

        await _page.Ask("mapSettings.set", new { sheet = "options", values = new[] { new { field = "dataVersion", level = 0, value = "0" } } });
        await Save();
        await _page.Ask("map.undo");

        Assert.Equal("", await Save());
        Assert.Equal(before, Script());
    }

    private async Task Made()
    {
        await _page.Core.Start();
        await _page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Lgrs", cliffLevel = 2, path = MapPath });
        await _page.Ask("map.open", new { path = MapPath });
    }

    private Task Place(string kind, string typeId, int owner, int x) => _page.Ask("terrain.place", Placed(kind, typeId, owner, x));

    private static object Placed(string kind, string typeId, int owner, int x) => new { kind, typeId, owner, spots = new[] { new { x, y = 0 } } };

    private async Task<string> Save() => (await _page.Ask("map.save")).GetProperty("note").GetString()!;

    private string Script() => System.Text.Encoding.UTF8.GetString(MapStore.Open(MapPath).Read("war3map.j")!);
}
