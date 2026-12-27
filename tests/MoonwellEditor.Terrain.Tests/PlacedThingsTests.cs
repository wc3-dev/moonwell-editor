namespace MoonwellEditor.Terrain.Tests;

public sealed class PlacedThingsTests
{
    [Fact]
    public void The_name_of_a_unit_that_is_gone_is_not_given_to_another()
    {
        using var made = SmallGame.Map();
        var old = Place(made, ThingKind.Unit, "hfoo", 1024, 1024);
        var name = Drawn(made, old).Ref; // what triggers and the script call it

        made.Terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([old])));
        var other = Place(made, ThingKind.Unit, "hfoo", 2048, 1024);

        Assert.NotEqual(name, Drawn(made, other).Ref);
    }

    [Fact]
    public void A_name_that_the_script_has_is_given_to_nothing_new()
    {
        using var made = SmallGame.Map();
        made.Put("war3map.j", "call KillUnit(gg_unit_hfoo_0000)"u8.ToArray());

        Assert.Equal("gg_unit_hfoo_0001", Drawn(made, Place(made, ThingKind.Unit, "hfoo", 1024, 1024)).Ref);
    }

    // Places a thing, whatever stands there, and gives its number.
    private static int Place(MadeMap made, ThingKind kind, string type, float x, float y, float facing = 270) =>
        made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(kind, type, 0, [new PlaceSpot(x, y, facing, Variation: 0)], Overlap: true)))[0];

    // A thing as the map draws it.
    private static PlacedThing Drawn(MadeMap made, int number) => made.Things().Single(thing => thing.Number == number);
}
