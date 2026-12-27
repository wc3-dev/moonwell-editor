using System.Collections.Concurrent;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

public sealed class ParameterChoicesTests
{
    private static TriggerCatalog Catalog => InstallCatalog.Catalog;

    [InstallFact]
    public void A_parameter_offers_what_its_type_takes()
    {
        var trial = new Trial
        {
            Things = [new MapThing("rect", "gg_rct_Spawn_Point", "Spawn Point"), new MapThing("sound", "gg_snd_Horn", "Horn")],
        };
        var id = trial.Add(TriggerItemKind.Trigger);
        var path = trial.AddFunction(id, FunctionKind.Action, "CreateNUnitsAtLoc");
        trial.AddVariable("Kind", "unitcode");
        trial.AddVariable("Place", "rect");

        var kind = trial.Choices(id, path + "/p1");
        Assert.Equal("Unit-Type", kind.Type);
        Assert.Equal([new Choice("Kind", "Kind")], kind.Variables);
        Assert.Contains(new FunctionChoice("GetUnitTypeId", "Unit-Type Of Unit", "Unit-type of [Unit]", false), kind.Functions);
        Assert.Contains(
            new FunctionChoice("GetTrainedUnitType", "Event Response - Trained Unit-Type", "Trained unit-type", false), kind.Functions);
        Assert.Equal((true, ObjectKind.Unit), (kind.Value, kind.Object));

        var player = trial.Choices(id, path + "/p2");
        Assert.Contains(new Choice("Player00", "Player 1 (Red)"), player.Presets);
        Assert.False(player.Value);

        // The place is the centre of a region.
        var region = trial.Choices(id, path + "/p3/p0");
        Assert.Equal([new Choice("Place", "Place"), new Choice("gg_rct_Spawn_Point", "Spawn Point <gen>")], region.Variables);
    }

