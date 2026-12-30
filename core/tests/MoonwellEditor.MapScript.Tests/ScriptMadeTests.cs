using War3Net.Build.Widget;

namespace MoonwellEditor.MapScript.Tests;

public sealed class ScriptMadeTests
{
    private static readonly HashSet<string> Tree = ["gg_dest_LTlt_0001"];

    private static readonly HashSet<string> None = [];

    [Fact]
    public void A_destructable_is_marked_when_a_trigger_names_it_or_it_drops_items_and_only_then()
    {
        var plain = Doodads(SmallMap.NewDestructable("LTlt", 1));
        var dropping = Doodads(SmallMap.NewDestructable("LTlt", 1, "ratf"));
        dropping.Doodads[0].State = DoodadState.Normal | DoodadState.WithZ;

        Assert.True(ScriptMade.Mark(plain, plain, Tree, None, _ => true, _ => false));
        Assert.True(ScriptMade.Is(plain.Doodads[0]));
        Assert.True(ScriptMade.Mark(dropping, null, None, None, _ => true, _ => false));
        Assert.True(ScriptMade.Is(dropping.Doodads[0]));
        Assert.True(dropping.Doodads[0].State.HasFlag(DoodadState.WithZ));

        Assert.False(ScriptMade.Mark(dropping, null, None, None, _ => true, _ => false)); // as it should be already
        Assert.True(ScriptMade.Mark(plain, plain, None, Tree, _ => true, _ => false));
        Assert.Equal(DoodadState.Normal, plain.Doodads[0].State);
    }

    [Fact]
    public void A_destructable_whose_items_were_taken_away_is_the_games_to_make_again()
    {
        var before = Doodads(SmallMap.NewDestructable("LTlt", 1, "ratf"));
        var now = Doodads(SmallMap.NewDestructable("LTlt", 1));
        now.Doodads[0].State = before.Doodads[0].State;

        Assert.True(ScriptMade.Mark(now, before, None, None, _ => true, _ => false));
        Assert.Equal(DoodadState.Normal, now.Doodads[0].State);
    }

    // World Editor marks those in its own way too, and the game makes them like doodads.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_outside_the_playable_area_that_the_script_makes_no_more_has_the_mark_of_that_place(bool keeps)
    {
        var now = Doodads(SmallMap.NewDestructable("LTlt", 1));
        now.Doodads[0].State = DoodadState.NonSolidInvisible;

        Assert.True(keeps ? ScriptMade.Keep(now, null, _ => true) : ScriptMade.Mark(now, null, None, Tree, _ => true, _ => true));

        Assert.Equal(DoodadState.Normal | DoodadState.NonSolidVisible, now.Doodads[0].State);
    }

    [Fact]
    public void A_mark_for_a_reason_of_its_own_and_a_doodads_state_are_left()
    {
        var marked = Doodads(SmallMap.NewDestructable("LTlt", 1));
        marked.Doodads[0].State = DoodadState.NonSolidInvisible;
        var doodad = Doodads(SmallMap.NewDestructable("LTlt", 1));

        Assert.False(ScriptMade.Mark(marked, marked, None, None, _ => true, _ => false));
        Assert.False(ScriptMade.Mark(doodad, doodad, Tree, None, _ => false, _ => false));
    }

    // Who edits the placed things does not hear of the marks a save sets, and a copy has its original's.
    [Fact]
    public void A_mark_the_file_does_not_have_and_nothing_asks_for_is_taken_away()
    {
        var before = Doodads(SmallMap.NewDestructable("LTlt", 1));
        var now = Doodads(SmallMap.NewDestructable("LTlt", 1));
        now.Doodads[0].State = DoodadState.NonSolidInvisible;
        var copy = Doodads(SmallMap.NewDestructable("LTlt", 2));
        copy.Doodads[0].State = DoodadState.WithZ;

        Assert.True(ScriptMade.Mark(now, before, None, None, _ => true, _ => false));
        Assert.True(ScriptMade.Mark(copy, before, None, None, _ => true, _ => false));
        Assert.Equal(DoodadState.Normal, now.Doodads[0].State);
        Assert.Equal(DoodadState.Normal | DoodadState.WithZ, copy.Doodads[0].State);
    }

    private static MapDoodads Doodads(DoodadData doodad)
    {
        var doodads = new MapDoodads(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true);
        doodads.Doodads.Add(doodad);
        return doodads;
    }
}
