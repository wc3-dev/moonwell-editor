namespace MoonwellEditor.Triggers.Tests;

public sealed class ReadyValueTests
{
    private readonly Trial _trial = new() { Things = [new MapThing("rect", "gg_rct_Graveyard", "Graveyard")] };
    private readonly int _id;

    public ReadyValueTests() => _id = _trial.Add(TriggerItemKind.Trigger);

    [InstallFact]
    public void The_tables_name_functions_that_the_game_has()
    {
        var catalog = InstallCatalog.Catalog;
        Assert.DoesNotContain(EventValues.Calls, name => catalog.Function(FunctionKind.Call, name) == null);
        Assert.Empty(OftenUsed.Functions.SelectMany(each => each.Value.Where(name => catalog.Function(each.Key, name) is not { Offered: true })));
        Assert.DoesNotContain(OftenUsed.Values.Values.SelectMany(each => each), name => catalog.Function(FunctionKind.Call, name) == null);
        var kinds = new[] { FunctionKind.Event, FunctionKind.Condition, FunctionKind.Action };
        Assert.DoesNotContain(OftenUsed.AlsoCalled.Keys, name => !kinds.Any(kind => catalog.Function(kind, name) != null));

        // Each event about a unit is one that it is known what it tells.
        var events = catalog.Presets.Where(preset => preset.Type is "playerunitevent" or "unitevent").ToList();
        foreach (var (name, type) in new[] { ("TriggerRegisterAnyUnitEventBJ", "playerunitevent"), ("TriggerRegisterUnitEvent", "unitevent") })
        {
            var path = _trial.AddFunction(_id, FunctionKind.Event, name);
            foreach (var preset in events.Where(preset => preset.Type == type))
            {
                _trial.Set(_id, $"{path}/p{(type == "unitevent" ? 1 : 0)}", ParameterKind.Preset, preset.Key);
                Assert.NotEmpty(EventValues.Empty(catalog, _trial.Written(_id)));
            }

            _trial.Edit(edits => edits.DeleteFunction(_id, path));
        }
    }

    [InstallFact]
    public void A_value_is_offered_what_the_event_tells_and_told_what_it_does_not()
    {
        _trial.AddFunction(_id, FunctionKind.Event, "TriggerRegisterAnyUnitEventBJ");
        var create = _trial.AddFunction(_id, FunctionKind.Action, "CreateNUnitsAtLoc");

        var player = _trial.Choices(_id, create + "/p2");
        Assert.Equal(["Owner of (Triggering unit)", "Owner of (Killing unit)", "Triggering player"], Usual(player));
        Assert.Equal((MapPick.Unit, "Owner of {name}"), (Assert.Single(player.Clicks).What, player.Clicks[0].Text));

        var point = _trial.Choices(_id, create + "/p3");
        Assert.Equal(["Position of (Triggering unit)", "Position of (Killing unit)", "Center of Graveyard <gen>"], Usual(point));
        Assert.Equal(
            [MapPick.Unit, MapPick.Item, MapPick.Destructable, MapPick.Region, MapPick.Camera, MapPick.Point],
            point.Clicks.Select(click => click.What));

        var unit = _trial.Choices(_id, _trial.AddFunction(_id, FunctionKind.Action, "KillUnit") + "/p0").Functions.ToDictionary(each => each.Value);
        Assert.False(unit["GetKillingUnitBJ"].Empty);
        Assert.False(unit["GetDyingUnit"].Empty);
        Assert.True(unit["GetTrainedUnit"].Empty);
        Assert.False(unit["GetEnumUnit"].Empty);
    }

