using System.Numerics;
using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Environment;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>
/// The save after one that failed. A folder's files are written one by one, the script first: a new region is in it then, and
/// not in the regions' own file, which another program held. Each test is run without a failed save too.
/// </summary>
public sealed class FailedSaveTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_protected_map_keeps_the_triggers_in_its_script(bool failsFirst)
    {
        using var map = EditedMap.Protected();
        Assert.Null(map.Triggers.Tree.Problem); // the page shows the trigger editor

        Assert.Equal("", SaveRegion(map, failsFirst));

        Assert.Contains("gg_trg_Kill = CreateTrigger()", map.Script);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_new_trigger_does_not_push_a_protected_maps_own_out(bool failsFirst)
    {
        using var map = EditedMap.Protected();
        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

        var note = SaveRegion(map, failsFirst);

        Assert.Equal(Texts.Get("script.triggersKept", ("reason", Texts.Get("script.triggersLost"))), note);
        Assert.Contains("gg_trg_Kill = CreateTrigger()", map.Script);
        Assert.DoesNotContain("gg_trg_Untitled_Trigger_001", map.Script);
    }

    // As when another tool compiled what the trigger files hold, such as vJass.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Triggers_nobody_edited_stay_as_the_script_has_them(bool failsFirst)
    {
        using var map = EditedMap.Small();
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nreturn 1\nend"));
        Assert.Equal("", map.Save());
        map.Rewrite(script => script.Replace("return 1", "return 1 + 1 -- compiled", StringComparison.Ordinal));
        Assert.Null(map.Triggers.Tree.Problem);

        Assert.Equal("", SaveRegion(map, failsFirst));

        Assert.Contains("return 1 + 1 -- compiled", map.Script);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_part_that_was_left_as_it_was_is_told(bool failsFirst)
    {
        using var map = EditedMap.Small();
        map.Rewrite(script => script.Replace("StartLocation(0, 0.0, -256.0)", "StartLocation(0, 64.0, 64.0)", StringComparison.Ordinal));
        map.Info(info => info.Players[0].StartPosition = new Vector2(128f, 0f));

        Assert.Equal(
            Texts.Get("script.partCut", ("part", Texts.Get("script.part.startLocations"))), SaveRegion(map, failsFirst));

        Assert.Contains("DefineStartLocation(0, 64.0, 64.0)", map.Script);
    }

    [Fact]
    public void An_edit_undone_since_leaves_the_script()
    {
        using var map = EditedMap.Small();
        var script = map.OnDisk("war3map.lua");
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nend"));
        map.FailToSave("war3map.wtg");
        Assert.Contains("function Mine()", map.Script);
        Assert.True(map.Map.Undo());

        Assert.Equal("", map.Save());

        Assert.Equal(script, map.OnDisk("war3map.lua"));
        Assert.False(map.Map.State().Dirty);
    }

    // Saves the map with a region that was drawn, and gives the note.
    private static string SaveRegion(EditedMap map, bool failsFirst)
    {
        map.Regions(regions => regions.Add(new Region { Name = "Drawn", Right = 64f, Top = 64f, AmbientSound = "" }));
        if (failsFirst)
        {
            map.FailToSave(MapRegions.FileName);
            Assert.Contains("gg_rct_Drawn", map.Script);
        }

        var note = map.Save();
        Assert.Contains("gg_rct_Drawn", map.Script);
        return note;
    }
}
