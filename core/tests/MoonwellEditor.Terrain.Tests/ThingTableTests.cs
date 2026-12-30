using System.Text.Json;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Terrain.Tests;

public sealed class ThingTableTests
{
    // Each thing in the columns and among the looks is all that it is by itself.
    [InstallFact]
    public void A_table_has_all_of_every_thing()
    {
        var things = MadeMap.OfInstall(InstallMaps.LostTemple).Part<TerrainPart>().Things(GraphicsMode.Sd);

        var table = ThingTable.Of(things);

        Assert.True(table.Looks.Count * 4 < things.Count, $"{table.Looks.Count} looks of {things.Count} things");
        Assert.Equal(things, Enumerable.Range(0, things.Count).Select(at => ThingOf(table, at)));
    }

    [Fact]
    public void What_the_page_reads_from_a_file_is_what_it_is_answered()
    {
        PlacedThing one = new(7, ThingKind.Doodad, "ZPsh", "Shrub", null, 1, 2, float.NaN, 0, 1, 1, 1, "a.mdl", null, -1, -1, 0xFFFFFF);
        var table = ThingTable.Of([one, one with { Number = 8, X = 5, FileFacing = 1 }]);

        var json = JsonDocument.Parse(table.ToBytes()).RootElement;

        Assert.Equal(JsonSerializer.Serialize(table, BridgeJson.Answers), json.GetRawText());
        Assert.Equal(1, json.GetProperty("looks").GetArrayLength());
        Assert.Equal([7, 8], json.GetProperty("number").EnumerateArray().Select(number => number.GetInt32()));
        Assert.Equal([0f, 1f], json.GetProperty("fileFacing").EnumerateArray().Select(facing => facing.GetSingle()));
    }

    private static PlacedThing ThingOf(ThingTable table, int at)
    {
        var look = table.Looks[table.Look[at]];
        return new PlacedThing(
            table.Number[at],
            look.Kind,
            look.TypeId,
            look.Name,
            table.Ref[at] is "" ? null : table.Ref[at],
            table.X[at],
            table.Y[at],
            table.Z[at],
            table.Facing[at],
            table.ScaleX[at],
            table.ScaleY[at],
            table.ScaleZ[at],
            look.Model,
            look.Texture,
            look.Player,
            look.Owner,
            look.Tint,
            look.Variation,
            look.Shadow,
            look.Dead,
            table.Roll[at],
            table.Pitch[at],
            look.Animation,
            look.Under,
            table.Circle[at],
            table.Scale[at],
            table.FileFacing[at] == table.Facing[at] ? null : table.FileFacing[at],
            look.Body,
            look.Limits);
    }
}