    [InstallFact]
    public void Another_name_of_the_triggering_unit_is_offered_as_a_unit_and_found_for_what_is_made_of_it()
    {
        _trial.AddFunction(_id, FunctionKind.Event, "TriggerRegisterAnyUnitEventBJ");
        var compare = _trial.AddFunction(_id, FunctionKind.Condition, "OperatorCompareUnitCode");
        var create = _trial.AddFunction(_id, FunctionKind.Action, "CreateNUnitsAtLoc");
        var kill = _trial.AddFunction(_id, FunctionKind.Action, "KillUnit");

        Assert.Equal(["Triggering unit", "Killing unit", "Dying unit", "Last created unit"], Usual(_trial.Choices(_id, kill + "/p0")));

        // The unit in a unit's type is a unit too, and the type is there by one name.
        Assert.Equal(["Triggering unit", "Killing unit", "Dying unit"], Usual(_trial.Choices(_id, compare + "/p0/p0")));
        var type = _trial.Choices(_id, compare + "/p0");
        Assert.Equal(["Unit-type of (Triggering unit)", "Unit-type of (Killing unit)"], Usual(type));
        Assert.True(Assert.Single(type.Ready, ready => ready.Text == "Unit-type of (Dying unit)").Rare);

        // Also where only one of the numbers is a direction.
        Assert.True(Assert.Single(_trial.Choices(_id, create + "/p4").Ready, ready => ready.Text == "Facing of (Dying unit)").Rare);

        // Another event has another name for it.
        var attacked = InstallCatalog.Catalog.Presets.Single(preset => preset.Code == "EVENT_PLAYER_UNIT_ATTACKED");
        _trial.Set(_id, _trial.View(_id).Events[0].Path + "/p0", ParameterKind.Preset, attacked.Key);
        Assert.Equal(["Triggering unit", "Attacking unit", "Attacked unit"], Usual(_trial.Choices(_id, compare + "/p0/p0")));
    }

    [InstallFact]
    public void Nothing_is_empty_in_a_trigger_that_others_run()
    {
        var kill = _trial.AddFunction(_id, FunctionKind.Action, "KillUnit");

        Assert.DoesNotContain(_trial.Choices(_id, kill + "/p0").Functions, function => function.Empty);
        Assert.Empty(Usual(_trial.Choices(_id, kill + "/p0")));
    }

    [InstallFact]
    public void An_event_is_offered_nothing_that_is_not_there_yet()
    {
        var path = _trial.AddFunction(_id, FunctionKind.Event, "TriggerRegisterUnitEvent");
        _trial.AddFunction(_id, FunctionKind.Event, "TriggerRegisterAnyUnitEventBJ");

        var unit = _trial.Choices(_id, path + "/p0");

        Assert.Empty(unit.Ready);
        Assert.Equal(MapPick.Unit, Assert.Single(unit.Clicks).What);
        Assert.DoesNotContain(unit.Functions, function => function.Empty);
    }

    [InstallFact]
    public void What_the_actions_before_made_and_the_loop_goes_over_is_at_hand()
    {
        var before = _trial.AddFunction(_id, FunctionKind.Action, "KillUnit");
        _trial.AddFunction(_id, FunctionKind.Action, "CreateNUnitsAtLoc");
        var loop = _trial.AddFunction(_id, FunctionKind.Action, "ForGroupMultiple");
        var inside = _trial.AddFunction(_id, FunctionKind.Action, "KillUnit", new FunctionPlace(loop));

        Assert.Empty(Usual(_trial.Choices(_id, before + "/p0")));
        Assert.Equal(["Picked unit", "Last created unit"], Usual(_trial.Choices(_id, inside + "/p0")));

        // A condition that units are matched by goes over them too.
        _trial.Set(_id, loop + "/p0", ParameterKind.Function, "GetUnitsInRectMatching");
        _trial.Set(_id, loop + "/p0/p1", ParameterKind.Function, "OperatorCompareBoolean");
        _trial.Set(_id, loop + "/p0/p1/p0", ParameterKind.Function, "IsUnitType");
        Assert.Equal(["Matching unit", "Last created unit"], Usual(_trial.Choices(_id, loop + "/p0/p1/p0/p0")));
    }

