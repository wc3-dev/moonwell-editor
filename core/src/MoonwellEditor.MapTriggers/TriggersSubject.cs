using MoonwellEditor.Bridge;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;

namespace MoonwellEditor.MapTriggers;

/// <summary>The open map's triggers.</summary>
public sealed class TriggersSubject(MapSubject map, GameFunctions functions) : Subject("triggers")
{
    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<CatalogView>("catalog", () => functions.Need().View),
        Command.Of<TriggerTree>("tree", () => Triggers.Tree),
        Command.Of<CategoryArgs, IReadOnlyList<CardView>>(
            "cards", args => Triggers.Document.Cards(args.Category, Triggers.Names)),
        Command.Of<ItemArgs, TriggerView>("trigger", args => Triggers.Document.Trigger(args.Id, Triggers.Names)),
        Command.Of<ItemArgs, VariableView>("variable", args => Triggers.Document.Variable(args.Id, Triggers.Names)),
        Command.Of<FunctionArgs, ParameterChoices>(
            "choices", args => Triggers.Document.Choices(args.Trigger, args.Path, Triggers.Names)),
        Command.Of<MeaningsArgs, IReadOnlyList<Meaning>>("meanings", args => Triggers.Document.Meanings(
            args.Trigger, args.Place, args.Kind, args.Line, args.Changes, args.Pointed ?? [], Triggers.Names)),
        Command.Of<ItemArgs, IReadOnlyList<string>>(
            "emptiedByDelete", args => Triggers.Document.Emptied(edits => edits.Delete(args.Id))),
        Command.Of<SetVariableArgs, IReadOnlyList<string>>(
            "emptiedBySetVariable", args => Triggers.Document.Emptied(edits => edits.SetVariable(args.Id, args.Variable))),
        Command.Of<UsesArgs, TriggerUses>("uses", args => Triggers.Uses(args.Names.ToHashSet(StringComparer.Ordinal))),

        Command.Of<AddItemArgs, int>("add", args => Triggers.Edit(edits => edits.Add(args.Kind, args.Parent))),
        Command.Do<RenameItemArgs>("rename", args => Triggers.Edit(edits => edits.Rename(args.Id, args.Name))),
        Command.Do<MoveItemArgs>("move", args => Triggers.Edit(edits => edits.Move(args.Id, args.Parent, args.Index))),
        Command.Do<ItemArgs>("delete", args => Triggers.Edit(edits => edits.Delete(args.Id))),
        Command.Do<SetOptionsArgs>("setOptions", args => Triggers.Edit(edits => edits.SetOptions(args.Id, args.Options))),
        Command.Do<SetCodeArgs>("setCode", args => Triggers.Edit(edits => edits.SetCode(args.Id, args.Code))),
        Command.Do<SetHeaderArgs>("setHeader", args => Triggers.Edit(edits => edits.SetHeader(args.Comment, args.Code))),
        Command.Of<AddVariableArgs, int>(
            "addVariable", args => Triggers.Edit(edits => edits.AddVariable(args.Variable, args.Parent))),
        Command.Do<SetVariableArgs>("setVariable", args => Triggers.Edit(edits => edits.SetVariable(args.Id, args.Variable))),

