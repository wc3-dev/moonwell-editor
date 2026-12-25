using War3Net.Build.Info;

namespace MoonwellEditor.Core.Tests;

/// <summary>Units in maps from before World Editor 1.29, which had 12 players and the neutral ones right after them.</summary>
public sealed class OldMapsTests
{
    private const EditorVersion Last12 = (EditorVersion)6059;
    private const EditorVersion First24 = (EditorVersion)6060;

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
        var things = (await map.Page.Ask("terrain.things", new { mode = "sd" })).EnumerateArray();
        await map.Copy(things.Single(thing => thing.GetProperty("typeId").GetString() == "hfoo").GetProperty("number").GetInt32());
        await map.SavedBy(to);

        var pasted = await map.Paste();

        Assert.Equal(24, (await map.Properties(pasted)).GetProperty("owner").GetInt32());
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
