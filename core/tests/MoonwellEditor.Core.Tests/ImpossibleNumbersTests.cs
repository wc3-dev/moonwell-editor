using System.Text.RegularExpressions;

namespace MoonwellEditor.Core.Tests;

/// <summary>Numbers a page has no reason to send: each is refused, or the nearest that works is taken.</summary>
public sealed class ImpossibleNumbersTests
{
    [Theory]
    [InlineData("raise", 3e11f)]
    [InlineData("raise", -3e38f)]
    [InlineData("ramp", 1e30f)]
    [InlineData("ramp", -1e30f)]
    public async Task A_stroke_far_off_the_map_changes_nothing_and_is_answered(string tool, float far)
    {
        using var map = await ScriptedMap.Open();
        Task Stroke(float x, float y) => map.Page.Ask("terrain.stroke", new
        {
            stroke = 1,
            tool,
            points = new[] { new { x, y } },
            brush = new { shape = "square", size = 3, strength = 50 },
            tile = (string?)null,
            cliffType = 0,
            keepWater = false,
        }).WaitAsync(TimeSpan.FromSeconds(10));

        await Stroke(far, 0);
        await Stroke(0, far);

        Assert.Empty((await map.Page.Ask("map.save")).GetProperty("written").EnumerateArray());
    }

    // The script makes no units of the neutral players 26 and 27.
    [Theory]
    [InlineData("unit", "hfoo", 99)]
    [InlineData("unit", "hfoo", -1)]
    [InlineData("unit", "hfoo", 25)]
    [InlineData("startLocation", "sloc", 20)]
    [InlineData("startLocation", "sloc", -1)]
    [InlineData("startLocation", "sloc", 24)]
    public async Task Nothing_is_placed_for_a_player_the_map_does_not_have_or_given_to_one(string kind, string typeId, int owner)
    {
        using var map = await ScriptedMap.Open();
        Task Place(int player) => map.Page.Ask("terrain.place", new { kind, typeId, owner = player, spots = new[] { new { x = 0, y = 0 } } });

        Assert.Equal("noType", await map.Page.Refused(
            "terrain.place", new { kind, typeId, owner, spots = new[] { new { x = 0, y = 0 } } }));

        await Place(0);
        var number = (await map.Page.Ask("terrain.things", new { mode = "sd" })).EnumerateArray()
            .Single(thing => thing.GetProperty("kind").GetString() == kind && thing.GetProperty("owner").GetInt32() == 0).GetProperty("number").GetInt32();
        await map.Page.Ask("terrain.own", new { numbers = new[] { number }, owner });
        await map.Set(number, new { owner });
        Assert.Equal(0, (await map.Properties(number)).GetProperty("owner").GetInt32());
    }

    [Fact]
    public async Task A_random_creep_of_a_huge_level_does_not_keep_the_map_from_being_saved()
    {
        using var map = await ScriptedMap.Open();
        var creep = await map.Place("uDNR", 24);

        await map.Set(creep, new { random = new { from = "any", level = int.MaxValue, @class = 8, group = 0, position = 0, list = Array.Empty<object>() } });

        Assert.Equal("", await map.Save());
        Assert.Equal((1 << 23) - 1, (await map.Properties(creep)).GetProperty("random").GetProperty("level").GetInt32());
    }

    [Theory]
    [InlineData(0, 0, int.MaxValue, int.MaxValue)]
    [InlineData(int.MaxValue, -int.MaxValue, 6, 6)]
    public async Task Bounds_too_far_away_are_refused(int addLeft, int addRight, int left, int right)
    {
        using var map = await ScriptedMap.Open();

        Assert.Equal("badSize", await map.Page.Refused(
            "terrain.setBounds", new { addLeft, addBottom = 0, addRight, addTop = 0, left, bottom = 4, right, top = 8 }));
    }

    [Theory]
    [InlineData("sloc", false)]
    [InlineData("zzzz", true)]
    public async Task Neither_a_start_location_nor_a_type_there_is_not_is_put_in_the_place_of_a_unit(string from, bool swap)
    {
        using var map = await ScriptedMap.Open();
        await map.Place("hfoo");

        Assert.Equal("noType", await map.Page.Refused("terrain.replaceThings", new { kind = "unit", from, to = "hfoo", swap, vary = false }));
    }

    [Fact]
    public async Task A_hero_learns_an_ability_no_more_often_than_it_has_levels()
    {
        using var map = await ScriptedMap.Open();
        var hero = await map.Place("Hpal");

        await map.Set(hero, new { abilities = new[] { new { id = "AHhb", autocast = false, level = 200_000_000 } } });

        Assert.Equal("", await map.Save());
        Assert.Equal(3, Regex.Count(map.Script, "SelectHeroSkill"));
    }
}
