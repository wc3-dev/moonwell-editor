using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Imports;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;
using War3Net.Build.Script;

namespace MoonwellEditor.Ai;

/// <summary>
/// The AIs of computer players, which World Editor makes in its AI Editor: those in the open map, and files outside it that are edited
/// and saved with it.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="functions">The functions an AI's conditions can have.</param>
/// <param name="dialogs">Asks the user for a file; null where there is no window.</param>
public sealed class AiSubject(MapSubject map, GameFunctions functions, IDialogs? dialogs = null) : Subject("ai")
{
    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<IReadOnlyList<AiEntryView>>("list", () => Part.List),
        Command.Of<AiArgs, AiView>("view", args => Part.View(args.Id)),
        Command.Of<AiTypesArgs, AiTypes>("types", args => AiTypes.Of(map.Need().Part<ObjectsPart>(), args.Race)),
        Command.Of<IReadOnlyList<FunctionEntry>>("functions", () => functions.Need().View.Functions),
        Command.Of<AiParameterArgs, ParameterChoices>("choices", args => Part.Choices(args.Id, args.Place, args.Index, args.Path)),
        Command.OfNullable<OpenAiArgs, string>("open", args =>
            (args.Path ?? Window.AskFile(Texts.Get("choose.ai"), [AiFile.Extension])) is { } path ? Part.Open(path) : null),
        Command.Of<NewAiArgs, string>("create", args => Part.Create(NewAi.Of(args.Race, functions.Need()))),
        Command.Of<AddAiArgs, string>("addToMap", args => Part.AddToMap(args.Id, args.Path, args.Replace)),
        Command.Of<MoveAiArgs, string>("setPath", args => Part.Move(args.Id, args.Path)),
        Command.Do<AiArgs>("removeFromMap", args => Part.Remove(args.Id)),
        Command.Do<AiArgs>("writeScript", args => Part.WriteScript(args.Id)),
        Command.OfNullable<CopyAiArgs, string>("copy", Copy),
        Command.OfNullable<CopyAiArgs, string>("exportScript", Export),
        Command.Do<CloseAiArgs>("close", args => Part.Close(args.Id, args.Discard)),

        Command.Of<IReadOnlyList<string>>("scripts", () => Part.Scripts.Paths),
        Command.Of<AiScriptArgs, AiScriptTextView>("script", args => Part.Scripts.View(args.Path)),
        Command.Do<SetAiScriptArgs>("setScript", args => Part.Scripts.Edit(Part, args.Path, args.Text)),

        Edit<NameAiArgs>("setName", (ai, args) => AiEdits.Name(ai, args.Name)),
        Edit<AiOptionArgs>("setOption", (ai, args) => AiEdits.Option(ai, args.Option, args.On)),
        Edit<AiRaceArgs>("setRace", (ai, args) => AiEdits.Race(ai, NewAi.Of(args.Race, functions.Need()))),
        Edit<AiRoleArgs>("setRole", (ai, args) => AiEdits.Role(ai, args.Role, args.Code)),
        Edit<AiHeroArgs>("setHero", (ai, args) =>
            AiEdits.Hero(ai, args.Hero, args.Code, HeroAbilities.Of(map.Need().Part<ObjectsPart>(), args.Code))),
        Edit<AiChanceArgs>("setChance", (ai, args) => AiEdits.Chance(ai, args.Order, args.Chance)),
        Edit<AiSkillArgs>("setSkill", (ai, args) => AiEdits.Skill(ai, args.Hero, args.Place, args.Level, args.Code)),
        Edit<SameAiSkillsArgs>("sameSkills", (ai, args) => AiEdits.SameSkills(ai, args.Hero, args.Place, args.From)),

