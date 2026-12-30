using System.Text;
using War3Net.Build.Extensions;
using War3Net.Build.Import;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

public sealed class TreeEditTests
{
    // It has triggers that were turned into text.
    private const string BomberCommand = "Maps/FrozenThrone/Scenario/(6)BomberCommand.w3x";

    [InstallFact]
    public void A_new_trigger_gets_a_free_name_and_an_id_of_its_type()
    {
        var trial = new Trial();

        var id = trial.Add(TriggerItemKind.Trigger);
        var second = trial.Add(TriggerItemKind.Trigger);

        Assert.Equal(3, id >> 24);
        Assert.NotEqual(id, second);
        var written = trial.Written();
        Assert.Equal(
            ["Untitled Trigger 001", "Untitled Trigger 002"],
            written.TriggerItems.OfType<TriggerDefinition>().Skip(1).Select(each => each.Name));
        Assert.Equal(3, written.TriggerItemCounts[TriggerItemType.Gui]);
    }

    [InstallFact]
    public void A_new_item_takes_no_id_of_a_deleted_one()
    {
        // Lost Temple's file has category 2, and says that category 1 was deleted.
        var trial = new Trial();
        Assert.Equal(0x02000002, trial.Category);

        int[] categories = [trial.Add(TriggerItemKind.Category, trial.Root), trial.Add(TriggerItemKind.Category, trial.Root)];

        Assert.Equal([0x02000000, 0x02000003], categories);
        var written = trial.Written();
        Assert.Equal([1], written.TriggerItems.OfType<DeletedTriggerItem>().Select(item => item.Id));
        Assert.Equal(4, written.TriggerItemCounts[TriggerItemType.Category]);
    }

    [InstallFact]
    public void A_new_trigger_takes_no_name_another_has_in_the_script()
    {
        var trial = new Trial();
        var other = trial.Add(TriggerItemKind.Trigger);
        trial.Edit(edits => edits.Rename(other, "Untitled_Trigger_001"));

        var id = trial.Add(TriggerItemKind.Trigger);

        Assert.Equal("Untitled Trigger 002", trial.View(id).Name);
    }

