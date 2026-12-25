using System.Numerics;
using System.Text;
using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>The saves of a map that is opened again after one that had to leave the old triggers in the script.</summary>
public sealed class ReopenedTests
{
    private const string Layout = "war3map.triggerlayout.json";
    private const string Kept = "\"kept\"";

    private const string List = """
        [TriggerTypes]
        unit=0,1,1,X
        [TriggerActions]
        DoNothing=0,nothing
        KillUnit=0,unit
        """;

    private const string Library = """
        native CreateTrigger takes nothing returns trigger
        native TriggerAddAction takes trigger t, code c returns triggeraction
        native KillUnit takes unit u returns nothing
        function DoNothing takes nothing returns nothing
        endfunction
        """;

    // It names a unit that is not on the map.
    private static readonly string NoUnit =
        Texts.Get("script.triggersKept", ("reason", Texts.Get("script.notMade", ("name", "gg_unit_hfoo_0000"))));

    private static readonly string Lost = Texts.Get("script.triggersKept", ("reason", Texts.Get("script.triggersLost")));

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_renamed_trigger_is_in_the_script_once_it_is_put_right(bool unfinished, bool savedAgain)
    {
        using var map = WithTrigger(out var trigger);
        map.Triggers.Edit(edits => edits.Rename(trigger, "New"));
        KillUnit(map, trigger, unfinished ? null : "gg_unit_hfoo_0000");
        var kept = map.Save();
        Assert.Contains(unfinished ? Texts.Get("trigger.noValue") : NoUnit, kept);
        map.Reopen();
        if (savedAgain)
        {
            AddRegion(map, "Camp");
            Assert.Equal(kept, map.Save());
            Assert.Contains("gg_rct_Camp = Rect(", map.Script);
            map.Reopen();
        }

        map.Triggers.Edit(edits => edits.DeleteFunction(trigger, "1"));

        Assert.Equal("", map.Save());
        Assert.Contains("gg_trg_New = CreateTrigger()", map.Script);
        Assert.DoesNotContain("gg_trg_Old", map.Script);
        Assert.DoesNotContain(Kept, LayoutOf(map));
        map.Reopen();
        Assert.Equal("", map.Save());
    }

    // The game runs the old ones until then.
    [Fact]
    public void Each_save_says_that_the_triggers_are_kept_out_also_when_nobody_looks_at_them()
    {
        using var map = WithTrigger(out var trigger);
        KillUnit(map, trigger, "gg_unit_hfoo_0000");
        Assert.Equal(NoUnit, map.Save());
        var layout = LayoutOf(map);

        map.Reopen();
        Assert.Equal(NoUnit, map.Save());
        Assert.Equal(NoUnit, map.Save());

        Assert.Equal(layout, LayoutOf(map));
        Assert.DoesNotContain("KillUnit", map.Script);
        map.Triggers.Edit(edits => edits.DeleteFunction(trigger, "1"));
        Assert.Equal("", map.Save());
        Assert.DoesNotContain(Kept, LayoutOf(map));
        Assert.Empty(map.Map.Save().Written);
    }

    // Nobody edits a trigger for it.
    [Fact]
    public void The_triggers_are_in_the_script_once_the_map_has_what_they_name()
    {
        using var map = WithTrigger(out var trigger);
        KillUnit(map, trigger, "gg_unit_hfoo_0000");
        Assert.Equal(NoUnit, map.Save());
        map.Reopen();

        var type = "hfoo".FromRawcode();
        map.Units(units =>
        {
            units.Clear();
            units.Add(new UnitData { TypeId = type, SkinId = type, Scale = Vector3.One, HeroLevel = 1, RandomData = new RandomUnitAny { Level = 1 } });
        });

        Assert.Equal("", map.Save());
        Assert.Contains("KillUnit(gg_unit_hfoo_0000)", map.Script);
        Assert.Matches(@"gg_unit_hfoo_0000 = \w*CreateUnit\w*\(", map.Script);
        Assert.DoesNotContain(Kept, LayoutOf(map));
    }