        Edit<AiBuildArgs>("addBuild", (ai, args) => AiEdits.Build(ai, args.Index, args.Line, add: true)),
        Edit<AiBuildArgs>("setBuild", (ai, args) => AiEdits.Build(ai, args.Index, args.Line, add: false)),
        Edit<AiHarvestArgs>("addHarvest", (ai, args) => AiEdits.Harvest(ai, args.Index, args.Line, add: true)),
        Edit<AiHarvestArgs>("setHarvest", (ai, args) => AiEdits.Harvest(ai, args.Index, args.Line, add: false)),
        Edit<AiTargetArgs>("addTarget", (ai, args) => AiEdits.Target(ai, args.Index, args.Line, add: true)),
        Edit<AiTargetArgs>("setTarget", (ai, args) => AiEdits.Target(ai, args.Index, args.Line, add: false)),
        Edit<AiGroupArgs>("addGroup", (ai, args) => AiEdits.NewGroupAt(ai, args.Index)),
        Edit<NameAiGroupArgs>("setGroupName", (ai, args) => AiEdits.GroupName(ai, args.Index, args.Name)),
        Edit<AiUnitArgs>("addUnit", (ai, args) => AiEdits.Unit(ai, args.Group, args.Index, args.Line, add: true)),
        Edit<AiUnitArgs>("setUnit", (ai, args) => AiEdits.Unit(ai, args.Group, args.Index, args.Line, add: false)),
        Edit<AiWaveArgs>("addWave", (ai, args) => AiEdits.Wave(ai, args.Index, args.Line, add: true)),
        Edit<AiWaveArgs>("setWave", (ai, args) => AiEdits.Wave(ai, args.Index, args.Line, add: false)),
        Edit<AiAttackArgs>("setAttack", (ai, args) =>
            AiEdits.Attack(ai, args.RepeatedWaves, args.MinimumForces, args.InitialDelay)),
        Edit<AiConditionArgs>("addCondition", (ai, args) => AiEdits.NewConditionAt(ai, args.Index, Asking(args.Name))),
        Edit<NameAiConditionArgs>("setConditionName", (ai, args) => AiEdits.ConditionName(ai, args.Index, args.Name)),
        Edit<AiWhenArgs>("setWhen", (ai, args) => AiEdits.When(ai, args.Place, args.Index, args.Condition)),
        Edit<AiFunctionArgs>("setFunction", (ai, args) => AiEdits.Ask(ai, args.Place, args.Index, _ => Asking(args.Name))),
        Edit<SetAiParameterArgs>("setParameter", (ai, args) => AiEdits.Ask(ai, args.Place, args.Index, _ =>
            LoneCondition.With(AiEdits.Asked(ai, args.Place, args.Index), args.Path, args.Kind, args.Value, functions.Need(), args.Holder))),
        Edit<AiLinesArgs>("remove", (ai, args) => AiEdits.Remove(ai, args.Place, args.Indexes)),
        Edit<AiLinesArgs>("duplicate", (ai, args) => AiEdits.Copy(ai, args.Place, args.Indexes)),
        Edit<MoveAiLinesArgs>("move", (ai, args) => AiEdits.Move(ai, args.Place, args.Indexes, args.To)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors =>
        [typeof(AiError), typeof(ImportsError), typeof(MapError), typeof(DialogError), typeof(TriggersError), typeof(GameDataError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(AiRules)];

    private AiPart Part => map.Need().Part<AiPart>();

    private IDialogs Window => dialogs ?? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));

    private static string FileName(string id) => Path.GetFileNameWithoutExtension(id);

    // What a condition asks anew, by the name of the function; null for none.
    private TriggerFunction? Asking(string name) => name.Length == 0 ? null : LoneCondition.New(name, functions.Need());

    private Command Edit<T>(string name, Func<AiData, T, AiData> make)
        where T : AiArgs =>
        Command.Do<T>(name, args => Part.Edit(args.Id, ai => make(ai, args)));

    private string? Copy(CopyAiArgs args)
    {
        var ai = Part.Data(args.Id);
        var path = args.Path ?? Window.AskNewFile(Texts.Get("choose.newAi"), FileName(args.Id), [AiFile.Extension]);
        return path == null ? null : Part.Make(path, ai);
    }