        Command.Of<AddFunctionArgs, string>(
            "addFunction", args => Triggers.Edit(edits => edits.AddFunction(
                args.Trigger, args.Place, args.Kind, args.Name, args.Values, args.Test))),
        Command.Do<FillFunctionArgs>("fillFunction", args => Triggers.Edit(edits => edits.Fill(args.Trigger, args.Path, args.Values))),
        Command.Do<FunctionArgs>("copyFunction", args => Triggers.Document.Copy(args.Trigger, args.Path)),
        Command.Of<PasteFunctionArgs, string>(
            "pasteFunction", args => Triggers.Edit(edits => edits.Paste(args.Trigger, args.Place))),
        Command.Of<ChangeFunctionArgs, string>(
            "changeFunction", args => Triggers.Edit(edits => edits.ChangeFunction(
                args.Trigger, args.Path, args.Name, args.Values, args.Test))),
        Command.Do<EnableFunctionArgs>(
            "enableFunction", args => Triggers.Edit(edits => edits.EnableFunction(args.Trigger, args.Path, args.Enabled))),
        Command.Do<MoveFunctionArgs>(
            "moveFunction", args => Triggers.Edit(edits => edits.MoveFunction(args.Trigger, args.Path, args.Target, args.Place))),
        Command.Do<FunctionArgs>("deleteFunction", args => Triggers.Edit(edits => edits.DeleteFunction(args.Trigger, args.Path))),
        Command.Do<SetParameterArgs>(
            "setParameter", args => Triggers.Edit(edits => edits.SetParameter(
                args.Trigger, args.Path, new GivenValue(args.Kind, args.Value, args.Inside), args.Holder))),
        Command.Do<SetPointArgs>(
            "setPoint", args => Triggers.Edit(edits => edits.SetPoint(args.Trigger, args.Path, args.X, args.Y, args.Holder))),

        Command.Do<SetPlacesArgs>("setPlaces", args => Triggers.Edit(edits => edits.SetPlaces(args.Places))),
        Command.Do<SetFoldedArgs>("setFolded", args => Triggers.Edit(edits =>
        {
            edits.SetPlaces(args.Places);
            edits.SetFolded(args.Id, args.Folded);
        })),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(TriggersError), typeof(MapError), typeof(GameDataError)];

    private TriggersPart Triggers => map.Need().Part<TriggersPart>();
}

/// <summary>A category, whose cards are on one grid.</summary>
/// <param name="Category">Its id; the map's own for what is in no category.</param>
public sealed record CategoryArgs(int Category);

/// <summary>An item of the tree.</summary>
/// <param name="Id">Its id.</param>
public sealed record ItemArgs(int Id);

/// <summary>Things on the map.</summary>
/// <param name="Names">Their names in the script, such as <c>gg_snd_Horn</c>.</param>
public sealed record UsesArgs(IReadOnlyList<string> Names);

/// <summary>A new category, trigger, script or comment, which gets the first free name of its kind.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Parent">The id of the category it goes into, after what is there.</param>
public sealed record AddItemArgs(TriggerItemKind Kind, int Parent);

/// <summary>An item's new name.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">The name.</param>
public sealed record RenameItemArgs(int Id, string Name);

/// <summary>An item's new place in the tree.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Parent">The id of the category it goes into.</param>
/// <param name="Index">Its place among what is there, counted without itself.</param>
public sealed record MoveItemArgs(int Id, int Parent, int Index);

/// <summary>What changes about a trigger.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Options">What changes; what is left out stays.</param>
public sealed record SetOptionsArgs(int Id, TriggerOptions Options);

/// <summary>The new text of a script, or of a trigger that is text.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Code">The text.</param>
public sealed record SetCodeArgs(int Id, string Code);

/// <summary>The map's own script; what is left out stays.</summary>
/// <param name="Comment">The comment on it.</param>
/// <param name="Code">Its text.</param>
public sealed record SetHeaderArgs(string? Comment = null, string? Code = null);

/// <summary>A new variable.</summary>
/// <param name="Parent">The id of the category it goes into.</param>
/// <param name="Variable">What it is.</param>
public sealed record AddVariableArgs(int Parent, VariableInput Variable);

/// <summary>What a variable becomes.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Variable">All about it.</param>
public sealed record SetVariableArgs(int Id, VariableInput Variable);

/// <summary>A function or a parameter of a trigger.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Path">Where it is in the trigger.</param>
public sealed record FunctionArgs(int Trigger, string Path);

