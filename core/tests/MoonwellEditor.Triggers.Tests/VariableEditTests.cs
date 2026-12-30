using System.Text;
using MoonwellEditor.Bridge;
using War3Net.Build.Info;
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
    public void The_triggers_that_an_edit_would_leave_without_a_value_are_named_and_stay_as_they_are()
    {
        var (trial, trigger, variable) = Waiting();
        trial.Edit(edits => edits.Rename(trigger, "Waits"));
        var other = trial.Add(TriggerItemKind.Trigger);
        trial.Edit(edits => edits.Rename(other, "Runs it"));
        var block = trial.AddFunction(other, FunctionKind.Action, "IfThenElseMultiple");
        var run = trial.AddFunction(other, FunctionKind.Action, "ConditionalTriggerExecute", new FunctionPlace(block, 1));
        trial.Set(other, run + "/p0", ParameterKind.Variable, "gg_trg_Waits");
        var before = trial.Triggers.State;
        IReadOnlyList<string> Deleted(int id) => trial.Triggers.Emptied(edits => edits.Delete(id));
        IReadOnlyList<string> Set(VariableInput input) => trial.Triggers.Emptied(edits => edits.SetVariable(variable, input));

        Assert.Equal(["Waits"], Deleted(variable));
        Assert.Equal(["Waits"], Set(new VariableInput("Delay", "integer", false, 1, "")));
        Assert.Equal(["Runs it"], Deleted(trigger));

        // What a category has in it goes with it.
        Assert.Empty(Deleted(trial.Category));
        Assert.Empty(Deleted(other));
        Assert.Empty(Set(Real("Pause", isArray: true)));
        Assert.Same(before, trial.Triggers.State);
    }

    [InstallFact]
    public void A_trigger_whose_functions_are_not_in_the_script_is_not_named()
    {
        var (trial, trigger, variable) = Waiting();
        IReadOnlyList<string> Deleted() => trial.Triggers.Emptied(edits => edits.Delete(variable));

        trial.Edit(edits => edits.EnableFunction(trigger, "0", false));
        Assert.Empty(Deleted());

        trial.Edit(edits => edits.EnableFunction(trigger, "0", true));
        Assert.Single(Deleted());

        trial.Edit(edits => edits.SetOptions(trigger, new TriggerOptions(Enabled: false)));
        Assert.Empty(Deleted());
    }

    [InstallFact]
    public void A_text_that_a_variable_starts_with_keeps_its_lines()
    {
        var trial = new Trial();
        var id = trial.AddVariable("Hint", "string", "Line one\ntwo");
        Assert.Equal("Line one\r\ntwo", trial.Written().Variables.Single().InitialValue);

        var before = trial.Triggers.State;
        trial.Edit(edits => edits.SetVariable(id, new VariableInput("Hint", "string", false, 1, "Line one\ntwo")));

        Assert.Same(before, trial.Triggers.State);
    }

    // The game tells of no change in an array.
    [Fact]
    public void An_event_waits_for_no_variable_that_becomes_an_array()
    {
        const string List = """
            [TriggerTypes]
            AnyGlobal=0,0,0,X
            Null=0,0,0,X
            VarAsString_Real=0,0,0,X,string
            real=0,1,1,X
            [TriggerEvents]
            TriggerRegisterVariableEvent=0,VarAsString_Real
            [TriggerActions]
            SetVariable=0,AnyGlobal,Null
            """;
        var made = TriggerDocument.Read(_ => null, MadeCatalog.Of(List));
        var variable = made.Edit(edits => edits.AddVariable(Real("Level"), 0));
        var trigger = made.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        void Add(FunctionKind kind, string name, bool enabled = true) => made.Edit(edits =>
        {
            var path = edits.AddFunction(trigger, new FunctionPlace(), kind, name);
            edits.SetParameter(trigger, path + "/p0", ParameterKind.Variable, "Level");
            edits.EnableFunction(trigger, path, enabled);
        });
        IEnumerable<string> Named() => made.State.Live.OfType<TriggerDefinition>().Single().Functions
            .Select(function => function.Parameters[0]).Select(parameter => parameter.Value + parameter.ArrayIndexer?.Value);
        Add(FunctionKind.Event, "TriggerRegisterVariableEvent");
        Add(FunctionKind.Event, "TriggerRegisterVariableEvent", enabled: false);
        Add(FunctionKind.Action, "SetVariable");
        var before = made.State;

        made.Edit(edits => edits.SetVariable(variable, Real("Level", isArray: true)));

        Assert.Equal(["", "", "Level0"], Named());
        made.State = before;
        Assert.Equal(["Level", "Level", "Level"], Named());
    }

    // As in a map from a later game, or from a World Editor with types of its own.
    [Fact]
    public void A_variable_of_a_type_the_games_list_does_not_have_can_be_renamed()
    {
        const string Integer = "[TriggerTypes]\ninteger=0,1,1,WESTRING_integer\n";
        const string Other = "othertype=0,1,1,WESTRING_othertype\n[TriggerParams]\nFirst=0,othertype,FIRST,WESTRING_first\n";
        var made = TriggerDocument.Read(_ => null, MadeCatalog.Of(Integer + Other));
        var category = made.Edit(edits => edits.Add(TriggerItemKind.Category, made.Tree[0].Id));
        var id = made.Edit(edits => edits.AddVariable(new VariableInput("Old", "othertype", false, 1, "First"), category));
        var files = made.FilesFor(_ => null).ToDictionary(file => file.Name, file => file.Bytes);
        var read = TriggerDocument.Read(files.GetValueOrDefault, MadeCatalog.Of(Integer));
        Assert.Null(read.Problem);

        read.Edit(edits => edits.Rename(id, "New"));
        read.Edit(edits => edits.SetVariable(id, new VariableInput("New", "othertype", true, 4, "First")));

        Assert.Contains(read.Tree, item => item.Name == "New");
        Assert.Throws<RefusedException>(() => read.Edit(edits => edits.SetVariable(id, new VariableInput("New", "othertype", true, 4, "Second"))));
    }

    // As a map from another editor can have them: JASS and Lua tell the two apart.
    [InstallFact]
    public void A_variable_called_like_another_but_for_its_capitals_can_change()
    {
        var trial = new Trial();
        var variable = trial.AddVariable("Count", "integer");
        trial.AddVariable("Other", "integer");
        var state = trial.Triggers.State;
        VariableDefinition other = state.Variables.Single(each => each.Name == "Other");
        trial.Triggers.State = state with
        {
            Variables =
            [
                state.Variables.Single(each => each.Id == variable),
                new VariableDefinition { Name = "count", Type = "integer", ArraySize = 1, Id = other.Id, ParentId = other.ParentId, InitialValue = "" },
            ],
        };

        trial.Edit(edits => edits.SetVariable(variable, new VariableInput("Count", "integer", true, 3, "7")));

        Assert.Equal("7", trial.Triggers.State.Variables[0].InitialValue);
        Assert.Equal(TriggersError.NameTaken, trial.Refused(edits => edits.SetVariable(variable, Real("COUNT"))));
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
        Assert.All(["1st", "Ends_", "", "A B", "Größe", "Line\n", "gg_foo"], name => Assert.Equal(
            TriggersError.BadName, trial.Refused(edits => edits.AddVariable(Real(name), trial.Category))));
    }

    [InstallFact]
    public void A_new_one_gets_the_first_free_name()
    {
        var trial = new Trial();
        trial.AddVariable("variable_002", "real");

        var added = Enumerable.Range(0, 2).Select(_ => trial.Edit(edits => edits.AddVariable(trial.Category))).ToList();

        Assert.Equal(["Variable_001", "Variable_003"], added.Select(id => trial.Triggers.Variable(id, trial).Name));
        Assert.All(added, id => Assert.Equal("integer", trial.Triggers.Variable(id, trial).Type));
    }

    // As a map from another editor can have it.
    [InstallFact]
    public void A_variable_called_like_a_thing_on_the_map_is_the_variable_in_the_script()
    {
        var (trial, trigger, variable) = Waiting();
        var state = trial.Triggers.State;
        VariableDefinition old = state.Variables.Single();
        trial.Triggers.State = state with
        {
            Variables = [new VariableDefinition { Name = "gg_foo", Type = "real", ArraySize = 1, Id = old.Id, ParentId = old.ParentId, InitialValue = "" }],
        };
        trial.Set(trigger, "0/p0", ParameterKind.Variable, "gg_foo");

        Assert.Contains("TriggerSleepAction( udg_gg_foo )", trial.WriteScript().Script);

        // What it has stays, and it can get another name.
        trial.Edit(edits => edits.SetVariable(variable, new VariableInput("gg_foo", "real", false, 1, "2")));
        trial.Edit(edits => edits.SetVariable(variable, new VariableInput("Foo", "real", false, 1, "2")));
        Assert.Equal("Foo", trial.Parameters(trigger)[0].Text);
    }

    [InstallFact]
    public void Another_type_stores_the_same_value_its_own_way()
    {
        var trial = new Trial();
        var id = trial.AddVariable("Count", "integer", "5");

        trial.Edit(edits => edits.SetVariable(id, Of("real")));
        Assert.Equal("5.00", trial.Written().Variables.Single().InitialValue);

        // An edit that changes nothing leaves what the map has, however it is written.
        var before = trial.Triggers.State;
        trial.Edit(edits => edits.SetVariable(id, Of("real") with { Initial = "5.00" }));
        Assert.Same(before, trial.Triggers.State);

        static VariableInput Of(string type) => new("Count", type, false, 1, "5");
    }

    [InstallFact]
    public void What_it_starts_with_is_checked_by_its_type()
    {
        var trial = new Trial();

        Assert.All<(string Type, string Initial)>(
            [
                ("integer", "abc"), ("integer", "1.5"), ("real", "1e5"), ("boolean", "maybe"), ("unit", "someone"),
                ("player", "Every02Seconds"), ("unitcode", "footman"), ("ordercode", "stop"),
            ],
            each => Assert.Equal(TriggersError.BadTriggerValue, trial.Refused(edits => edits.AddVariable(
                new VariableInput("Wrong", each.Type, false, 1, each.Initial), trial.Category))));

        trial.AddVariable("A", "integer", "5");
        trial.AddVariable("B", "boolean", "true");
        trial.AddVariable("C", "unitcode", "hfoo");
        trial.AddVariable("D", "string", "any text");
        trial.AddVariable("E", "player", "Player00");
        trial.AddVariable("F", "ordercode", "851971");
        Assert.Equal(6, trial.Written().Variables.Count);
        Assert.Equal(
            ["5", "true", "hfoo", "any text", "Player00", "851971"],
            trial.Triggers.Cards(trial.Category, trial).Select(card => card.Variable?.Initial).OfType<string>());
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

    [Fact]
    public void A_real_can_start_with_a_named_value()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of(
            """
            [TriggerTypes]
            real=0,1,1,Real
            [TriggerParams]
            RealPi=0,real,bj_PI,Pi
            """));

        var id = document.Edit(edits => edits.AddVariable(new VariableInput("Turned", "real", false, 1, "RealPi"), 0));
        Assert.Contains("    set udg_Turned = bj_PI", document.Code(new MapInfo(MapInfoFormatVersion.v31), out _)!.InitGlobals);

        document.Edit(edits => edits.SetVariable(id, new VariableInput("Turned", "real", false, 1, "3")));
        document.Edit(edits => edits.SetVariable(id, new VariableInput("Turned", "real", false, 1, "RealPi")));
        Assert.Contains("    set udg_Turned = bj_PI", document.Code(new MapInfo(MapInfoFormatVersion.v31), out _)!.InitGlobals);
    }

    [Fact]
    public void What_it_starts_with_is_typed_as_the_text_of_the_strings_file_and_not_at_all_for_a_named_value()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of(
            """
            [TriggerTypes]
            string=0,1,1,String
            real=0,1,1,Real
            [TriggerParams]
            RealPi=0,real,bj_PI,Pi
            """));

        VariableView Starting(string type, string initial) => document.Variable(
            document.Edit(edits => edits.AddVariable(new VariableInput($"V{document.Tree.Count}", type, false, 1, initial), 0)), new OneText());

        var text = Starting("string", "TRIGSTR_001");
        Assert.Equal(("TRIGSTR_001", "Player 1"), (text.Initial, text.Typed));
        var named = Starting("real", "RealPi");
        Assert.Equal(("RealPi", ""), (named.Initial, named.Typed));
        Assert.Equal("1.125", Starting("real", "1.125").Typed);
    }

    private sealed class OneText : IMapNames
    {
        public IReadOnlyList<MapThing> Things => [];

        public string? ObjectName(ObjectKind kind, string id) => null;

        public string Text(string text) => text == "TRIGSTR_001" ? "Player 1" : text;
    }

    // The editor gives no variable such a name, but a map from another one can have it.
    [Theory]
    [InlineData("gg_rct_Arena")]
    [InlineData("gg_unit_hfoo_0001")]
    public void A_variable_called_like_a_thing_on_the_map_needs_none(string name)
    {
        var catalog = MadeCatalog.Of(
            """
            [TriggerTypes]
            integer=0,1,1,Integer
            [TriggerActions]
            SetVariable=0,AnyGlobal,Null
            """);
        var made = TriggerDocument.Read(_ => null, catalog);
        var other = "zz" + name[2..];
        made.Edit(edits =>
        {
            edits.AddVariable(new VariableInput(other, "integer", false, 1, ""), 0);
            var trigger = edits.Add(TriggerItemKind.Trigger, 0);
            edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "SetVariable");
            edits.SetParameter(trigger, "0/p0", ParameterKind.Variable, other);
            edits.SetParameter(trigger, "0/p1", ParameterKind.Value, "5");
        });
        var files = made.FilesFor(_ => null).ToDictionary(
            file => file.Name, file => Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(file.Bytes).Replace(other, name, StringComparison.Ordinal)));

        var code = TriggerDocument.Read(files.GetValueOrDefault, catalog).Code(new MapInfo(MapInfoFormatVersion.v31), out _)!;

        Assert.Contains($"    set udg_{name} = 5", code.Functions);
        Assert.Empty(code.Needed);
        Assert.Empty(code.Placed);
        Assert.Empty(code.Named);
    }

    // The map has some called like _PLANESTATE_BUILDING.
    [InstallFact]
    public void A_variable_keeps_the_name_that_the_map_has_for_it()
    {
        var store = InstallMaps.Open("Maps/FrozenThrone/Scenario/(6)BomberCommand.w3x");
        var document = TriggerDocument.Read(store.Read, InstallCatalog.Catalog);
        var variable = document.State.Variables.First(variable => variable.Name.StartsWith('_'));

        document.Edit(edits => edits.SetVariable(variable.Id, new VariableInput(variable.Name, "integer", false, 1, "7")));

        Assert.Equal((variable.Name, "7"), document.State.Variables.Where(each => each.Id == variable.Id).Select(each => (each.Name, each.InitialValue)).Single());
        Assert.Throws<RefusedException>(() => document.Edit(edits => edits.SetVariable(variable.Id, Real("_Other"))));
    }
}
