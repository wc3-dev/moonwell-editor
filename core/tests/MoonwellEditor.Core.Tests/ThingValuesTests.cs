namespace MoonwellEditor.Core.Tests;

/// <summary>The values that placed things have: those that count in the game, by what each is and by its type.</summary>
public sealed class ThingValuesTests
{
    [Fact]
    public async Task What_a_thing_does_not_have_is_left_out_for_it()
    {
        using var map = await ScriptedMap.Open();
        var (hero, footman, creep) = (await map.Place("Hpal", 24), await map.Place("hfoo", 24, 256), await map.Place("uDNR", 24, 512));
        var values = new { level = 5, strength = 30, health = 50, items = new[] { new { slot = 0, id = "ratf" } } };

        await Set(map, [hero, footman, creep], values);

        Assert.Equal(("5", "50"), (await Of(map, hero, "level"), await Of(map, hero, "health")));
        Assert.Equal(("1", "0", "50"), (await Of(map, footman, "level"), await Of(map, footman, "strength"), await Of(map, footman, "health")));
        Assert.Equal(("-1", "[]"), (await Of(map, creep, "health"), await Of(map, creep, "items")));
    }

    [Fact]
    public async Task A_doodad_has_no_life()
    {
        using var map = await ScriptedMap.Open();
        var tree = await map.Place("LTlt", x: 128, y: 128, kind: "destructable");
        var doodad = await map.Place("ZPlp", x: 640, y: 640, kind: "doodad");

        await Set(map, [tree, doodad], new { life = 40 });

        Assert.Equal(("40", "255"), (await Of(map, tree, "life"), await Of(map, doodad, "life")));
    }

    // The script gives a unit another colour only when its type allows one.
    [Fact]
    public async Task A_unit_is_drawn_in_the_colour_that_the_script_gives_it()
    {
        using var map = await ScriptedMap.Open();
        var footman = await map.Place("hfoo");

        await map.Set(footman, new { color = 3 });

        Assert.DoesNotContain("color", await map.Has(footman));
        Assert.Equal(0, (await map.Page.Things()).Single(thing => thing.Number == footman).Look.GetProperty("player").GetInt32());
        Assert.Equal("", await map.Save());
        Assert.DoesNotContain("SetUnitColor", map.Script);
    }

    // A mine as it is, an entangled one and a haunted one, whatever their types are based on.
    [Theory]
    [InlineData("Agld", true)]
    [InlineData("AInv,Aegm", true)]
    [InlineData("Abgm", true)]
    [InlineData("Awrp", false)]
    public async Task A_unit_has_gold_when_its_type_can_be_mined(string abilities, bool isMine)
    {
        using var map = await ScriptedMap.Open();
        await map.Page.Ask(
            "objects.set", new { kind = "unit", id = "hfoo", values = new[] { new { field = "uabi", level = 0, value = abilities } } });
        var mine = await map.Place("hfoo", 24);

        await map.Set(mine, new { gold = 9000 });

        Assert.Equal(isMine, (await map.Has(mine)).Contains("gold"));
        Assert.Equal("", await map.Save());
        Assert.Equal(isMine, map.Script.Contains("SetResourceAmount(u, 9000)", StringComparison.Ordinal));
        Assert.Equal(isMine ? "9000" : "12500", await Of(map, mine, "gold"));
    }

    [Fact]
    public async Task An_item_has_only_a_place()
    {
        using var map = await ScriptedMap.Open();
        var item = await map.Place("ratf", kind: "item");
        var facing = await Of(map, item, "facing");

        await map.Set(item, new { facing = 90 });

        Assert.Equal(["x", "y"], await map.Has(item));
        Assert.Equal(facing, await Of(map, item, "facing"));
    }

    private static Task Set(ScriptedMap map, int[] numbers, object values) => map.Page.Ask("terrain.setProperties", new { numbers, values });

    private static async Task<string> Of(ScriptedMap map, int number, string value) =>
        (await map.Properties(number)).GetProperty(value).GetRawText();
}