/// <summary>A line that the user types for a trigger.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Place">Where a new function goes.</param>
/// <param name="Kind">What it is; null for an event, a condition or an action, which goes last in the trigger's list of its kind.</param>
/// <param name="Line">The line.</param>
/// <param name="Changes">The function that the line changes; null for a new one.</param>
/// <param name="Pointed">Things on the map that the line names, by their names in the script.</param>
public sealed record MeaningsArgs(
    int Trigger, FunctionPlace Place, FunctionKind? Kind, string Line, string? Changes = null, IReadOnlyList<Choice>? Pointed = null);

/// <summary>What some parameters of a function hold now.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Path">The function.</param>
/// <param name="Values">What its parameters hold, in their order; null for one that stays as it is.</param>
public sealed record FillFunctionArgs(int Trigger, string Path, IReadOnlyList<GivenValue?> Values);

/// <summary>A new function, with what the game fills in for it.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Place">Where it goes.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Name">Its name.</param>
/// <param name="Values">What its parameters hold, in their order; null for one that the game fills in.</param>
/// <param name="Test">The first condition of an If.</param>
public sealed record AddFunctionArgs(
    int Trigger, FunctionPlace Place, FunctionKind Kind, string Name, IReadOnlyList<GivenValue?>? Values = null, GivenFunction? Test = null);

/// <summary>A place for the function that was copied.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Place">Where it goes.</param>
public sealed record PasteFunctionArgs(int Trigger, FunctionPlace Place);

/// <summary>Another function in the place of one, with what the game fills in for it. What was in the old one goes.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Path">The old one.</param>
/// <param name="Name">The new one's name.</param>
/// <param name="Values">What its parameters hold, in their order; null for one that the game fills in.</param>
/// <param name="Test">The first condition of an If.</param>
public sealed record ChangeFunctionArgs(
    int Trigger, string Path, string Name, IReadOnlyList<GivenValue?>? Values = null, GivenFunction? Test = null);

/// <summary>Whether a function counts.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Path">The function.</param>
/// <param name="Enabled">False to switch it off.</param>
public sealed record EnableFunctionArgs(int Trigger, string Path, bool Enabled);

/// <summary>A function's new place.</summary>
/// <param name="Trigger">The id of the trigger it is in.</param>
/// <param name="Path">The function.</param>
/// <param name="Target">The id of the trigger it goes to, which can be the same.</param>
/// <param name="Place">Where it goes there.</param>
public sealed record MoveFunctionArgs(int Trigger, string Path, int Target, FunctionPlace Place);

/// <summary>A parameter's new value.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Path">The parameter.</param>
/// <param name="Kind">What it holds now.</param>
/// <param name="Value">The key of a named value, the name of a variable or function, or what was typed.</param>
/// <param name="Inside">What the parameters of a function hold, each null for what the game fills in; or the index of an array.</param>
/// <param name="Holder">
/// The number of the function whose parameter it is, as the user saw it: when another has taken its place since, it is refused. Null for
/// whichever is there.
/// </param>
public sealed record SetParameterArgs(
    int Trigger, string Path, ParameterKind Kind, string Value, IReadOnlyList<GivenValue?>? Inside = null, int? Holder = null);

/// <summary>A point of the ground for a parameter that holds one.</summary>
/// <param name="Trigger">The trigger's id.</param>
/// <param name="Path">The parameter.</param>
/// <param name="X">How far east the point is, in the game's coordinates.</param>
/// <param name="Y">How far north.</param>
/// <param name="Holder">The number of the function whose parameter it is, as in <see cref="SetParameterArgs"/>.</param>
public sealed record SetPointArgs(int Trigger, string Path, double X, double Y, int? Holder = null);

/// <summary>Where cards were put.</summary>
/// <param name="Places">The cards.</param>
public sealed record SetPlacesArgs(IReadOnlyList<CardMove> Places);

/// <summary>A card folded or unfolded.</summary>
/// <param name="Id">Its item's id.</param>
/// <param name="Folded">Whether it shows only its title bar.</param>
/// <param name="Places">Where the grid's cards are: a card has to have a place to be folded.</param>
public sealed record SetFoldedArgs(int Id, bool Folded, IReadOnlyList<CardMove> Places);
