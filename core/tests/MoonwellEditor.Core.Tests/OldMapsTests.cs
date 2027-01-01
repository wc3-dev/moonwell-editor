using War3Net.Build.Info;

namespace MoonwellEditor.Core.Tests;

/// <summary>Units in maps from before World Editor 1.29, which had 12 players and the neutral ones right after them.</summary>
public sealed class OldMapsTests
{
    private const EditorVersion Last12 = (EditorVersion)6059;
    private const EditorVersion First24 = (EditorVersion)6060;

    // The first format that says that a script is Lua, as this map's is.
    private const MapInfoFormatVersion FirstWithLua = MapInfoFormatVersion.v28;

    [Theory]
    [InlineData(Last12, 24)]
    [InlineData(Last12, 27)]
    [InlineData(First24, 24)]
    [InlineData(First24, 27)]
    public async Task A_unit_placed_for_a_neutral_player_is_made_by_the_script_whichever_World_Editor_the_map_is_from(EditorVersion editor, int owner)
    {
        using var map = await ScriptedMap.Open();
        await map.SavedBy(editor);
        var players = (await map.Page.Ask("terrain.players")).EnumerateArray();
        Assert.Contains(players, player => player.GetProperty("number").GetInt32() == owner);

        await map.Place("hfoo", owner);

        Assert.Equal("", await map.Save());
        Assert.Contains($"function {(owner == 24 ? "CreateNeutralHostile" : "CreateNeutralPassive")}()", map.Script);
        Assert.Contains("BlzCreateUnitWithSkin(p, FourCC(\"hfoo\")", map.Script);
    }

    [Theory]
    [InlineData(Last12, First24)]
    [InlineData(First24, Last12)]
    public async Task A_creep_stays_one_in_a_map_from_the_other_side_of_1_29(EditorVersion from, EditorVersion to)
    {
        using var map = await ScriptedMap.Open();
        await map.SavedBy(from);
        await map.Place("hfoo", 24);
        Assert.Equal("", await map.Save());
        await map.Reopen();
        await map.Copy((await map.Page.Things()).Single(thing => thing.Look.GetProperty("typeId").GetString() == "hfoo").Number);
        await map.SavedBy(to);

        var pasted = await map.Paste();

        Assert.Equal(24, (await map.Properties(pasted)).GetProperty("owner").GetInt32());
    }

    // The water's edge came with 3.0, so the info gets the format of that and names its World Editor.
    [Fact]
    public async Task A_creep_stays_one_when_a_setting_raises_the_info()
    {
        using var map = await ScriptedMap.Open();
        await map.SavedBy(Last12, FirstWithLua);
        var creep = await map.Place("hfoo", 24);
        Assert.Equal("", await map.Save());
        Assert.Contains("function CreateNeutralHostile()", map.Script);

        await map.Page.Ask(
            "mapSettings.set", new { sheet = "water", values = new[] { new { field = "waterEdge", level = 0, value = "40" } } });
        await map.Copy(creep);
        await map.Paste();

        for (var times = 0; times < 2; times++)
        {
            // What the note says is of other parts of the script, which a newer World Editor wrote.
            await map.Save();
            Assert.Contains("function CreateNeutralHostile()", map.Script);
            Assert.DoesNotContain("ForPlayer12", map.Script);
            await map.Reopen();
            var owners = (await map.Page.Things()).Where(thing => thing.Look.GetProperty("typeId").GetString() == "hfoo")
                .Select(thing => thing.Look.GetProperty("owner").GetInt32());
            Assert.Equal(Enumerable.Repeat(24, 2 + times), owners);
            await map.Place("hfoo", 24, x: 512 + (256 * times));
        }
    }

    [Fact]
    public async Task A_thirteenth_player_can_have_units()
    {
        using var map = await ScriptedMap.Open();
        await map.SavedBy(Last12, FirstWithLua);

        await map.Page.Ask("mapSettings.setPlayers", new { players = new[] { new { number = 12, controller = "user" } } });
        await map.Place("hfoo", 12);

        await map.Save();
        Assert.Contains("function CreateUnitsForPlayer12()", map.Script);
        await map.Reopen();
        Assert.Contains(await map.Page.Things(), thing =>
            (thing.Look.GetProperty("kind").GetString(), thing.Look.GetProperty("owner").GetInt32()) == ("startLocation", 12));
    }

    // In the file of such a map, 12 to 15 are the neutral players.
    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(23)]
    public async Task A_unit_of_a_player_that_an_old_map_does_not_have_is_pasted_as_a_neutral_passive_one(int owner)
    {
        using var map = await ScriptedMap.Open();
        await map.Copy(await map.Place("hfoo", owner));
        Assert.Equal(owner, await Owner(await map.Paste()));
        await map.SavedBy(Last12);

        var pasted = await map.Paste();

        Assert.Equal(27, await Owner(pasted));
        Assert.Equal("", await map.Save());
        Assert.Contains("function CreateNeutralPassive()", map.Script);

        async Task<int> Owner(int number) => (await map.Properties(number)).GetProperty("owner").GetInt32();
    }
}
