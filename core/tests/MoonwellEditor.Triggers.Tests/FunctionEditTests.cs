using System.Text.Json;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Info;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

public sealed class FunctionEditTests
{
    private const FunctionKind Event = FunctionKind.Event;
    private const FunctionKind Condition = FunctionKind.Condition;
    private const FunctionKind Action = FunctionKind.Action;

    [InstallFact]
    public void A_function_starts_with_the_games_values_and_reads_as_its_sentence()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        trial.AddFunction(id, Event, "TriggerRegisterTimerEventPeriodic");
        trial.AddFunction(id, Action, "CreateNUnitsAtLoc");

        var view = trial.View(id);

        Assert.Equal("Every 2.00 seconds of game time", Trial.Sentence(view.Events[0]));
        Assert.Equal(
            "Create 1 Footman for Player 1 (Red) at (Center of (Playable map area)) facing Default building facing (270) degrees",
            Trial.Sentence(view.Actions[0]));
        Assert.Equal(("TC_UNIT", "Create Units Facing Angle"), (view.Actions[0].Category, view.Actions[0].Title));
        Assert.Equal(2, trial.Written(id).Functions.Count);
    }

    // The game's file has the key of a text for the one, and a point where the other takes a region.
    [InstallFact]
    public void A_default_is_World_Editors_text_and_one_that_does_not_fit_is_left_out()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        trial.AddFunction(id, Action, "CustomDefeatBJ");
        var condition = trial.AddFunction(id, FunctionKind.Condition, "OperatorCompareBoolean");

        trial.Set(id, condition + "/p0", ParameterKind.Function, "RectContainsItem");

        Assert.Equal((ParameterKind.Value, "Defeat!"), (trial.Parameters(id)[1].Kind, trial.Parameters(id)[1].Value));
        var inside = Trial.Parameters(Trial.Parameters(trial.View(id).Conditions[0])[0].Function!);
        Assert.Equal([ParameterKind.Function, ParameterKind.None], inside.Select(parameter => parameter.Kind));
    }

    [InstallFact]
    public void Every_function_of_the_game_can_be_added_shown_and_written()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var functions = InstallCatalog.Catalog.Functions.Where(function => function.Kind != FunctionKind.Call).ToList();

        trial.Edit(edits => functions.ForEach(function => edits.AddFunction(id, new FunctionPlace(), function.Kind, function.Name)));

        var view = trial.View(id);
        Assert.Equal(functions.Count, view.Events.Count + view.Conditions.Count + view.Actions.Count);
        Assert.Equal(functions.Select(function => function.Name), trial.Written(id).Functions.Select(function => function.Name));
    }

    // "Concatenate Strings" joins two texts, so each piece is a function in a parameter of the one before it. A real map has 16
    // functions in each other (Hive's Revenge II).
    [Fact]
    public void A_text_joined_from_many_pieces_can_be_sent_to_the_page()
    {
        var made = TriggerDocument.Read(_ => null, MadeCatalog.Of("""
            [TriggerTypes]
            string=0,1,1,WESTRING_TRIGTYPE_string
            [TriggerActions]
            Show=0,string
            _Show_Parameters="Show ",~Text
            [TriggerCalls]
            OperatorString=0,1,string,string,string
            _OperatorString_Parameters=~String," + ",~String
            """));
        var category = made.Edit(edits => edits.Add(TriggerItemKind.Category, made.Tree[0].Id));
        var trigger = made.Edit(edits => edits.Add(TriggerItemKind.Trigger, category));
        var action = made.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), Action, "Show"));
        var path = action + "/p0";
        made.Edit(edits =>
        {
            for (var pieces = 1; pieces < 200; pieces++)
            {
                edits.SetParameter(trigger, path, ParameterKind.Function, "OperatorString");
                edits.SetParameter(trigger, path + "/p0", ParameterKind.Value, "a");
                path += "/p1";
            }

            edits.SetParameter(trigger, path, ParameterKind.Value, "end");
        });

        var sent = JsonSerializer.Serialize(made.Cards(category, new NoNames()), BridgeJson.Answers);

        Assert.Contains($"\"{path}\"", sent);
        Assert.Contains("\"end\"", sent);
    }

    [InstallFact]
    public void A_block_holds_its_functions()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var parent = trial.AddFunction(id, Action, "IfThenElseMultiple");
        trial.AddFunction(id, Action, "DoNothing", new FunctionPlace(parent, 1));
        trial.AddFunction(id, Action, "ReturnAction", new FunctionPlace(parent, 2));
        trial.AddFunction(id, Condition, "OperatorCompareBoolean", new FunctionPlace(parent, 0));

        var blocks = trial.View(id).Actions[0].Blocks;

        Assert.Equal(["If - Conditions", "Then - Actions", "Else - Actions"], blocks.Select(block => block.Title));
        Assert.Equal([Condition, Action, Action], blocks.Select(block => block.Kind));
        Assert.Equal(
            ["OperatorCompareBoolean", "DoNothing", "ReturnAction"],
            blocks.Select(block => Assert.Single(block.Functions).Name));
        Assert.Equal([0, 1, 2], trial.Written(id).Functions[0].ChildFunctions.Select(child => child.Branch));
    }

    [InstallFact]
    public void A_place_is_one_among_those_of_its_kind()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var first = trial.AddFunction(id, Action, "DoNothing");
        var last = trial.AddFunction(id, Action, "ReturnAction");
        var @event = trial.AddFunction(id, Event, "MapInitializationEvent");
        trial.AddFunction(id, Action, "CommentString", new FunctionPlace(Before: first));

        trial.Edit(edits => edits.MoveFunction(id, last, id, new FunctionPlace(Before: first)));

        Assert.Equal(["CommentString", "ReturnAction", "DoNothing"], trial.Actions(id));
        Assert.Single(trial.View(id).Events);
        Assert.Equal(
            TriggersError.NotThere, trial.Refused(edits => edits.MoveFunction(id, last, id, new FunctionPlace(Before: @event))));
    }

    // The page shows an edit only once it is made, and the next one can be sent before that.
    [InstallFact]
    public void A_function_is_found_by_its_path_whatever_was_edited_since()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        trial.AddFunction(id, Action, "ReturnAction");
        var loop = trial.AddFunction(id, Action, "ForLoopAMultiple");
        trial.AddFunction(id, Action, "DoNothing", new FunctionPlace(loop));
        trial.AddFunction(id, Action, "TriggerSleepAction", new FunctionPlace(loop));
        var before = trial.Triggers.State;
        var (first, inside) = (trial.View(id).Actions[0], trial.View(id).Actions[1].Blocks[0].Functions);

        trial.Edit(edits => edits.DeleteFunction(id, inside[0].Path));
        trial.Set(id, Trial.Parameters(inside[1])[0].Path, ParameterKind.Value, "9");
        trial.Edit(edits => edits.DeleteFunction(id, first.Path));

        Assert.Equal("Wait 9.00 seconds", Trial.Sentence(Assert.Single(Assert.Single(trial.View(id).Actions).Blocks[0].Functions)));

        // One that has gone takes no other with it, and nothing goes before it.
        Assert.All<Action<TriggerEdits>>(
            [
                edits => edits.DeleteFunction(id, first.Path),
                edits => edits.EnableFunction(id, inside[0].Path, false),
                edits => edits.MoveFunction(id, loop, id, new FunctionPlace(Before: first.Path)),
                edits => edits.AddFunction(id, new FunctionPlace(loop, 0, first.Path), Action, "DoNothing"),
            ],
            make => Assert.Equal(TriggersError.NotThere, trial.Refused(make)));

        trial.Triggers.State = before;
        trial.Edit(edits => edits.DeleteFunction(id, inside[1].Path));
        Assert.Equal(["ReturnAction", "ForLoopAMultiple"], trial.Actions(id));
        Assert.Equal("DoNothing", Assert.Single(trial.View(id).Actions[1].Blocks[0].Functions).Name);
    }

    [InstallFact]
    public void A_function_that_goes_before_itself_stays()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var first = trial.AddFunction(id, Action, "DoNothing");
        trial.AddFunction(id, Action, "ReturnAction");
        var before = trial.Triggers.State;

        trial.Edit(edits => edits.MoveFunction(id, first, id, new FunctionPlace(Before: first)));

        Assert.Same(before, trial.Triggers.State);
    }

    [InstallFact]
    public void A_function_moves_into_a_block_and_out_of_it()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var first = trial.AddFunction(id, Action, "DoNothing");
        var parent = trial.AddFunction(id, Action, "IfThenElseMultiple");
        trial.AddFunction(id, Action, "ReturnAction", new FunctionPlace(parent, 2));

        trial.Edit(edits => edits.MoveFunction(id, first, id, new FunctionPlace(parent, 1)));

        var blocks = Assert.Single(trial.View(id).Actions).Blocks;
        Assert.Equal(["DoNothing", "ReturnAction"], blocks.Skip(1).Select(block => Assert.Single(block.Functions).Name));

        trial.Edit(edits => edits.MoveFunction(id, first, id, new FunctionPlace()));

        Assert.Equal(["IfThenElseMultiple", "DoNothing"], trial.Actions(id));
        Assert.Null(trial.Written(id).Functions[1].Branch);
    }

    // The page keeps by it which blocks are closed.
    [InstallFact]
    public void A_function_has_its_number_through_edits_moves_and_undo_and_another_never_has_it()
    {
        var trial = new Trial();
        var (id, other) = (trial.Add(TriggerItemKind.Trigger), trial.Add(TriggerItemKind.Trigger));
        trial.AddFunction(id, Action, "DoNothing");
        var parent = trial.AddFunction(id, Action, "IfThenElseMultiple");
        trial.AddFunction(id, Action, "TriggerSleepAction", new FunctionPlace(parent, 1));
        var (before, numbers) = (trial.Triggers.State, Numbers(id));
        Assert.Equal(3, numbers.Values.Distinct().Count());

        trial.Edit(edits => edits.DeleteFunction(id, "0"));
        trial.Set(id, "0/c0/p0", ParameterKind.Value, "5");
        Assert.Equal((numbers["IfThenElseMultiple"], numbers["TriggerSleepAction"]), IfAndWait(id));
        trial.Edit(edits => edits.MoveFunction(id, "0", other, new FunctionPlace()));
        Assert.Equal((numbers["IfThenElseMultiple"], numbers["TriggerSleepAction"]), IfAndWait(other));
        trial.Triggers.State = before;
        Assert.Equal(numbers, Numbers(id));

        trial.Triggers.Copy(id, parent);
        trial.Edit(edits => edits.Paste(other, new FunctionPlace()));
        trial.Edit(edits => edits.ChangeFunction(id, "0", "IfThenElseMultiple"));
        Assert.Empty(Numbers(other).Values.Append(trial.View(id).Actions[0].Id).Intersect(numbers.Values));

        Dictionary<string, int> Numbers(int trigger) => Inside(trial.View(trigger).Actions).ToDictionary(each => each.Name, each => each.Id);

        (int If, int Wait) IfAndWait(int trigger) => (Numbers(trigger)["IfThenElseMultiple"], Numbers(trigger)["TriggerSleepAction"]);

        static IEnumerable<FunctionView> Inside(IEnumerable<FunctionView> functions) => functions.SelectMany(function =>
            Inside(function.Blocks.SelectMany(block => block.Functions)).Prepend(function));
    }

    [InstallFact]
    public void A_function_cannot_go_into_itself_or_a_block_of_another_kind()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var outer = trial.AddFunction(id, Action, "IfThenElseMultiple");
        var inner = trial.AddFunction(id, Action, "IfThenElseMultiple", new FunctionPlace(outer, 1));
        var plain = trial.AddFunction(id, Action, "DoNothing");

        Assert.All<Action<TriggerEdits>>(
            [
                edits => edits.MoveFunction(id, outer, id, new FunctionPlace(inner, 1)),
                edits => edits.MoveFunction(id, outer, id, new FunctionPlace(outer, 1)),
                edits => edits.MoveFunction(id, plain, id, new FunctionPlace(outer, 0)),
                edits => edits.MoveFunction(id, plain, id, new FunctionPlace(outer, 3)),
                edits => edits.AddFunction(id, new FunctionPlace(plain, 0), Action, "DoNothing"),
                edits => edits.AddFunction(id, new FunctionPlace(), FunctionKind.Call, "GetTriggerUnit"),
            ],
            make => Assert.Equal(TriggersError.BadPlace, trial.Refused(make)));
    }

    // The file would be refused when it is read again.
    [InstallFact]
    public void Functions_go_no_deeper_into_each_other_than_is_read_again()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var place = new FunctionPlace();
        string? half = null;
        for (var inside = 0; inside < Functions.MostInside; inside++)
        {
            var added = trial.AddFunction(id, Action, "IfThenElseMultiple", place);
            place = new FunctionPlace(added, 1);
            half = inside == Functions.MostInside / 2 ? added : half;
        }

        var before = trial.Triggers.State;
        trial.Triggers.Copy(id, half!);

        Assert.Equal(TriggersError.BadPlace, trial.Refused(edits => edits.AddFunction(id, place, Action, "DoNothing")));
        Assert.Equal(TriggersError.BadPlace, trial.Refused(edits => edits.Paste(id, new FunctionPlace(half, 1))));
        Assert.Same(before, trial.Triggers.State);
        trial.Edit(edits => edits.Paste(id, new FunctionPlace()));
        Assert.Equal(2, trial.Written(id).Functions.Count);
    }

    [InstallFact]
    public void A_function_moves_to_another_trigger()
    {
        var trial = new Trial();
        var from = trial.Add(TriggerItemKind.Trigger);
        var to = trial.Add(TriggerItemKind.Trigger);
        var wait = trial.AddFunction(from, Action, "TriggerSleepAction");
        var other = trial.AddFunction(to, Action, "DoNothing");

        trial.Edit(edits => edits.MoveFunction(from, wait, to, new FunctionPlace(Before: other)));

        Assert.Empty(trial.Actions(from));
        Assert.Equal(["TriggerSleepAction", "DoNothing"], trial.Actions(to));
    }

    [InstallFact]
    public void A_copy_stays_what_it_was_whatever_happens_to_the_trigger()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var wait = trial.AddFunction(id, Action, "TriggerSleepAction");
        trial.Triggers.Copy(id, wait);
        trial.Set(id, wait + "/p0", ParameterKind.Value, "9");
        trial.Edit(edits => edits.Delete(id));

        var other = trial.Add(TriggerItemKind.Trigger);
        trial.Edit(edits => edits.Paste(other, new FunctionPlace()));
        trial.Edit(edits => edits.Paste(other, new FunctionPlace()));
        trial.Set(other, "0/p0", ParameterKind.Value, "5");

        Assert.Equal(["Wait 5.00 seconds", "Wait 2.00 seconds"], trial.View(other).Actions.Select(Trial.Sentence));
    }

    [InstallFact]
    public void A_function_is_changed_switched_off_and_deleted()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var parent = trial.AddFunction(id, Action, "IfThenElseMultiple");
        var child = trial.AddFunction(id, Action, "DoNothing", new FunctionPlace(parent, 2));

        child = trial.Edit(edits => edits.ChangeFunction(id, child, "TriggerSleepAction"));
        trial.Edit(edits => edits.EnableFunction(id, child, false));

        var function = Assert.Single(trial.View(id).Actions[0].Blocks[2].Functions);
        Assert.Equal(("TriggerSleepAction", false), (function.Name, function.Enabled));

        trial.Edit(edits => edits.DeleteFunction(id, child));
        Assert.All(trial.View(id).Actions[0].Blocks, block => Assert.Empty(block.Functions));
    }

    [InstallFact]
    public void A_parameter_takes_each_kind_of_value()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var path = trial.AddFunction(id, Action, "CreateNUnitsAtLoc");
        trial.AddVariable("Spawned", "integer");

        trial.Set(id, path + "/p0", ParameterKind.Variable, "Spawned");
        trial.Set(id, path + "/p1", ParameterKind.Value, "hfoo");
        trial.Set(id, path + "/p2", ParameterKind.Preset, "Player01");
        trial.Set(id, path + "/p3", ParameterKind.Function, "GetUnitLoc");
        trial.Set(id, path + "/p4", ParameterKind.None);

        var parameters = trial.Parameters(id);
        Assert.Equal(
            ["Spawned", "Footman", "Player 2 (Blue)", "(Position of (Triggering unit))", "Direction"],
            parameters.Select(parameter => parameter.Text));
        var inner = Assert.Single(Trial.Parameters(parameters[3].Function!));
        Assert.Equal((path + "/p3/p0", ParameterKind.Function), (inner.Path, inner.Kind));

        trial.Set(id, inner.Path, ParameterKind.Variable, "gg_unit_hfoo_0001");

        Assert.Equal("(Position of Footman 0001 <gen>)", trial.Parameters(id)[3].Text);
    }

    [InstallFact]
    public void A_thing_on_the_map_shows_by_its_own_name()
    {
        var trial = new Trial { Things = [new MapThing("rect", "gg_rct_R__gion", "Région")] };
        var id = trial.Add(TriggerItemKind.Trigger);
        var path = trial.AddFunction(id, Event, "TriggerRegisterEnterRectSimple");

        trial.Set(id, path + "/p0", ParameterKind.Variable, "gg_rct_R__gion");
        Assert.Contains("Région <gen>", Trial.Sentence(trial.View(id).Events[0]));

        // One the map does not have any more.
        trial.Set(id, path + "/p0", ParameterKind.Variable, "gg_rct_Old_Place");
        Assert.Contains("Old Place <gen>", Trial.Sentence(trial.View(id).Events[0]));
    }

    [InstallFact]
    public void An_array_has_an_index()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var path = trial.AddFunction(id, Action, "TriggerSleepAction");
        trial.Edit(edits => edits.AddVariable(new VariableInput("Times", "real", true, 4, ""), trial.Category));

        trial.Set(id, path + "/p0", ParameterKind.Variable, "Times");
        Assert.Equal("Times[0]", trial.Parameters(id)[0].Text);
        trial.Set(id, path + "/p0/i", ParameterKind.Value, "3");

        Assert.Equal("Times[3]", trial.Parameters(id)[0].Text);
        Assert.Equal(path + "/p0/i", trial.Parameters(id)[0].Index!.Path);
    }

    [InstallFact]
    public void Set_variable_takes_a_value_of_the_variables_type()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var set = trial.AddFunction(id, Action, "SetVariable");
        trial.AddVariable("Delay", "real");
        trial.AddVariable("Pause", "real");
        trial.AddVariable("Count", "integer");

        Assert.Equal(TriggersError.NotThere, trial.Refused(edits => edits.SetParameter(id, set + "/p1", ParameterKind.Value, "1")));
        trial.Set(id, set + "/p0", ParameterKind.Variable, "Delay");
        trial.Set(id, set + "/p1", ParameterKind.Value, "1.5");
        Assert.Equal("Set Delay = 1.50", Trial.Sentence(trial.View(id).Actions[0]));

        // Another variable of the type keeps the value, one of another type has none.
        trial.Set(id, set + "/p0", ParameterKind.Variable, "Pause");
        Assert.Equal(ParameterKind.Value, trial.Parameters(id)[1].Kind);
        trial.Set(id, set + "/p0", ParameterKind.Variable, "Count");
        Assert.Equal(ParameterKind.None, trial.Parameters(id)[1].Kind);
    }

    [InstallFact]
    public void A_point_of_the_ground_is_its_coordinates()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var create = trial.AddFunction(id, Action, "CreateNUnitsAtLoc");

        trial.Edit(edits => edits.SetPoint(id, create + "/p3", 512.04, -1e6));

        var point = trial.Parameters(id)[3];
        Assert.Equal((ParameterKind.Function, "Location"), (point.Kind, point.Value));
        Assert.Equal(["512.00", "-1000000.00"], Trial.Parameters(point.Function!).Select(coordinate => coordinate.Value));

        // Only for a parameter that takes a point.
        Assert.Equal(TriggersError.NotThere, trial.Refused(edits => edits.SetPoint(id, create + "/p0", 0, 0)));
    }

    [InstallFact]
    public void A_number_is_only_what_the_script_can_write()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var wait = trial.AddFunction(id, Action, "TriggerSleepAction") + "/p0";

        Assert.All(["soon", "1e5", "NaN", "Infinity", "-Infinity", " 2", ""], value => Assert.Equal(
            TriggersError.BadTriggerValue, trial.Refused(edits => edits.SetParameter(id, wait, ParameterKind.Value, value))));
        Assert.All(["1.5", "-2", ".5", "3."], value => trial.Set(id, wait, ParameterKind.Value, value));
    }

    // JASS takes a number that starts with a zero for octal, and Lua has no plus before one.
    [InstallFact]
    public void A_number_is_stored_as_World_Editor_stores_it()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var create = trial.AddFunction(id, Action, "CreateNUnitsAtLoc");

        Assert.Equal(["10", "5", "-7", "0", "0"], new[] { "010", "+5", "-007", "-0", "0" }.Select(value => Stored("p0", value)));
        Assert.Equal(
            ["5.00", "0.50", "-0.50", "1.25", "0.125", "7.50", "0.00", "3.00"],
            new[] { "5", ".5", "-.5", "1.25", "0.125", "+07.5", "-0", "3." }.Select(value => Stored("p4", value)));
        trial.AddVariable("Delay", "real", "+5");
        Assert.Equal("5.00", trial.Triggers.State.Variables[^1].InitialValue);

        string Stored(string parameter, string value)
        {
            trial.Set(id, $"{create}/{parameter}", ParameterKind.Value, value);
            return trial.Parameters(id)[parameter[1] - '0'].Value;
        }
    }

    [InstallFact]
    public void A_code_is_a_number_or_an_id_of_four_characters()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var weather = trial.AddFunction(id, Action, "AddWeatherEffectSaveLast") + "/p1";

        Assert.All(["storm", "RAh", "RA h", "'RAhr'", "RAh'", ""], value => Assert.Equal(
            TriggersError.BadTriggerValue, trial.Refused(edits => edits.SetParameter(id, weather, ParameterKind.Value, value))));
        Assert.All([("RAhr", "RAhr"), ("1380018290", "1380018290"), ("+007", "7")], each =>
        {
            trial.Set(id, weather, ParameterKind.Value, each.Item1);
            Assert.Equal(each.Item2, trial.Parameters(id)[1].Value);
        });
    }

    // A page's boxes have line ends of their own.
    [InstallFact]
    public void A_text_keeps_its_lines_with_the_line_ends_of_world_editor()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var text = trial.AddFunction(id, Action, "DisplayTextToForce") + "/p1";
        Assert.True(trial.Choices(id, text).Lines);

        trial.Set(id, text, ParameterKind.Value, "Line one\ntwo");
        Assert.Equal("Line one\r\ntwo", trial.Written(id).Functions[0].Parameters[1].Value);

        var before = trial.Triggers.State;
        trial.Set(id, text, ParameterKind.Value, "Line one\ntwo");
        Assert.Same(before, trial.Triggers.State);
        Assert.Equal(
            TriggersError.BadTriggerText, trial.Refused(edits => edits.SetParameter(id, text, ParameterKind.Value, "a\0b")));

        // A line of the script is one line, and so is a number.
        var code = trial.AddFunction(id, Action, "CustomScriptCode") + "/p0";
        var wait = trial.AddFunction(id, Action, "TriggerSleepAction") + "/p0";
        Assert.All([code, wait], path => Assert.False(trial.Choices(id, path).Lines));
    }

    // A script has a number for it, which nobody knows.
    [InstallTheory]
    [InlineData("smart")]
    [InlineData("stop")]
    public void An_order_is_typed_by_its_name_or_number(string name)
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var order = trial.AddFunction(id, FunctionKind.Condition, "OperatorCompareOrderCode") + "/p2";

        trial.Set(id, order, ParameterKind.Value, name);

        var typed = Order();
        Assert.Equal((ParameterKind.Function, $"(Order({name}))"), (typed.Kind, typed.Text));
        trial.Set(id, order, ParameterKind.Value, "851971");
        Assert.Equal((ParameterKind.Value, "851971"), (Order().Kind, Order().Value));
        Assert.Equal(
            TriggersError.BadTriggerValue, trial.Refused(edits => edits.SetParameter(id, order, ParameterKind.Value, "")));

        ParameterView Order() => Trial.Parameters(trial.View(id).Conditions[0])[2];
    }

    [InstallFact]
    public void What_a_parameter_does_not_take_is_refused()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var wait = trial.AddFunction(id, Action, "TriggerSleepAction");
        trial.AddVariable("Count", "integer");

        Assert.All<(string Path, ParameterKind Kind, string Value)>(
            [
                (wait + "/p0", ParameterKind.Preset, "Player00"),
                (wait + "/p0", ParameterKind.Variable, "Count"),
                (wait + "/p0", ParameterKind.Variable, "Nothing"),
                (wait + "/p0", ParameterKind.Function, "GetTriggerUnit"),
                (wait + "/p1", ParameterKind.Value, "1"),
                (wait + "/p0/i", ParameterKind.Value, "1"),
                (wait + "/p0/p0", ParameterKind.Value, "1"),
                (wait + "/c0", ParameterKind.Value, "1"),
                (wait, ParameterKind.Value, "1"),
                ("", ParameterKind.Value, "1"),
                ("9", ParameterKind.Value, "1"),
                (wait + "/", ParameterKind.Value, "1"),
            ],
            each => Assert.Equal(
                TriggersError.NotThere, trial.Refused(edits => edits.SetParameter(id, each.Path, each.Kind, each.Value))));
    }

    // The skin of a unit is one in the game's list, and its own value there is such an id.
    [Fact]
    public void A_whole_number_can_be_an_id_in_single_quotes()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of(
            """
            [TriggerTypes]
            integer=0,1,1,Integer
            [TriggerActions]
            BlzSetUnitSkin=1,integer
            _BlzSetUnitSkin_Parameters="Set skin to ",~Skin
            _BlzSetUnitSkin_Defaults='Hamg'
            """,
            "native BlzSetUnitSkin takes integer skinId returns nothing"));
        var trigger = document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), Action, "BlzSetUnitSkin"));
        Assert.Equal("'Hamg'", Skin());

        document.Edit(edits => edits.SetParameter(trigger, "0/p0", ParameterKind.Value, "'hfoo'"));

        Assert.Equal("'hfoo'", Skin());
        Assert.Contains("    call BlzSetUnitSkin( 'hfoo' )", document.Code(new MapInfo(MapInfoFormatVersion.v31), out _)!.Functions);
        Assert.Contains(
            "BlzSetUnitSkin(FourCC(\"hfoo\"))",
            document.Code(new MapInfo(MapInfoFormatVersion.v31) { ScriptLanguage = ScriptLanguage.Lua }, out _)!.Functions);
        Assert.All(["hfoo", "'hfo'", "'hfoo", "''", "'"], value => Assert.Equal(
            Texts.Get("trigger.notWhole", ("value", value)),
            Assert.Throws<RefusedException>(
                () => document.Edit(edits => edits.SetParameter(trigger, "0/p0", ParameterKind.Value, value))).Message));

        string Skin() => document.Trigger(trigger, new NoNames()).Actions[0].Sentence[1].Parameter!.Value;
    }

    [Theory]
    [InlineData("1000")]
    [InlineData("0100")]
    public void An_object_whose_id_is_all_digits_is_written_by_its_id(string id)
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of(
            """
            [TriggerTypes]
            unitcode=0,1,1,Unit-Type,integer
            [TriggerActions]
            AddUnitToAllStock=1,unitcode
            """,
            "native AddUnitToAllStock takes integer unitId returns nothing"));
        document.Edit(edits =>
        {
            var trigger = edits.Add(TriggerItemKind.Trigger, 0);
            edits.AddFunction(trigger, new FunctionPlace(), Action, "AddUnitToAllStock");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Value, id);
            edits.AddVariable(new VariableInput("Kind", "unitcode", false, 1, id), 0);
        });

        var code = document.Code(new MapInfo(MapInfoFormatVersion.v31), out _)!;

        Assert.Contains($"    call AddUnitToAllStock( '{id}' )", code.Functions);
        Assert.Contains($"    set udg_Kind = '{id}'", code.InitGlobals);
    }

    // What is in one is in its blocks, and only a function in a list has those.
    [Fact]
    public void A_function_with_blocks_is_no_value()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of(
            """
            [TriggerTypes]
            boolexpr=0,0,0,Condition
            [TriggerConditions]
            AndMultiple=0,nothing
            IsReady=0,nothing
            [TriggerActions]
            Ask=0,boolexpr
            """));
        var trigger = document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), Action, "Ask"));

        Assert.Equal("IsReady", Assert.Single(document.Choices(trigger, "0/p0", new NoNames()).Functions).Value);
        Assert.Throws<RefusedException>(
            () => document.Edit(edits => edits.SetParameter(trigger, "0/p0", ParameterKind.Function, "AndMultiple")));
        document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), Condition, "AndMultiple"));
    }

    // An event is made when the map starts, before any unit has triggered something.
    [Fact]
    public void A_function_in_an_event_has_no_value_that_an_event_does_not_take()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of(
            """
            [TriggerTypes]
            player=0,1,1,X
            unit=0,1,1,X
            [TriggerEvents]
            PlayerWins=0,player
            _PlayerWins_Parameters=~Player," wins"
            OwnerWins=0,player
            _OwnerWins_Defaults=GetOwningPlayer
            _OwnerWins_Parameters=~Player," wins"
            [TriggerActions]
            Win=0,player
            _Win_Defaults=GetOwningPlayer
            _Win_Parameters=~Player," wins"
            [TriggerCalls]
            GetOwningPlayer=0,1,player,unit
            _GetOwningPlayer_Defaults=GetTriggerUnit
            _GetOwningPlayer_Parameters="Owner of ",~Unit
            GetTriggerUnit=0,0,unit
            _GetTriggerUnit_Parameters="Triggering unit"
            """));
        var trigger = document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), Event, "PlayerWins"));
        document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), Event, "PlayerWins"));
        document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), Action, "Win"));

        document.Edit(edits => edits.SetParameter(trigger, "0/p0", ParameterKind.Function, "GetOwningPlayer"));
        document.Edit(edits => edits.ChangeFunction(trigger, "1", "OwnerWins"));

        var view = document.Trigger(trigger, new NoNames());
        Assert.Equal(["(Owner of Unit) wins", "(Owner of Unit) wins"], view.Events.Select(Trial.Sentence));
        Assert.Equal("(Owner of (Triggering unit)) wins", Trial.Sentence(view.Actions[0]));
    }
}