    private string? Export(CopyAiArgs args)
    {
        var script = AiPart.ScriptOf(Part.Data(args.Id), functions);
        var path = args.Path ?? Window.AskNewFile(Texts.Get("choose.aiScript"), FileName(args.Id), [MapAis.Script]);
        return path == null ? null : Part.Export(path, script);
    }
}

/// <summary>What a message about one AI takes.</summary>
/// <param name="Id">The AI's id (<see cref="AiEntryView.Id"/>).</param>
public record AiArgs(string Id);

/// <summary>What <c>ai.types</c> takes.</summary>
/// <param name="Race">The race of an AI.</param>
public sealed record AiTypesArgs(AiRace Race);

/// <summary>What <c>ai.open</c> takes. It gives the AI's id, or null when the user picks no file.</summary>
/// <param name="Path">The file; null to ask the user, where there is a window.</param>
public sealed record OpenAiArgs(string? Path = null);

/// <summary>What <c>ai.create</c> takes. It gives the id of the new AI, which is in the map.</summary>
/// <param name="Race">The race it plays, which says what it starts with.</param>
public sealed record NewAiArgs(AiRace Race);

/// <summary>
/// What <c>ai.addToMap</c> takes: an AI goes into the map as it is now, with the script made of it, and gives the id it has there.
/// </summary>
/// <param name="Id">The AI.</param>
/// <param name="Path">Its path in the map; null for one named after its file.</param>
/// <param name="Replace">Whether it takes the place of files that are there, which is refused otherwise.</param>
public sealed record AddAiArgs(string Id, string? Path = null, bool Replace = false);

/// <summary>
/// What <c>ai.setPath</c> takes. The script of the AI goes with it, and the triggers that start it follow. It gives the new id.
/// </summary>
/// <param name="Id">The AI, which is in the map.</param>
/// <param name="Path">Its path there.</param>
public sealed record MoveAiArgs(string Id, string Path);

/// <summary>
/// What <c>ai.copy</c> and <c>ai.exportScript</c> take. The first saves an AI as it is now in another file, opens that and gives its id;
/// the other gives the path of the script it wrote. One for the map's own folder goes into the map, as an edit, and has its path there.
/// Both give null when the user picks no file.
/// </summary>
/// <param name="Id">The AI.</param>
/// <param name="Path">The file it goes to; null to ask the user, where there is a window.</param>
public sealed record CopyAiArgs(string Id, string? Path = null);

/// <summary>What <c>ai.close</c> takes.</summary>
/// <param name="Id">The AI, which is in a file outside the map.</param>
/// <param name="Discard">Whether edits that are not saved are dropped, which undo brings back.</param>
public sealed record CloseAiArgs(string Id, bool Discard = false);

/// <summary>What <c>ai.script</c> takes.</summary>
/// <param name="Path">The path of a script in the map, as <c>ai.scripts</c> lists those that no AI is beside.</param>
public sealed record AiScriptArgs(string Path);

/// <summary>What <c>ai.setScript</c> takes.</summary>
/// <param name="Path">The path of the script.</param>
/// <param name="Text">All of its text. How its lines end does not matter: they go on as they do in the file.</param>
public sealed record SetAiScriptArgs(string Path, string Text);

/// <summary>What <c>ai.setName</c> takes.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Name">Its name.</param>
public sealed record NameAiArgs(string Id, string Name) : AiArgs(Id);

/// <summary>What <c>ai.setOption</c> takes.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Option">What it does or does not do.</param>
/// <param name="On">Whether it does.</param>
public sealed record AiOptionArgs(string Id, AiOptions Option, bool On) : AiArgs(Id);

/// <summary>
/// What <c>ai.setRace</c> takes. The AI starts over from what a new one of the race has, but for its name, options and conditions.
/// </summary>
/// <param name="Id">The AI.</param>
/// <param name="Race">Its race.</param>
public sealed record AiRaceArgs(string Id, AiRace Race) : AiArgs(Id);