    [InstallFact]
    public void A_value_is_set_with_what_is_in_it_as_one_edit()
    {
        var create = _trial.AddFunction(_id, FunctionKind.Action, "CreateNUnitsAtLoc");
        var killer = new GivenValue(ParameterKind.Function, "GetKillingUnitBJ", null);

        _trial.Edit(edits => edits.SetParameter(_id, create + "/p2", new GivenValue(ParameterKind.Function, "GetOwningPlayer", [killer])));

        Assert.Equal("(Owner of (Killing unit))", _trial.Parameters(_id)[2].Text);
        Assert.Equal(
            TriggersError.NotThere,
            _trial.Refused(edits => edits.SetParameter(
                _id, create + "/p2", new GivenValue(ParameterKind.Function, "GetOwningPlayer", [killer, killer]))));

        // What it is made of has to fit too.
        Assert.Equal(
            TriggersError.NotThere,
            _trial.Refused(edits => edits.SetParameter(
                _id, create + "/p2", new GivenValue(ParameterKind.Function, "GetOwningPlayer", [new GivenValue(ParameterKind.Function, "GetEventDamage", null)]))));
    }

    [InstallFact]
    public void Every_ready_value_can_be_set()
    {
        _trial.AddVariable("Boss", "unit");
        _trial.AddVariable("Count", "integer");
        _trial.AddFunction(_id, FunctionKind.Event, "TriggerRegisterAnyUnitEventBJ");
        _trial.AddFunction(_id, FunctionKind.Action, "CreateNUnitsAtLoc");
        var actions = new[]
        {
            "CreateNUnitsAtLoc", "DisplayTextToForce", "KillUnit", "ForGroupMultiple", "SetUnitLifePercentBJ", "UnitAddItemByIdSwapped",
            "AdjustPlayerStateBJ", "PauseUnitBJ", "SetUnitOwner",
        };
        foreach (var action in actions)
        {
            var path = _trial.AddFunction(_id, FunctionKind.Action, action);
            for (var index = 0; index < InstallCatalog.Catalog.Function(FunctionKind.Action, action)!.Arguments.Count; index++)
            {
                foreach (var ready in _trial.Choices(_id, $"{path}/p{index}").Ready)
                {
                    _trial.Edit(edits => edits.SetParameter(_id, $"{path}/p{index}", ready.Value));
                    var shown = _trial.View(_id).Actions[^1].Sentence.Select(part => part.Parameter).Single(each => each?.Path == $"{path}/p{index}");
                    Assert.Equal(ready.Text, ViewMaker.Bare(shown!.Text));
                }
            }
        }
    }

    [InstallFact]
    public void A_number_tells_its_limits_and_whether_it_is_an_angle()
    {
        _trial.AddFunction(_id, FunctionKind.Event, "TriggerRegisterAnyUnitEventBJ");
        var create = _trial.AddFunction(_id, FunctionKind.Action, "CreateNUnitsAtLoc");
        var life = _trial.AddFunction(_id, FunctionKind.Action, "SetUnitLifePercentBJ");

        Assert.Equal(new NumberRange(true, false, 1, null), _trial.Choices(_id, create + "/p0").Number);
        Assert.Equal(new NumberRange(false, true, 0, 360), _trial.Choices(_id, create + "/p4").Number);
        Assert.Equal(["Facing of (Triggering unit)", "Facing of (Killing unit)"], Usual(_trial.Choices(_id, create + "/p4")));
        Assert.Equal(["Percentage life of (Triggering unit)", "Percentage life of (Killing unit)", "Percentage life of (Last created unit)"], Usual(_trial.Choices(_id, life + "/p1")));
        Assert.Equal(new NumberRange(false, false, 0, 100), _trial.Choices(_id, life + "/p1").Number);
        Assert.Null(_trial.Choices(_id, life + "/p0").Number);
    }

    private static IEnumerable<string> Usual(ParameterChoices choices) => choices.Ready.Where(ready => !ready.Rare).Select(ready => ready.Text);
}
