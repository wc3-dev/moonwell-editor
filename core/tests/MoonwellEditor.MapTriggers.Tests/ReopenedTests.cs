using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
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
        Assert.Equal(NoUnit, map.Save());
        var place = $"\"{trigger}\": {{";
        var nonsense = LayoutOf(map)
            .Replace("\"kept\": {", "\"kept\": 3, \"was\": {", StringComparison.Ordinal)
            .Replace("\"cards\": {}", $"\"cards\": {{ {place} \"x\": 40, \"y\": 80, \"folded\": false }} }}", StringComparison.Ordinal);
        Assert.Contains(place, nonsense);
        map.Map.Store.Write([(Layout, Encoding.UTF8.GetBytes(nonsense))]);

        map.Reopen();

        // With an edit the file is written anew.
        KillUnit(map, trigger, "gg_unit_hpea_0000");
        map.Save();
        Assert.DoesNotContain("\"was\"", LayoutOf(map));
        Assert.Contains(place, LayoutOf(map));
    }

    [Fact]
    public void A_region_that_only_a_comment_names_leaves_the_script()
    {
        using var map = WithTrigger(out _);
        AddRegion(map, "Old");
        map.Triggers.Edit(edits => edits.SetHeader(null, "-- RemoveRect(gg_rct_Old)"));
        Assert.Equal("", map.Save());

        map.Regions(regions => regions.RemoveAll(region => region.Name == "Old"));
        AddRegion(map, "New");

        Assert.Equal("", map.Save());
        Assert.Contains("gg_rct_New = Rect(", map.Script);
    }

    [Fact]
    public void A_region_that_a_function_in_one_line_uses_stays_in_the_script()
    {
        using var map = WithTrigger(out _);
        AddRegion(map, "Old");
        map.Triggers.Edit(edits => edits.SetHeader(null, "function Spawn() return gg_rct_Old end"));
        Assert.Equal("", map.Save());

        map.Regions(regions => regions.RemoveAll(region => region.Name == "Old"));

        Assert.NotEqual("", map.Save());
        Assert.Contains("gg_rct_Old = Rect(", map.Script);
    }

    [Fact]
    public void Code_that_uses_a_region_by_its_old_name_is_told_with_every_save()
    {
        using var map = WithTrigger(out _);
        AddRegion(map, "Old");
        Assert.Equal("", map.Save());
        foreach (var name in new[] { "Old", "New" })
        {
            map.Triggers.Edit(edits => edits.SetCode(edits.Add(TriggerItemKind.Script, 0), $"function Use{name}()\nRemoveRect(gg_rct_{name})\nend"));
        }

        map.Regions(regions => regions[^1].Name = "New");
        map.Save();

        Assert.Contains("gg_rct_Old", map.Save());
    }

    [Theory]
    [InlineData("InitBlizzard()", "InitBlizzard()\ndo\nprint(1)\nend")]
    [InlineData("gg_rct_Two = Rect(", "if DEBUG then -- only while testing\nprint(1)\nend\ngg_rct_Two = Rect(")]
    public void A_block_that_was_written_by_hand_does_not_end_its_function(string line, string changed)
    {
        using var map = WithTrigger(out var trigger);
        AddRegion(map, "One");
        AddRegion(map, "Two");
        Assert.Equal("", map.Save());
        map.Rewrite(script => script.ReplaceLineEndings("\n").Replace("\n" + line, "\n" + changed, StringComparison.Ordinal));

        map.Triggers.Edit(edits => edits.Rename(trigger, "Other"));
        map.Save();

        Assert.Contains("gg_rct_Two = Rect(", map.Script);
        Assert.Equal(2, map.Script.Split("\nInitCustomTriggers()\n").Length); // called once
    }

    [Fact]
    public void Own_code_that_changed_while_the_triggers_were_kept_out_is_in_the_script_once()
    {
        using var map = WithTrigger(out var trigger);
        map.Triggers.Edit(edits => edits.SetHeader(null, "function InitSounds()\nprint(1)\nend"));
        Assert.Equal("", map.Save());
        KillUnit(map, trigger, null);
        map.Triggers.Edit(edits => edits.SetHeader(null, "function InitSounds()\nprint(2)\nend"));
        map.Save();
        map.Reopen();

        map.Triggers.Edit(edits => edits.DeleteFunction(trigger, "1"));

        Assert.Equal("", map.Save());
        Assert.DoesNotContain("print(1)", map.Script);
    }

    // The user knows of their own, whether the map was opened again or not.
    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "")]
    [InlineData(true, "function New()\nend")]
    public void A_function_that_went_while_the_triggers_were_kept_out_leaves_the_script(bool opensAgain, string now)
    {
        using var map = WithTrigger(out var trigger);
        map.Triggers.Edit(edits => edits.SetHeader(null, "function Gone()\nend"));
        Assert.Equal("", map.Save());
        KillUnit(map, trigger, null);
        map.Triggers.Edit(edits => edits.SetHeader(null, now));
        var kept = map.Save();
        Assert.Contains(Texts.Get("trigger.noValue"), kept);
        Assert.Contains("\"functions\": [\n      \"Gone\"\n    ]", LayoutOf(map).ReplaceLineEndings("\n"));
        for (var i = 0; opensAgain && i < 2; i++)
        {
            map.Reopen();
            Assert.Equal(kept, map.Save());
        }

        map.Triggers.Edit(edits => edits.DeleteFunction(trigger, "1"));

        Assert.Equal("", map.Save());
        Assert.DoesNotContain("Gone", map.Script);
        Assert.Contains(now, map.Script);
    }

    // The editor has not written those as the user's: one that somebody put into the script, and one that is in a script which is off. So it is
    // for a file that a version wrote which did not say what is the user's.
    [Theory]
    [InlineData("Theirs", false)]
    [InlineData("Off", false)]
    [InlineData("Mine", true)]
    public void A_function_that_is_not_known_as_the_users_stays_in_the_script(string name, bool older)
    {
        using var map = WithTrigger(out var trigger);
        map.Triggers.Edit(edits => edits.SetHeader(null, "function Mine()\nend"));
        var off = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Script, 0));
        map.Triggers.Edit(edits => edits.SetCode(off, "function Off()\nend"));
        map.Triggers.Edit(edits => edits.SetOptions(off, new TriggerOptions(Enabled: false)));
        Assert.Equal("", map.Save());
        if (!older)
        {
            map.Rewrite(script => script.ReplaceLineEndings("\n").Replace(
                "function InitCustomTriggers()", $"function {name}()\nend\n\nfunction InitCustomTriggers()", StringComparison.Ordinal));
        }

        KillUnit(map, trigger, null);
        map.Triggers.Edit(edits => edits.SetHeader(null, ""));
        map.Triggers.Edit(edits => edits.Delete(off));
        map.Save();
        if (older)
        {
            var layout = Regex.Replace(LayoutOf(map), @",\s*""functions"": \[[^]]*\]", "");
            Assert.DoesNotContain("functions", layout);
            map.Map.Store.Write([(Layout, Encoding.UTF8.GetBytes(layout))]);
        }

        map.Reopen();
        map.Triggers.Edit(edits => edits.DeleteFunction(trigger, "1"));

        Assert.Equal(Texts.Get("script.triggersKept", ("reason", Texts.Get("script.codeLost", ("names", name)))), map.Save());
        Assert.Contains($"function {name}()", map.Script);
    }

    // Only in the script, as only that has its comments and strings when it is looked at.
    [Theory]
    [InlineData("--[[\nfunction Gone()\nend\n]]")]
    [InlineData("Text = [==[\nfunction Gone()\nend\n]==]")]
    public void A_function_in_a_comment_or_a_string_is_nobodys(string own)
    {
        using var map = WithTrigger(out var trigger);
        map.Triggers.Edit(edits => edits.SetHeader(null, own + "\nfunction Mine()\nend"));
        Assert.Equal("", map.Save());
        map.Reopen();

        map.Triggers.Edit(edits => edits.Rename(trigger, "New"));
        Assert.Equal("", map.Save());
        Assert.Contains("gg_trg_New = CreateTrigger()", map.Script);

        map.Triggers.Edit(edits => edits.SetHeader(null, "function Mine()\nend"));
        Assert.Equal("", map.Save());
        Assert.DoesNotContain("Gone", map.Script);
    }

    // It is written only for what the script keeps.
    [Theory]
    [InlineData("{\"version\": 1, \"cards\": {\"5\": {\"x\": 1, \"y\"", true)]
    [InlineData("{\"version\": 1, \"cards\": {\"5\": {\"x\": \"left\"}}}", true)]
    [InlineData("{\"version\": 1, \"kept\": 5}", true)]
    [InlineData("[]", true)]
    [InlineData("", false)]
    [InlineData("{\"version\": 1, \"cards\": {\"5\": {\"x\": 1, \"y\": 2, \"folded\": true}}}", false)]
    public void A_damaged_file_of_the_cards_places_is_not_written_over_without_a_word(string file, bool isDamaged)
    {
        using var map = WithTrigger(out var trigger);
        map.Map.Store.Write([(Layout, Encoding.UTF8.GetBytes(file))]);
        map.Reopen();

        map.Triggers.Edit(edits => edits.Rename(trigger, "New"));
        Assert.Equal("", map.Save());
        Assert.Equal(file, LayoutOf(map));

        KillUnit(map, trigger, "gg_unit_hfoo_0000");
        var lost = Texts.Get("trigger.layoutLost", ("name", Layout));
        var note = map.Save();
        Assert.Contains(NoUnit, note);
        Assert.Equal(isDamaged, note.Contains(lost, StringComparison.Ordinal));
        Assert.Contains(Kept, LayoutOf(map));

        map.Reopen();
        Assert.Equal(NoUnit, map.Save());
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