    // A map from elsewhere can have both, and in the script they are one.
    [Fact]
    public void Two_regions_with_one_name_in_the_script_are_one_choice()
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of("""
            [TriggerTypes]
            rect=0,1,1,X
            location=0,1,1,X
            [TriggerActions]
            Show=0,rect,location
            [TriggerCalls]
            GetRectCenter=0,1,location,rect
            _GetRectCenter_Parameters="Center of ",~Region
            """));
        var trigger = document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "Show"));

        Assert.Equal(
            [new Choice("gg_rct_Spawn_Point", "Spawn Point <gen>")],
            document.Choices(trigger, "0/p0", new TwoRegions()).Variables);
        Assert.Equal(["Center of Spawn Point <gen>"], document.Choices(trigger, "0/p1", new TwoRegions()).Ready.Select(ready => ready.Text));
    }

    private sealed class TwoRegions : IMapNames
    {
        public IReadOnlyList<MapThing> Things =>
            [new("rect", "gg_rct_Spawn_Point", "Spawn Point"), new("rect", "gg_rct_Spawn_Point", "Spawn_Point")];

        public string? ObjectName(ObjectKind kind, string id) => null;

        public string Text(string text) => text;
    }

    [InstallFact]
    public void The_script_of_an_AI_is_one_of_the_map_by_its_path()
    {
        const string rush = @"war3mapImported\Rush.ai";
        var trial = new Trial { AiScripts = [rush] };
        var id = trial.Add(TriggerItemKind.Trigger);
        var path = trial.AddFunction(id, FunctionKind.Action, "StartMeleeAI");

        var script = trial.Choices(id, path + "/p1");
        Assert.True(script.Value);
        Assert.Equal([rush], script.Files);
        Assert.Empty(trial.Choices(id, path + "/p0").Files);

        // World Editor has the path in the triggers of Monolith in the same way.
        trial.Set(id, path + "/p1", ParameterKind.Value, rush);
        Assert.Contains("\"war3mapImported\\\\Rush.ai\"", trial.WriteScript().Script, StringComparison.Ordinal);
    }

    [InstallFact]
    public void Set_variable_offers_every_variable_whatever_it_sets_now()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        var set = trial.AddFunction(id, FunctionKind.Action, "SetVariable");
        trial.AddVariable("Delay", "real");
        trial.AddVariable("Count", "integer");
        Assert.False(trial.Choices(id, set + "/p1").Value);

        trial.Set(id, set + "/p0", ParameterKind.Variable, "Delay");

        Assert.Equal(["Delay", "Count"], trial.Choices(id, set + "/p0").Variables.Select(choice => choice.Value));
        var value = trial.Choices(id, set + "/p1");
        Assert.Equal(("Real", true), (value.Type, value.Value));
        Assert.Equal(["Delay"], value.Variables.Select(choice => choice.Value));
    }

    [InstallFact]
    public void A_trigger_offers_the_triggers_and_an_event_fewer_functions()
    {
        var trial = new Trial();
        var id = trial.Add(TriggerItemKind.Trigger);
        trial.Add(TriggerItemKind.Script);
        var run = trial.AddFunction(id, FunctionKind.Action, "ConditionalTriggerExecute");
        var every = trial.AddFunction(id, FunctionKind.Event, "TriggerRegisterTimerEventPeriodic");
        var wait = trial.AddFunction(id, FunctionKind.Action, "TriggerSleepAction");

        Assert.Equal(
            [
                new Choice("gg_trg_Melee_Initialization", "Melee Initialization <gen>"),
                new Choice("gg_trg_Untitled_Trigger_001", "Untitled Trigger 001 <gen>"),
            ],
            trial.Choices(id, run + "/p0").Variables);
        var (inEvent, inAction) = (trial.Choices(id, every + "/p0").Functions, trial.Choices(id, wait + "/p0").Functions);
        Assert.NotEmpty(inEvent);
        Assert.True(inEvent.Count < inAction.Count);
        Assert.Subset(inAction.ToHashSet(), inEvent.ToHashSet());
    }

    // In the script, music is a text and any other sound a handle.
    [InstallFact]
    public void Music_is_offered_where_music_plays_and_other_sounds_where_sounds_do()
    {
        var trial = new Trial
        {
            Things = [new MapThing("sound", "gg_snd_Horn", "Horn"), new MapThing(MapThing.Music, "gg_snd_March", "March")],
        };
        trial.AddVariable("Noise", "sound");
        var id = trial.Add(TriggerItemKind.Trigger);
        var music = trial.AddFunction(id, FunctionKind.Action, "PlayMusicBJ") + "/p0";
        var sound = trial.AddFunction(id, FunctionKind.Action, "PlaySoundBJ") + "/p0";

        Assert.Equal(["gg_snd_March"], trial.Choices(id, music).Variables.Select(choice => choice.Value));
        Assert.Equal(["Noise", "gg_snd_Horn"], trial.Choices(id, sound).Variables.Select(choice => choice.Value));
        Assert.Equal(
            TriggersError.NotThere, trial.Refused(edits => edits.SetParameter(id, music, ParameterKind.Variable, "Noise")));

        trial.Set(id, music, ParameterKind.Variable, "gg_snd_March");

        Assert.Equal("March <gen>", trial.Parameters(id)[0].Text);
    }

    [InstallFact]
    public void Every_parameter_of_every_function_can_be_filled()
    {
        var trial = new Trial();
        foreach (var type in Catalog.Types.Where(type => type.Variable && type.Script == type.Key))
        {
            trial.AddVariable("A_" + type.Key, type.Key);
        }

        var none = new List<string>();
        foreach (var function in Catalog.Functions)
        {
            foreach (var type in function.Arguments.Where(type => type != "Null").Distinct())
            {
                if (!ParameterTypes.TakesValue(Catalog, type)
                    && Catalog.Named(type).Count == 0
                    && !Catalog.Functions.Any(each =>
                        ParameterTypes.Takes(Catalog, type, each, function.Kind == FunctionKind.Event))
                    && !trial.Triggers.State.Variables.Any(variable =>
                        ParameterTypes.TakesVariable(Catalog, type, variable.Type)))
                {
                    none.Add($"{function.Name}: {type}");
                }
            }
        }

        Assert.Empty(none);
    }

    [InstallFact]
    public void What_the_installs_maps_have_typed_in_can_be_typed_in()
    {
        var typed = 0;
        var wrong = new ConcurrentBag<string>();
        Parallel.ForEach(InstallMaps.All.Concat(InstallMaps.Campaigns), map =>
        {
            var state = TriggerDocument.Read(InstallMaps.Open(map).Read, Catalog).State;
            foreach (var function in state.Live.OfType<TriggerDefinition>().SelectMany(trigger => trigger.Functions).SelectMany(In))
            {
                foreach (var (index, parameter) in function.Parameters.Index())
                {
                    var type = ParameterTypes.Of(Catalog, state, function, index);
                    if (parameter is { Type: TriggerFunctionParameterType.String, Value.Length: > 0 } && ParameterTypes.TakesValue(Catalog, type))
                    {
                        Interlocked.Increment(ref typed);
                        if (!ParameterTypes.IsValue(Catalog, type, parameter.Value))
                        {
                            wrong.Add($"{type}: {parameter.Value}");
                        }
                    }
                }
            }
        });

        Assert.True(typed > 100_000);
        Assert.Empty(wrong.Distinct());

        static IEnumerable<TriggerFunction> In(TriggerFunction function) => function.Parameters
            .Select(parameter => parameter.Function).OfType<TriggerFunction>().Concat(function.ChildFunctions).SelectMany(In).Prepend(function);
    }

    // World Editor saved all of these, so the page has to offer them too. Two maps have values from before their types had
    // names for them.
    [InstallFact]
    public void What_the_parameters_of_the_installs_maps_hold_is_offered()
    {
        var names = new Trial(store: null);
        var parameters = 0;
        var wrong = new ConcurrentBag<string>();
        var triggers = InstallMaps.All.AsParallel()
            .Select(map => TriggerDocument.Read(InstallMaps.Open(map).Read, Catalog))
            .SelectMany(document => document.Tree
                .Where(item => item.Kind == TriggerItemKind.Trigger)
                .Select(item => (Document: document, item.Id)))
            .ToList();
        Parallel.ForEach(triggers, trigger =>
        {
            var view = trigger.Document.Trigger(trigger.Id, names);
            foreach (var parameter in new[] { view.Events, view.Conditions, view.Actions }.SelectMany(AllIn))
            {
                Interlocked.Increment(ref parameters);
                var choices = trigger.Document.Choices(trigger.Id, parameter.Path, names);
                if (!IsOffered(parameter, choices))
                {
                    wrong.Add($"{choices.Type}: {parameter.Kind} {parameter.Value}");
                }
            }
        });

        Assert.True(parameters > 40_000);
        Assert.Equal(["Fog Style: Value 0"], wrong.Distinct().Order());
    }

    private static bool IsOffered(ParameterView parameter, ParameterChoices choices) => parameter.Kind switch
    {
        ParameterKind.Preset => choices.Presets.Any(choice => choice.Value == parameter.Value),
        ParameterKind.Function => choices.Functions.Any(choice => choice.Value == parameter.Value),
        ParameterKind.Value => choices.Value,

        // The test does not say what is on the map.
        ParameterKind.Variable => choices.Variables.Any(choice => choice.Value == parameter.Value)
            || MapNames.TypeOf(parameter.Value) is not (null or "trigger"),
        _ => true,
    };

    private static IEnumerable<ParameterView> AllIn(IEnumerable<FunctionView> functions) => functions.SelectMany(function =>
        Trial.Parameters(function).SelectMany(AllIn).Concat(function.Blocks.SelectMany(block => AllIn(block.Functions))));

    private static IEnumerable<ParameterView> AllIn(ParameterView parameter) =>
    [
        parameter,
        .. parameter.Function == null ? [] : AllIn([parameter.Function]),
        .. parameter.Index == null ? [] : AllIn(parameter.Index),
    ];

    // The game's list marks the types that stand for files.
    [Theory]
    [InlineData("cinefiltertexture", "Image", @"war3mapImported\Mask.blp")]
    [InlineData("musictheme", "Sound", @"war3mapImported\Theme.mp3")]
    [InlineData("skymodelstring", "Model", @"war3mapImported\Sky.mdx")]
    public void A_type_of_files_takes_the_path_of_one(string type, string import, string path)
    {
        var document = TriggerDocument.Read(_ => null, MadeCatalog.Of(
            $"""
            [TriggerTypes]
            {type}=0,0,0,File,string,{import}
            [TriggerParams]
            Named=0,{type},`Game\\Own.blp`,The game's own
            [TriggerActions]
            Use=0,{type}
            _Use_Parameters="Use ",~File
            _Use_Defaults=Named
            """));
        var trigger = document.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        document.Edit(edits => edits.AddFunction(trigger, new FunctionPlace(), FunctionKind.Action, "Use"));
        Assert.True(document.Choices(trigger, "0/p0", new NoNames()).Value);

        document.Edit(edits => edits.SetParameter(trigger, "0/p0", ParameterKind.Value, path));

        Assert.Equal(path, document.Trigger(trigger, new NoNames()).Actions[0].Sentence[1].Parameter!.Value);
    }
}
