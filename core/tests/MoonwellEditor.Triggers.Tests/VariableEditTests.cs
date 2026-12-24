using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

public sealed class VariableEditTests
{
    // A trigger that waits for as long as a variable says.
    private static (Trial Trial, int Trigger, int Variable) Waiting()
    {
        var trial = new Trial();
        var trigger = trial.Add(TriggerItemKind.Trigger);
        var wait = trial.AddFunction(trigger, FunctionKind.Action, "TriggerSleepAction");
        var variable = trial.AddVariable("Delay", "real", "1.5");
        trial.Set(trigger, wait + "/p0", ParameterKind.Variable, "Delay");
        return (trial, trigger, variable);
    }

    private static VariableInput Real(string name, bool isArray = false) => new(name, "real", isArray, 4, "");

    [InstallTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_renamed_variable_is_renamed_everywhere(bool asItem)
    {
        var (trial, trigger, variable) = Waiting();

        trial.Edit(edits =>
        {
            if (asItem)
            {
                edits.Rename(variable, "Pause");
            }
            else
            {
                edits.SetVariable(variable, new VariableInput("Pause", "real", false, 1, "1.5"));
            }
        });

        var written = trial.Written();
        var definition = Assert.Single(written.Variables);
        Assert.Equal(
            ("Pause", "real", false, 1, "1.50"),
            (definition.Name, definition.Type, definition.IsArray, definition.ArraySize, definition.InitialValue));
        Assert.Equal("Pause", written.TriggerItems.OfType<TriggerVariableDefinition>().Single().Name);
        Assert.Equal("Pause", trial.Parameters(trigger)[0].Text);
        Assert.Equal(TriggersError.BadName, trial.Refused(edits => edits.Rename(variable, "not a name")));
    }

    [InstallFact]
    public void A_deleted_variable_leaves_its_parameters_without_a_value()
    {
        var (trial, trigger, variable) = Waiting();

        trial.Edit(edits => edits.Delete(variable));

        Assert.Equal(ParameterKind.None, trial.Parameters(trigger)[0].Kind);
        Assert.Empty(trial.Written().Variables);
    }

    [InstallFact]
    public void Another_type_clears_its_uses_and_an_array_gains_or_loses_its_index()
    {
        var (trial, trigger, variable) = Waiting();

        trial.Edit(edits => edits.SetVariable(variable, Real("Delay", isArray: true)));
        Assert.Equal("Delay[0]", trial.Parameters(trigger)[0].Text);

        trial.Edit(edits => edits.SetVariable(variable, Real("Delay")));
        Assert.Equal("Delay", trial.Parameters(trigger)[0].Text);

        trial.Edit(edits => edits.SetVariable(variable, new VariableInput("Delay", "integer", false, 1, "")));
        Assert.Equal(ParameterKind.None, trial.Parameters(trigger)[0].Kind);
    }

    [InstallFact]
    public void Names_are_checked()
    {
        var trial = new Trial();
        var variable = trial.AddVariable("delay", "real");
        trial.AddVariable("Pause", "real");

        trial.Edit(edits => edits.SetVariable(variable, Real("Delay")));
        Assert.Equal("Delay", trial.Triggers.Tree.Single(item => item.Id == variable).Name);

        Assert.Equal(TriggersError.NameTaken, trial.Refused(edits => edits.SetVariable(variable, Real("pause"))));
        Assert.All(["1st", "Ends_", "", "A B", "Größe", "Line\n"], name => Assert.Equal(
            TriggersError.BadName, trial.Refused(edits => edits.AddVariable(Real(name), trial.Category))));
    }

    [InstallFact]
    public void What_it_starts_with_is_checked_by_its_type()
    {
        var trial = new Trial();

        Assert.All<(string Type, string Initial)>(
            [
                ("integer", "abc"), ("integer", "1.5"), ("real", "1e5"), ("boolean", "maybe"), ("unit", "someone"),
                ("player", "Every02Seconds"), ("unitcode", "footman"),
            ],
            each => Assert.Equal(TriggersError.BadTriggerValue, trial.Refused(edits => edits.AddVariable(
                new VariableInput("Wrong", each.Type, false, 1, each.Initial), trial.Category))));

        trial.AddVariable("A", "integer", "5");
        trial.AddVariable("B", "boolean", "true");
        trial.AddVariable("C", "unitcode", "hfoo");
        trial.AddVariable("D", "string", "any text");
        trial.AddVariable("E", "player", "Player00");
        Assert.Equal(5, trial.Written().Variables.Count);
        Assert.Equal(
            ["5", "True", "Footman", "any text", "Player 1 (Red)"],
            trial.Triggers.Cards(trial.Category, trial).Select(card => card.Variable?.InitialText).OfType<string>());
    }

    [InstallFact]
    public void One_that_moves_is_in_the_category_in_both_places_of_the_file()
    {
        var (trial, _, variable) = Waiting();
        var category = trial.Add(TriggerItemKind.Category, trial.Root);

        trial.Edit(edits => edits.Move(variable, category, 0));

        var written = trial.Written();
        Assert.Equal(category, written.Variables.Single().ParentId);
        Assert.Equal(category, written.TriggerItems.OfType<TriggerVariableDefinition>().Single().ParentId);
    }
}
