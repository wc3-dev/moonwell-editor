using MoonwellEditor.Objects;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>The types that take the place of those with a facing of their own when their map is turned.</summary>
public sealed class TurnedTypesTests
{
    private static readonly PieceTurn Left = new(false, 1);
    private static readonly PieceTurn Mirrored = new(true, 0);

    /// <summary>
    /// By the names that World Editor has for them. The two short rickety bridges are of two models, and the force bridges turn as other
    /// things do.
    /// </summary>
    [InstallFact]
    public void Every_gate_wall_and_bridge_of_the_game_becomes_the_one_that_lies_across()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var looks = map.State.LooksIn(GraphicsMode.Sd);
        var turned = new TurnedTypes(looks);
        var types = looks.Objects.Tree(ObjectKind.Destructable).Where(entry => entry.Suffix.StartsWith('(')).ToDictionary(entry => entry.Id);
        var across = new Dictionary<string, string>
        {
            ["(Horizontal)"] = "(Vertical)", ["(Vertical)"] = "(Horizontal)", ["(Diagonal 1)"] = "(Diagonal 2)", ["(Diagonal 2)"] = "(Diagonal 1)",
        };
        var asked = types.Values.Where(type => across.ContainsKey(type.Suffix) && type.Id is not ("RW00" or "RW02")
            && looks.Find(ObjectKind.Destructable, type.Id)!.Number("bfxr", -1f) >= 0f).ToList();

        Assert.True(asked.Count > 150);
        Assert.All(asked, type =>
        {
            var other = turned.Of(ObjectKind.Destructable, type.Id, Left);
            Assert.Null(other.Facing);
            Assert.Equal((type.Name, across[type.Suffix]), (types[other.Id].Name, types[other.Id].Suffix));
            Assert.Equal(type.Suffix, types[turned.Of(ObjectKind.Destructable, type.Id, new PieceTurn(false, 2)).Id].Suffix);
            Assert.Equal(
                type.Suffix.StartsWith("(Diagonal", StringComparison.Ordinal) ? across[type.Suffix] : type.Suffix,
                types[turned.Of(ObjectKind.Destructable, type.Id, Mirrored).Id].Suffix);
        });
    }

    [InstallTheory]
    [InlineData(ObjectKind.Destructable, "LTg1", "LTg3", "LTg1")] // a gate: one model at two facings
    [InlineData(ObjectKind.Destructable, "YT18", "YT16", "YT18")] // a stone bridge: two models
    [InlineData(ObjectKind.Destructable, "YT24", "YT26", "YT24")] // a bridge of grass, not of earth
    [InlineData(ObjectKind.Destructable, "LTr1", "LTr4", "LTr4")] // a ramp to the bottom left, whose texture is that of the top right too
    [InlineData(ObjectKind.Destructable, "ZTr0", "ZTr3", "ZTr2")] // stairs to the left
    [InlineData(ObjectKind.Destructable, "ZTd1", "ZTd2", "ZTd1")] // a round door, of which there are four
    [InlineData(ObjectKind.Destructable, "LTlt", "LTlt", "LTlt")] // a tree
    [InlineData(ObjectKind.Doodad, "YCd1", "YCd4", "YCd1")] // a ruined cliff to the north
    [InlineData(ObjectKind.Doodad, "JSc2", "JSc3", "JSc4")] // ruined columns, one of which has the texture of another
    public void What_there_is_for_each_side_goes_by_the_side(ObjectKind kind, string id, string left, string mirrored)
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var turned = new TurnedTypes(map.State.LooksIn(GraphicsMode.Sd));

        Assert.Equal((left, null), turned.Of(kind, id, Left));
        Assert.Equal((mirrored, null), turned.Of(kind, id, Mirrored));
        Assert.Equal((id, null), turned.Of(kind, id, default));
    }

    [InstallFact]
    public void One_without_another_for_the_side_or_that_the_map_changes_is_turned_itself()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var objects = map.Map.Part<ObjectsPart>();
        objects.Set(ObjectKind.Destructable, "LTg1", [new NewValue("bhps", 0, "900")]);
        var turned = new TurnedTypes(map.State.LooksIn(GraphicsMode.Sd));

        Assert.Equal(("LTg1", 0), turned.Of(ObjectKind.Destructable, "LTg1", Left));
        Assert.Equal(("LTg1", null), turned.Of(ObjectKind.Destructable, "LTg1", Mirrored));

        // What the map leaves as it is does not become the one that it changes.
        Assert.Equal(("LTg3", 90), turned.Of(ObjectKind.Destructable, "LTg3", Left));
        Assert.Equal(("XOkt", 90), turned.Of(ObjectKind.Destructable, "XOkt", new PieceTurn(false, 2)));
    }
}