    // Each number that was tried went through all items, which took half a minute here. It takes about a second, and more on a busy machine.
    [InstallFact]
    public void A_new_trigger_gets_its_name_as_soon_beside_many_others()
    {
        const int Count = 600;
        var trial = new Trial();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var number = 1; number <= Count; number++)
        {
            Assert.Equal($"Untitled Trigger {number:D3}", trial.View(trial.Add(TriggerItemKind.Trigger)).Name);
        }

        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 20);
    }

    [InstallFact]
    public void A_new_script_has_its_text_in_the_other_file_and_a_comment_has_none_there()
    {
        var trial = new Trial();
        var script = trial.Add(TriggerItemKind.Script);
        trial.Add(TriggerItemKind.Comment);

        trial.Edit(edits => edits.SetCode(script, "call DoNothing()\ncall DoNothing()"));

        trial.Save();
        using var reader = new BinaryReader(new MemoryStream(trial.File(MapCustomTextTriggers.FileName)!));
        var written = reader.ReadMapCustomTextTriggers().CustomTextTriggers;
        Assert.Equal(["", "call DoNothing()\r\ncall DoNothing()\0"], written.Select(each => each.Code));
        Assert.Equal("call DoNothing()\r\ncall DoNothing()", trial.View(script).Code);
    }

    [InstallFact]
    public void The_state_before_gives_back_the_same_bytes()
    {
        var trial = new Trial();
        var (before, file) = (trial.Triggers.State, trial.File(MapTriggers.FileName));
        var id = trial.Add(TriggerItemKind.Trigger);
        trial.AddFunction(id, FunctionKind.Event, "TriggerRegisterTimerEventPeriodic");
        trial.Edit(edits => edits.Rename(id, "Tick"));
        trial.AddFunction(trial.Triggers.Tree[2].Id, FunctionKind.Action, "DoNothing");
        trial.Edit(edits => edits.Delete(trial.Category));
        trial.Save();
        Assert.NotEqual(file, trial.File(MapTriggers.FileName));

        trial.Triggers.State = before;

        Assert.Equal([MapTriggers.FileName, MapCustomTextTriggers.FileName], trial.Save());
        Assert.Equal(file, trial.File(MapTriggers.FileName));
    }

    [InstallFact]
    public void An_edit_that_changes_nothing_keeps_the_state()
    {
        var trial = new Trial(InstallMaps.ForgottenHollow);
        var state = trial.Triggers.State;
        var script = trial.Triggers.Tree.First(item => item.Kind == TriggerItemKind.Script);
        var trigger = trial.Triggers.Tree.First(item => item.Kind == TriggerItemKind.Trigger);

        // A page's boxes have line ends of their own.
        trial.Edit(edits => edits.SetCode(script.Id, trial.View(script.Id).Code!.ReplaceLineEndings("\n")));
        trial.Edit(edits => edits.Rename(trigger.Id, trigger.Name));
        trial.Edit(edits => edits.SetOptions(trigger.Id, new TriggerOptions(Enabled: trigger.Enabled)));

        Assert.Same(state, trial.Triggers.State);
    }

    [InstallFact]
    public void What_differs_is_counted_by_item()
    {
        var trial = new Trial();
        var before = trial.Triggers.State;
        var id = trial.Add(TriggerItemKind.Trigger);
        trial.Edit(edits => edits.SetHeader("About", null));
        Assert.Equal(2, trial.Triggers.State.DifferencesFrom(before));

        trial.Edit(edits => edits.SetHeader("", null));
        trial.Edit(edits => edits.Delete(id));
        Assert.Equal(0, trial.Triggers.State.DifferencesFrom(before));

        var category = trial.Add(TriggerItemKind.Category, trial.Root);
        before = trial.Triggers.State;
        trial.Edit(edits => edits.Move(category, trial.Root, 0));
        Assert.Equal(1, trial.Triggers.State.DifferencesFrom(before));
    }

    [InstallFact]
    public void A_category_gives_a_card_for_everything_right_in_it()
    {
        var trial = new Trial();
        var comment = trial.Add(TriggerItemKind.Comment);
        var script = trial.Add(TriggerItemKind.Script);
        var variable = trial.AddVariable("Owner", "player", "Player00");
        var inner = trial.Add(TriggerItemKind.Category, trial.Category);
        trial.Add(TriggerItemKind.Trigger, inner);

        var cards = trial.Triggers.Cards(trial.Category, trial);

        Assert.Equal(
            [
                TriggerItemKind.Trigger, TriggerItemKind.Comment, TriggerItemKind.Script, TriggerItemKind.Variable,
                TriggerItemKind.Category,
            ],
            cards.Select(card => card.Kind));
        Assert.Equal([comment, script, variable, inner], cards.Skip(1).Select(card => card.Id));
        Assert.Equal([true, true, true, false, false], cards.Select(card => card.Trigger != null));
        Assert.Equal(
            new VariableView(variable, "Owner", "player", "Player", false, 1, "Player00", ""),
            cards[3].Variable);
        Assert.Equal([0, 0, 0, 0, 1], cards.Select(card => card.Count));
    }

    [InstallFact]
    public void A_cards_place_is_saved_and_listed_and_goes_with_the_item()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        trial.Save();
        var before = trial.Triggers.State;

        Put(trial.Triggers, (id, new CardPlace(40, 80, true)));

        Assert.Equal([CardLayout.FileName, ImportedFiles.MapFileName], trial.Save());
        trial.Reopen();
        Assert.Equal(new CardPlace(40, 80, true), trial.Triggers.State.Places[id]);

        trial.Edit(edits => edits.Delete(id));
        trial.Save();
        Assert.DoesNotContain($"\"{id}\"", Encoding.UTF8.GetString(trial.File(CardLayout.FileName)!));

        trial.Triggers.State = before;
        trial.Save();
        trial.Reopen();
        Assert.Empty(trial.Triggers.State.Places);
    }

    [InstallFact]
    public void A_trigger_moved_or_added_to_the_map_itself_goes_in_its_first_category()
    {
        var trial = new Trial();
        var other = trial.Add(TriggerItemKind.Category, trial.Root);
        var moved = trial.Add(TriggerItemKind.Trigger, other);

        trial.Edit(edits => edits.Move(moved, trial.Root, 0));
        var added = trial.Add(TriggerItemKind.Trigger, trial.Root);

        Assert.All([moved, added], id =>
            Assert.Equal("Initialization", trial.Triggers.Tree.Single(item => item.Id == trial.Triggers.Tree
                .Single(each => each.Id == id).Parent).Name));
    }

    [InstallFact]
    public void A_map_with_no_trigger_file_gets_one_with_a_category_for_its_first_trigger()
    {
        var trial = new Trial(store: null);

        trial.Add(TriggerItemKind.Trigger, trial.Root);
        trial.Edit(edits => edits.AddVariable(new VariableInput("Count", "integer", false, 1, ""), trial.Root));

        Assert.Equal([MapTriggers.FileName, MapCustomTextTriggers.FileName], trial.Save());
        trial.Reopen();
        var tree = trial.Triggers.Tree;
        Assert.Equal(
            [TriggerItemKind.Root, TriggerItemKind.Category, TriggerItemKind.Trigger, TriggerItemKind.Variable],
            tree.Select(item => item.Kind));
        Assert.Equal([null, tree[0].Id, tree[1].Id, tree[1].Id], tree.Select(item => item.Parent));
        Assert.Equal(1, trial.Written().TriggerItemCounts[TriggerItemType.Gui]);
    }

    [InstallFact]
    public void A_renamed_trigger_is_followed_by_what_names_it()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var other = trial.Add(TriggerItemKind.Trigger);
        var run = trial.AddFunction(other, FunctionKind.Action, "ConditionalTriggerExecute");
        trial.Set(other, run + "/p0", ParameterKind.Variable, "gg_trg_Untitled_Trigger_001");

        trial.Edit(edits => edits.Rename(id, "Wave-1 Start"));

        var parameter = Assert.Single(trial.Parameters(other));
        Assert.Equal("gg_trg_Wave_1_Start", parameter.Value);
        Assert.Equal("Wave-1 Start <gen>", parameter.Text);
    }

    [InstallFact]
    public void Deleting_a_category_takes_every_trigger_in_it_even_one_that_names_another()
    {
        var trial = new Trial();
        var category = trial.Add(TriggerItemKind.Category, trial.Root);
        var first = trial.Add(TriggerItemKind.Trigger, category);
        var second = trial.Add(TriggerItemKind.Trigger, category);
        var run = trial.AddFunction(second, FunctionKind.Action, "ConditionalTriggerExecute");
        trial.Set(second, run + "/p0", ParameterKind.Variable, "gg_trg_Untitled_Trigger_001");

        trial.Edit(edits => edits.Delete(category));

        Assert.Equal(3, trial.Triggers.Tree.Count);
        Assert.DoesNotContain(trial.Written().TriggerItems, item => item.Id == first || item.Id == second);
    }

    [InstallFact]
    public void Deleting_a_comment_clears_nothing_that_names_a_trigger()
    {
        var trial = new Trial();
        var trigger = trial.Add(TriggerItemKind.Trigger);
        trial.Edit(edits => edits.Rename(trigger, "A B"));
        var other = trial.Add(TriggerItemKind.Trigger);
        var run = trial.AddFunction(other, FunctionKind.Action, "ConditionalTriggerExecute");
        trial.Set(other, run + "/p0", ParameterKind.Variable, "gg_trg_A_B");
        var comment = trial.Add(TriggerItemKind.Comment);
        trial.Edit(edits => edits.Rename(comment, "A B"));

        trial.Edit(edits => edits.Delete(comment));
        Assert.Equal(ParameterKind.Variable, trial.Parameters(other)[0].Kind);

        trial.Edit(edits => edits.Delete(trigger));
        Assert.Equal(ParameterKind.None, trial.Parameters(other)[0].Kind);
    }

    [InstallFact]
    public void Renaming_a_trigger_that_is_text_renames_it_in_its_code()
    {
        var trial = new Trial(BomberCommand);
        var custom = trial.Triggers.Tree.First(item => item.Kind == TriggerItemKind.Custom);
        var before = MapScript.TriggerNames.Identifier(custom.Name);
        Assert.Contains("InitTrig_" + before, trial.View(custom.Id).Code);

        // Names of another trigger that begin with this one's.
        var others = $"gg_trg_{before}_Bar InitTrig_{before}_Bar Trig_{before}_Bar_Actions";
        trial.Edit(edits => edits.SetCode(custom.Id, $"{trial.View(custom.Id).Code}\n// {others}\ncall Trig_{before}_Actions()"));

        trial.Edit(edits => edits.Rename(custom.Id, "Renamed Here"));

        var code = trial.View(custom.Id).Code!;
        Assert.Contains("InitTrig_Renamed_Here", code);
        Assert.Contains("call Trig_Renamed_Here_Actions()", code);
        Assert.Contains("// " + others, code);
        Assert.DoesNotContain("InitTrig_" + before, code.Replace(others, ""));
    }

    [InstallFact]
    public void The_end_of_a_script_never_reaches_the_page_and_is_written_as_World_Editor_does()
    {
        var trial = new Trial(InstallMaps.ForgottenHollow);
        var file = trial.File(MapCustomTextTriggers.FileName);
        var script = trial.Triggers.Tree.First(item => item.Kind == TriggerItemKind.Script).Id;
        var code = trial.View(script).Code!;
        Assert.DoesNotContain('\0', code);

        trial.Edit(edits => edits.SetCode(script, code + "-- more"));
        Assert.Equal([MapCustomTextTriggers.FileName], trial.Save());
        trial.Edit(edits => edits.SetCode(script, code));
        trial.Save();

        Assert.Equal(file, trial.File(MapCustomTextTriggers.FileName));
        Assert.Equal(TriggersError.BadTriggerText, trial.Refused(edits => edits.SetCode(script, "a\0b")));
        Assert.Equal(TriggersError.BadTriggerText, trial.Refused(edits => edits.SetCode(script, "\ud800")));
    }

    [InstallFact]
    public void Names_are_checked()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        trial.Edit(edits => edits.Rename(id, "A B"));
        var other = trial.Add(TriggerItemKind.Trigger);

        Assert.Equal(TriggersError.NameTaken, trial.Refused(edits => edits.Rename(other, "Melee Initialization")));
        Assert.Equal(TriggersError.NameTaken, trial.Refused(edits => edits.Rename(other, "A_B")));
        Assert.Equal(TriggersError.BadName, trial.Refused(edits => edits.Rename(other, "   ")));
        Assert.Equal(TriggersError.BadName, trial.Refused(edits => edits.Rename(other, "One\nTwo")));
    }

    [InstallFact]
    public void A_category_moves_with_what_is_in_it_and_not_into_itself()
    {
        var trial = new Trial();
        var outer = trial.Add(TriggerItemKind.Category, trial.Root);
        var inner = trial.Add(TriggerItemKind.Category, outer);
        var trigger = trial.Add(TriggerItemKind.Trigger, inner);

        Assert.Equal(TriggersError.BadPlace, trial.Refused(edits => edits.Move(outer, inner, 0)));
        trial.Edit(edits => edits.Move(inner, trial.Root, 0));

        Assert.Equal([trial.Root, inner, trigger, trial.Triggers.Tree[3].Id, trial.Triggers.Tree[4].Id, outer], trial.Triggers.Tree.Select(item => item.Id));
        Assert.Equal("Initialization", trial.Triggers.Tree[3].Name);
        Assert.Equal(inner, trial.Triggers.Tree[2].Parent);
        trial.Reopen();
        Assert.Equal(inner, trial.Triggers.Tree[1].Id);
    }

    [Fact]
    public void An_item_s_place_below_0_counts_as_the_first()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of("[TriggerActions]\nDoNothing=0,nothing\n"));
        var (category, trigger) = document.Edit(edits => (edits.Add(TriggerItemKind.Category, 0), edits.Add(TriggerItemKind.Trigger, 0)));

        document.Edit(edits => edits.Move(trigger, category, -1));

        Assert.Equal(category, document.Tree.Single(item => item.Id == trigger).Parent);
    }

    [InstallFact]
    public void Options_change_one_by_one_and_a_comment_takes_several_lines()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);

        trial.Edit(edits => edits.SetOptions(id, new TriggerOptions(Enabled: false)));
        trial.Edit(edits => edits.SetOptions(id, new TriggerOptions(Description: "One\nTwo")));

        var written = trial.Written(id);
        Assert.Equal((false, true, "One\r\nTwo"), (written.IsEnabled, written.IsInitiallyOn, written.Description));
    }

    [InstallFact]
    public void An_item_that_is_not_there_is_refused()
    {
        var trial = new Trial();
        var comment = trial.Add(TriggerItemKind.Comment);

        Assert.All<Action<TriggerEdits>>(
            [
                edits => edits.Rename(1, "A"), edits => edits.Delete(trial.Root), edits => edits.SetCode(comment, "A"),
                edits => edits.Add(TriggerItemKind.Trigger, comment),
                edits => edits.AddFunction(comment, new FunctionPlace(), FunctionKind.Action, "DoNothing"),
            ],
            make => Assert.Equal(TriggersError.NotThere, trial.Refused(make)));
    }

    // A place is one on the grid of its category.
    [Fact]
    public void A_card_leaves_its_place_behind_when_it_goes_to_another_category()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of("[TriggerActions]"));
        var root = document.Tree[0].Id;
        var (one, other) = document.Edit(edits => (edits.Add(TriggerItemKind.Category, root), edits.Add(TriggerItemKind.Category, root)));
        var (id, second) = document.Edit(edits => (edits.Add(TriggerItemKind.Trigger, one), edits.Add(TriggerItemKind.Trigger, one)));
        Put(document, (id, new CardPlace(0, 0, false)), (second, new CardPlace(60, 180, false)));

        document.Edit(edits => edits.Move(id, one, 1));
        Assert.Equal(new CardPlace(0, 0, false), PlaceOf(id));

        document.Edit(edits => edits.Move(id, other, 0));
        Assert.Null(PlaceOf(id));

        // The grid of a category goes along with it.
        document.Edit(edits => edits.Move(one, other, 0));
        Assert.Equal(new CardPlace(60, 180, false), PlaceOf(second));

        CardPlace? PlaceOf(int card) => document.State.Places.GetValueOrDefault(card);
    }

    // As the file has them of a version of the editor that shows a grid.
    private static void Put(TriggerDocument document, params (int Id, CardPlace Place)[] cards) =>
        document.State = document.State with
        {
            Places = document.State.Places.SetItems(cards.Select(card => KeyValuePair.Create(card.Id, card.Place))),
        };

    // To clear the uses of each by itself takes seconds in a map with many triggers.
    [Fact]
    public void The_uses_of_all_in_a_category_are_cleared_at_once()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of(
            """
            [TriggerTypes]
            AnyGlobal=0,0,0,X
            Null=0,0,0,X
            integer=0,1,1,X
            trigger=0,1,1,X
            [TriggerActions]
            SetVariable=0,AnyGlobal,Null
            TriggerExecute=0,trigger
            """));
        var stays = document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        var category = document.Edit(edits => edits.Add(TriggerItemKind.Category, document.Tree[0].Id));
        document.Edit(edits =>
        {
            for (var i = 0; i < 3; i++)
            {
                edits.AddVariable(new VariableInput($"Count{i}", "integer", false, 1, ""), category);
                edits.Rename(edits.Add(TriggerItemKind.Trigger, category), $"Goes {i}");
                edits.SetParameter(
                    stays, edits.AddFunction(stays, new FunctionPlace(), FunctionKind.Action, "SetVariable") + "/p0", ParameterKind.Variable, $"Count{i}");
                edits.SetParameter(
                    stays, edits.AddFunction(stays, new FunctionPlace(), FunctionKind.Action, "TriggerExecute") + "/p0", ParameterKind.Variable, $"gg_trg_Goes_{i}");
            }
        });
        var before = document.State.Renamed.Count;

        document.Edit(edits => edits.Delete(category));

        Assert.All(document.State.Live.OfType<TriggerDefinition>().Single().Functions, function => Assert.Equal("", function.Parameters[0].Value));
        Assert.Equal(6, Assert.Single(document.State.Renamed.Skip(before)).Count);
        Assert.Empty(document.State.Variables);
    }

    // World Editor's file has a number for every item there ever was, and lists those that are gone.
    [Fact]
    public void A_deleted_item_is_listed_and_still_counted()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of("[TriggerActions]"));
        var category = document.Edit(edits => edits.Add(TriggerItemKind.Category, 0));
        var ids = Enumerable.Range(0, 3).Select(_ => document.Edit(edits => edits.Add(TriggerItemKind.Trigger, category))).ToList();

        document.Edit(edits => edits.Delete(ids[1]));
        document = TriggerDocument.Read(document.FilesFor(_ => null).ToDictionary().GetValueOrDefault, MadeCatalog.Of("[TriggerActions]"));

        Assert.Null(document.Problem);
        Assert.Equal((TriggerItemType.Gui, 1), document.State.Items.OfType<DeletedTriggerItem>().Select(item => (item.Type, item.Id)).Single());
        Assert.Equal(3, document.State.Counts[TriggerItemType.Gui]);
        Assert.Equal(ids[2] + 1, document.Edit(edits => edits.Add(TriggerItemKind.Trigger, category)));
    }

    // As in the campaigns' maps.
    [Fact]
    public void Two_categories_can_have_the_same_name()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of("[TriggerActions]"));
        var other = document.Edit(edits => (edits.Add(TriggerItemKind.Category, 0), edits.Add(TriggerItemKind.Category, 0)).Item2);

        document.Edit(edits => edits.Rename(other, document.Tree[1].Name));

        Assert.Equal(document.Tree[1].Name, document.Tree[2].Name);
    }
}