/// <summary>What <c>ai.setRole</c> takes, for an AI of a custom race.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Role">Which of its workers or buildings.</param>
/// <param name="Code">The type of it; empty for none.</param>
public sealed record AiRoleArgs(string Id, AiRole Role, string Code) : AiArgs(Id);

/// <summary>
/// What <c>ai.setHero</c> takes. A hero that the AI has already changes places with the one that goes; any other gets its skills in turn.
/// </summary>
/// <param name="Id">The AI.</param>
/// <param name="Hero">Which of its heroes, by its place.</param>
/// <param name="Code">The type of it; empty for none.</param>
public sealed record AiHeroArgs(string Id, int Hero, string Code) : AiArgs(Id);

/// <summary>What <c>ai.setChance</c> takes. The other orders share what is left of the 100 times as they did.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Order">Which order of its heroes, by its place.</param>
/// <param name="Chance">How often of 100 times it comes.</param>
public sealed record AiChanceArgs(string Id, int Order, int Chance) : AiArgs(Id);

/// <summary>What <c>ai.setSkill</c> takes.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Hero">Which of its heroes, by its place.</param>
/// <param name="Place">Whether that is for when it is trained first (0), second or third.</param>
/// <param name="Level">The level, from 0.</param>
/// <param name="Code">The ability it learns; empty for none.</param>
public sealed record AiSkillArgs(string Id, int Hero, int Place, int Level, string Code) : AiArgs(Id);

/// <summary>What <c>ai.sameSkills</c> takes: a hero learns the same as when it is trained at another place.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Hero">Which of its heroes, by its place.</param>
/// <param name="Place">The place whose skills change.</param>
/// <param name="From">The place they are taken from.</param>
public sealed record SameAiSkillsArgs(string Id, int Hero, int Place, int From) : AiArgs(Id);

/// <summary>What <c>ai.addBuild</c> and <c>ai.setBuild</c> take.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Index">The place of the line, or the one a new line gets.</param>
/// <param name="Line">What it is.</param>
public sealed record AiBuildArgs(string Id, int Index, AiBuildLine Line) : AiArgs(Id);

/// <summary>What <c>ai.addHarvest</c> and <c>ai.setHarvest</c> take.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Index">The place of the line, or the one a new line gets.</param>
/// <param name="Line">What it is.</param>
public sealed record AiHarvestArgs(string Id, int Index, AiHarvestLine Line) : AiArgs(Id);

/// <summary>What <c>ai.addTarget</c> and <c>ai.setTarget</c> take.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Index">The place of the line, or the one a new line gets.</param>
/// <param name="Line">What it is.</param>
public sealed record AiTargetArgs(string Id, int Index, AiTargetLine Line) : AiArgs(Id);

/// <summary>What <c>ai.addGroup</c> takes: a group with nothing in it.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Index">The place it gets.</param>
public sealed record AiGroupArgs(string Id, int Index) : AiArgs(Id);

/// <summary>What <c>ai.setGroupName</c> takes.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Index">The place of the group.</param>
/// <param name="Name">Its name.</param>
public sealed record NameAiGroupArgs(string Id, int Index, string Name) : AiArgs(Id);

/// <summary>What <c>ai.addUnit</c> and <c>ai.setUnit</c> take.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Group">The place of the group.</param>
/// <param name="Index">The place of the line in it, or the one a new line gets.</param>
/// <param name="Line">What it is.</param>
public sealed record AiUnitArgs(string Id, int Group, int Index, AiUnitLine Line) : AiArgs(Id);

/// <summary>What <c>ai.addWave</c> and <c>ai.setWave</c> take.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Index">The place of the wave, or the one a new wave gets.</param>
/// <param name="Line">What it is.</param>
public sealed record AiWaveArgs(string Id, int Index, AiWaveLine Line) : AiArgs(Id);

