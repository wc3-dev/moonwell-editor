using System.Numerics;
using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Environment;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>
/// The save after one that failed, as another program held the regions' file. A folder's files take their places one by one, the script
/// first: where that cannot be put back, a new region is in it, and not in its own file. Each test is run without a failed save too.
/// </summary>
public sealed class FailedSaveTests
{
    /// <summary>What comes before the save.</summary>
    public enum First
    {
        /// <summary>No other save.</summary>
        Nothing,

        /// <summary>One that failed and left the map as it was.</summary>
        Failed,

        /// <summary>One that failed and left the script as it wrote it.</summary>
        Half,
    }

    [Theory]
    [InlineData(First.Nothing)]
    [InlineData(First.Failed)]
    [InlineData(First.Half)]
    public void A_protected_map_keeps_the_triggers_in_its_script(First first)
    {
        using var map = EditedMap.Protected();
        Assert.Null(map.Triggers.Tree.Problem); // the page shows the trigger editor

        Assert.Equal("", SaveRegion(map, first));

        Assert.Contains("gg_trg_Kill = CreateTrigger()", map.Script);
    }

    [Theory]
    [InlineData(First.Nothing)]
    [InlineData(First.Failed)]
    [InlineData(First.Half)]
    public void A_new_trigger_does_not_push_a_protected_maps_own_out(First first)
    {
        using var map = EditedMap.Protected();
        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));

        var note = SaveRegion(map, first);

        Assert.Equal(Texts.Get("script.triggersKept", ("reason", Texts.Get("script.triggersLost"))), note);
        Assert.Contains("gg_trg_Kill = CreateTrigger()", map.Script);
        Assert.DoesNotContain("gg_trg_Untitled_Trigger_001", map.Script);
    }

    // As when another tool compiled what the trigger files hold, such as vJass.
    [Theory]
    [InlineData(First.Nothing)]
    [InlineData(First.Failed)]
    [InlineData(First.Half)]
    public void Triggers_nobody_edited_stay_as_the_script_has_them(First first)
    {
        using var map = EditedMap.Small();
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nreturn 1\nend"));
        Assert.Equal("", map.Save());
        map.Rewrite(script => script.Replace("return 1", "return 1 + 1 -- compiled", StringComparison.Ordinal));
        Assert.Null(map.Triggers.Tree.Problem);

        Assert.Equal("", SaveRegion(map, first));

        Assert.Contains("return 1 + 1 -- compiled", map.Script);
    }

    [Theory]
    [InlineData(First.Nothing)]
    [InlineData(First.Failed)]
    [InlineData(First.Half)]
    public void A_part_that_was_left_as_it_was_is_told(First first)
    {
        using var map = EditedMap.Small();
        map.Rewrite(script => script.Replace("StartLocation(0, 0.0, -256.0)", "StartLocation(0, 64.0, 64.0)", StringComparison.Ordinal));
        map.Info(info => info.Players[0].StartPosition = new Vector2(128f, 0f));

        Assert.Equal(
            Texts.Get("script.partCut", ("part", Texts.Get("script.part.startLocations"))), SaveRegion(map, first));

        Assert.Contains("DefineStartLocation(0, 64.0, 64.0)", map.Script);
    }

    [Fact]
    public void An_edit_undone_since_leaves_the_script()
    {
        using var map = EditedMap.Small();
        var script = map.OnDisk("war3map.lua");
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nend"));
        map.SaveHalf("war3map.wtg");
        Assert.Contains("function Mine()", map.Script);
        Assert.True(map.Map.Undo());

        Assert.Equal("", map.Save());

        Assert.Equal(script, map.OnDisk("war3map.lua"));
        Assert.False(map.Map.State().Dirty);
    }

    [Fact]
    public void What_a_failed_save_left_out_of_the_script_is_told_and_gets_in_later()
    {
        using var map = EditedMap.Small();
        map.Regions(regions => regions.Add(new Region { Name = "Old", Right = 64f, Top = 64f, AmbientSound = "" }));
        var code = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Script, 0));
        map.Triggers.Edit(edits => edits.SetCode(code, "function Mine()\nRemoveRect(gg_rct_Old)\nend"));
        Assert.Equal("", map.Save());

        map.Regions(regions => regions[^1].Name = "New");
        map.Triggers.Edit(edits => edits.SetHeader("A comment that is in no script", null));
        map.SaveHalf("war3map.wct");

        Assert.NotEqual("", map.Save());
        map.Triggers.Edit(edits => edits.SetCode(code, "function Mine()\nRemoveRect(gg_rct_New)\nend"));
        Assert.Equal("", map.Save());
    }

    [Fact]
    public void The_script_of_a_copy_is_let_go_of()
    {
        using var map = EditedMap.Small();
        map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), "function Mine()\nend"));

        var scripts = Enumerable.Range(0, 20).Select(_ => ScriptOfCopy(map)).ToList();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.InRange(scripts.Count(script => script.IsAlive), 0, 1);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference ScriptOfCopy(EditedMap map) => new(map.Map.Copy().Files.Single(file => file.Name == "war3map.lua").Bytes);

    // Saves the map with a region that was drawn, and gives the note.
    private static string SaveRegion(EditedMap map, First first)
    {
        map.Regions(regions => regions.Add(new Region { Name = "Drawn", Right = 64f, Top = 64f, AmbientSound = "" }));
        if (first == First.Failed)
        {
            map.FailToSave(MapRegions.FileName);
            Assert.DoesNotContain("gg_rct_Drawn", map.Script);
        }
        else if (first == First.Half)
        {
            map.SaveHalf(MapRegions.FileName);
            Assert.Contains("gg_rct_Drawn", map.Script);
        }

        var note = map.Save();
        Assert.Contains("gg_rct_Drawn", map.Script);
        return note;
    }
}
