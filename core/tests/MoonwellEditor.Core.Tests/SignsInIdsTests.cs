namespace MoonwellEditor.Core.Tests;

/// <summary>Objects whose id has a sign, as one that is typed can have: they get into the script as any other.</summary>
public sealed class SignsInIdsTests
{
    [Theory]
    [InlineData("unit", "hfoo", "h'01")]
    [InlineData("unit", "hfoo", @"h\01")]
    [InlineData("unit", "hfoo", "h\"01")]
    [InlineData("item", "ratf", "I'01")]
    public async Task A_thing_with_any_id_that_can_be_typed_gets_into_the_script(string kind, string baseId, string id)
    {
        using var map = await ScriptedMap.Open();
        await map.Page.Ask("objects.create", new { kind, baseId, id });
        await map.Place(id, kind: kind);

        Assert.Equal("", await map.Save());
    }

    [InstallTheory]
    [InlineData("h000", "gg_unit_h000_0001")]
    [InlineData("h-00", "gg_unit_h_00_0001")]
    [InlineData("h'00", "gg_unit_h_00_0001")]
    public async Task A_placed_unit_can_be_used_by_a_trigger_whatever_its_id(string id, string name)
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id });
        var number = (await page.Ask("terrain.place", new { kind = "unit", typeId = id, owner = 0, spots = new[] { new { x = 128, y = 128 } } }))[0].GetInt32();
        Assert.Equal("", (await page.Ask("map.save")).GetProperty("note").GetString());

        var trigger = (await page.Ask("triggers.add", new { kind = "trigger", parent = 0 })).GetInt32();
        await page.Ask("triggers.addFunction", new { trigger, place = new { }, kind = "action", name = "KillUnit" });
        var value = (await page.Ask("terrain.properties", new { numbers = new[] { number } })).GetProperty("shown").GetProperty("ref").GetString();
        Assert.Equal(name, value);
        await page.Ask("triggers.setParameter", new { trigger, path = "0/p0", kind = "variable", value });

        Assert.Equal("", (await page.Ask("map.save")).GetProperty("note").GetString());
        Assert.Contains("Footman 0001 <gen>", (await page.Ask("triggers.trigger", new { id = trigger })).ToString().Replace(@"\u003C", "<", StringComparison.Ordinal).Replace(@"\u003E", ">", StringComparison.Ordinal));
    }
}