/// <summary>What <c>ai.setAttack</c> takes; what is null stays.</summary>
/// <param name="Id">The AI.</param>
/// <param name="RepeatedWaves">How many of the last waves come again.</param>
/// <param name="MinimumForces">The id of the group it waits for, or <see cref="AiRules.FirstHeroOnly"/>.</param>
/// <param name="InitialDelay">How many seconds pass before the first wave.</param>
public sealed record AiAttackArgs(string Id, int? RepeatedWaves = null, int? MinimumForces = null, int? InitialDelay = null) : AiArgs(Id);

/// <summary>What <c>ai.setWhen</c> takes.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Place">The list.</param>
/// <param name="Index">The place of the line in it.</param>
/// <param name="Condition">
/// The id of a condition with a name, <see cref="AiRules.Always"/>, or <see cref="AiRules.OwnCondition"/>: that one first asks what the
/// line's condition asked before.
/// </param>
public sealed record AiWhenArgs(string Id, AiPlace Place, int Index, int Condition) : AiArgs(Id);

/// <summary>What <c>ai.addCondition</c> takes: a condition with a free name, and the game's own values.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Index">The place it gets.</param>
/// <param name="Name">The name of one of <c>ai.functions</c>, which it asks; empty to ask nothing yet.</param>
public sealed record AiConditionArgs(string Id, int Index, string Name) : AiArgs(Id);

/// <summary>What <c>ai.setConditionName</c> takes.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Index">The place of the condition.</param>
/// <param name="Name">Its name, which no other condition has.</param>
public sealed record NameAiConditionArgs(string Id, int Index, string Name) : AiArgs(Id);

/// <summary>What <c>ai.setFunction</c> takes: a condition asks something else, with the game's own values.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Place">The list of conditions, or the list of a line that has one of its own.</param>
/// <param name="Index">The place of the condition or the line.</param>
/// <param name="Name">The name of one of <c>ai.functions</c>; empty to ask nothing.</param>
public sealed record AiFunctionArgs(string Id, AiPlace Place, int Index, string Name) : AiArgs(Id);

/// <summary>What <c>ai.choices</c> takes: a parameter of a condition.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Place">The list of conditions, or the list of a line that has one of its own.</param>
/// <param name="Index">The place of the condition or the line.</param>
/// <param name="Path">Where the parameter is in it.</param>
public sealed record AiParameterArgs(string Id, AiPlace Place, int Index, string Path) : AiArgs(Id);

/// <summary>What <c>ai.setParameter</c> takes.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Place">The list of conditions, or the list of a line that has one of its own.</param>
/// <param name="Index">The place of the condition or the line.</param>
/// <param name="Path">Where the parameter is in it.</param>
/// <param name="Kind">What it holds now.</param>
/// <param name="Value">The key of a named value, the name of a function, or what was typed.</param>
/// <param name="Holder">
/// The number of the function whose parameter it is, as the user saw it: when another has taken its place since, it is refused. Null for
/// whichever is there.
/// </param>
public sealed record SetAiParameterArgs(
    string Id, AiPlace Place, int Index, string Path, ParameterKind Kind, string Value, int? Holder = null) : AiArgs(Id);

/// <summary>
/// What <c>ai.remove</c> and <c>ai.duplicate</c> take. The waves of a group go with it. Copies come after the last of the lines.
/// </summary>
/// <param name="Id">The AI.</param>
/// <param name="Place">The list.</param>
/// <param name="Indexes">The places of the lines, each once.</param>
public sealed record AiLinesArgs(string Id, AiPlace Place, IReadOnlyList<int> Indexes) : AiArgs(Id);

/// <summary>What <c>ai.move</c> takes: lines that go together to another place of their list.</summary>
/// <param name="Id">The AI.</param>
/// <param name="Place">The list.</param>
/// <param name="Indexes">The places of the lines.</param>
/// <param name="To">The place of the line they go before, or the number of lines for the end.</param>
public sealed record MoveAiLinesArgs(string Id, AiPlace Place, IReadOnlyList<int> Indexes, int To) : AiArgs(Id);