    // World Editor writes the whole script again.
    [Fact]
    public void What_was_kept_out_counts_for_nothing_once_the_map_has_another_script()
    {
        using var map = WithTrigger(out var trigger);
        map.Triggers.Edit(edits => edits.Rename(trigger, "New"));
        KillUnit(map, trigger, "gg_unit_hfoo_0000");
        Assert.Equal(NoUnit, map.Save());

        map.Rewrite(script => script.Replace("gg_trg_Old", "gg_trg_New", StringComparison.Ordinal));

        var saved = map.Map.Save();
        Assert.Equal("", saved.Note);
        Assert.Empty(saved.Written);

        // Neither do those that some other script has pass for the map's own.
        map.Rewrite(script => script.Replace("gg_trg_New", "gg_trg_Theirs", StringComparison.Ordinal));
        map.Triggers.Edit(edits => edits.DeleteFunction(trigger, "1"));
        Assert.Equal(Lost, map.Save());
        Assert.Contains("gg_trg_Theirs = CreateTrigger()", map.Script);
    }

    [Fact]
    public void A_protected_map_says_so_until_its_files_have_no_trigger_of_the_users_any_more()
    {
        using var map = EditedMap.Protected();
        var trigger = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        Assert.Equal(Lost, map.Save());
        map.Reopen();
        Assert.Equal(Lost, map.Save());
        map.Reopen();

        map.Triggers.Edit(edits => edits.Delete(trigger));

        Assert.Equal("", map.Save());
        Assert.Contains("gg_trg_Kill = CreateTrigger()", map.Script);
        map.Reopen();
        Assert.Equal("", map.Save());
    }

    // The cards' places are in the same file, and so is what a later editor may put there.
    [Fact]
    public void A_file_that_says_nonsense_of_the_script_has_the_places_all_the_same()
    {
        using var map = WithTrigger(out var trigger);
        KillUnit(map, trigger, "gg_unit_hfoo_0000");
        map.Triggers.Edit(edits => edits.SetPlaces([new CardMove(trigger, 40, 80)]));
        Assert.Equal(NoUnit, map.Save());
        map.Map.Store.Write([(Layout, Encoding.UTF8.GetBytes(LayoutOf(map).Replace("\"kept\": {", "\"kept\": 3, \"was\": {", StringComparison.Ordinal)))]);

        map.Reopen();

        Assert.Equal("", map.Save());
        Assert.Equal(new CardPlace(40, 80, false), map.Triggers.Document.Cards(Category(map), map.Triggers.Names).Single(card => card.Id == trigger).Place);
    }

    // The small map with a trigger "Old" in its files and in its script, opened anew.
    private static EditedMap WithTrigger(out int trigger)
    {
        var map = EditedMap.Small(functions: path => path switch
        {
            @"UI\TriggerData.txt" => Encoding.UTF8.GetBytes(List),
            @"scripts\common.j" => Encoding.UTF8.GetBytes(Library),
            _ => null,
        });
        var added = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        map.Triggers.Edit(edits => edits.Rename(added, "Old"));
        map.Triggers.Edit(edits => edits.AddFunction(added, new FunctionPlace(), FunctionKind.Action, "DoNothing"));
        Assert.Equal("", map.Save());
        Assert.Contains("gg_trg_Old = CreateTrigger()", map.Script);
        Assert.Null(map.OnDisk(Layout));
        map.Reopen();
        trigger = added;
        return map;
    }

    private static void KillUnit(EditedMap map, int trigger, string? unit)
    {
        var kill = map.Triggers.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "KillUnit"));
        if (unit != null)
        {
            map.Triggers.Edit(edits => edits.SetParameter(trigger, kill + "/p0", ParameterKind.Variable, unit));
        }
    }

    private static void AddRegion(EditedMap map, string name) =>
        map.Regions(regions => regions.Add(new Region { Name = name, Right = 64f, Top = 64f }));

    private static int Category(EditedMap map) => map.Triggers.Tree.Items.First(item => item.Kind == TriggerItemKind.Category).Id;

    private static string LayoutOf(EditedMap map) => Encoding.UTF8.GetString(map.OnDisk(Layout)!);
}
