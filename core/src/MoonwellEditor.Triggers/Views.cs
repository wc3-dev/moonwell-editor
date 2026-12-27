namespace MoonwellEditor.Triggers;

/// <summary>An item of the trigger tree.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Parent">The id of the category it is in; null for the map itself.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Name">Its name.</param>
/// <param name="Enabled">False for a trigger that is switched off.</param>
/// <param name="Expanded">Whether World Editor shows a category open.</param>
public sealed record TreeItem(int Id, int? Parent, TriggerItemKind Kind, string Name, bool Enabled, bool Expanded);

/// <summary>A trigger or a script that uses something on the map.</summary>
/// <param name="Id">Its id; the map's own for the map's script.</param>
/// <param name="Name">Its name.</param>
/// <param name="InText">Whether it names it in a text of the user's, which follows no change.</param>
public sealed record TriggerUser(int Id, string Name, bool InText);

/// <summary>A card of a category's grid.</summary>
/// <param name="Id">The item's id.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Name">Its name.</param>
/// <param name="Place">Where it is; null for one that was never moved, which the page places.</param>
/// <param name="Trigger">A trigger, script or comment; null for the other kinds.</param>
/// <param name="Variable">A variable; null for the other kinds.</param>
/// <param name="Count">How many items a category has in it, at any depth; 0 for the other kinds.</param>
public sealed record CardView(
    int Id, TriggerItemKind Kind, string Name, CardPlace? Place, TriggerView? Trigger, VariableView? Variable, int Count);

/// <summary>A trigger, a script or a comment.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Name">Its name.</param>
/// <param name="Description">Its comment.</param>
/// <param name="Enabled">Whether it is enabled.</param>
/// <param name="InitiallyOn">Whether it is on when the game starts.</param>
/// <param name="RunOnInit">Whether a trigger that is text runs when the game starts.</param>
/// <param name="Events">Its events.</param>
/// <param name="Conditions">Its conditions.</param>
/// <param name="Actions">Its actions.</param>
/// <param name="Code">The text of a script, or of a trigger that is text; null for the other kinds.</param>
public sealed record TriggerView(
    int Id,
    TriggerItemKind Kind,
    string Name,
    string Description,
    bool Enabled,
    bool InitiallyOn,
    bool RunOnInit,
    IReadOnlyList<FunctionView> Events,
    IReadOnlyList<FunctionView> Conditions,
    IReadOnlyList<FunctionView> Actions,
    string? Code);

/// <summary>A function in a trigger.</summary>
/// <param name="Id">
/// Its number, which it keeps as long as the map is open: through edits, moves and undo. One that is changed for another is new.
/// </param>
/// <param name="Path">What the messages about it call it, by its number: it is the same wherever edits and undo put the function.</param>
/// <param name="Name">Its name in the game's list.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Title">Its name in World Editor's lists.</param>
/// <param name="Category">Its category's key; empty for none.</param>
/// <param name="Enabled">False when it is switched off.</param>
/// <param name="Sentence">Its sentence.</param>
/// <param name="Blocks">Its blocks, for a function that holds others.</param>
public sealed record FunctionView(
    int Id,
    string Path,
    string Name,
    FunctionKind Kind,
    string Title,
    string Category,
    bool Enabled,
    IReadOnlyList<TextPart> Sentence,
    IReadOnlyList<BlockView> Blocks);

/// <summary>A block of a function that holds others: the actions an If does.</summary>
/// <param name="Branch">Its number.</param>
/// <param name="Title">Its title (Then - Actions).</param>
/// <param name="Kind">What it holds: conditions or actions.</param>
/// <param name="Functions">The functions in it.</param>
public sealed record BlockView(int Branch, string Title, FunctionKind Kind, IReadOnlyList<FunctionView> Functions);

/// <summary>A piece of a sentence.</summary>
/// <param name="Text">The text shown.</param>
/// <param name="Parameter">The parameter it shows; null for text.</param>
public sealed record TextPart(string Text, ParameterView? Parameter = null);

/// <summary>A parameter of a function.</summary>
/// <param name="Path">What the messages about it call it: the path of the function it is in, and its way in that.</param>
/// <param name="Name">What the sentence calls it (Time); empty for an array's index.</param>
/// <param name="Kind">What it holds.</param>
/// <param name="Value">What the map's file has: a named value's key, a variable's or function's name, or what was typed.</param>
/// <param name="Text">What it holds, as shown.</param>
/// <param name="Typed">A typed value as its box starts: not rounded, and a text of the strings file as that text. Else empty.</param>
/// <param name="Function">The function it holds; null for the other kinds.</param>
/// <param name="Index">The index, when it holds an array; else null.</param>
public sealed record ParameterView(
    string Path,
    string Name,
    ParameterKind Kind,
    string Value,
    string Text,
    string Typed,
    FunctionView? Function,
    ParameterView? Index);

/// <summary>A variable.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Type">Its type's key.</param>
/// <param name="TypeTitle">Its type's name.</param>
/// <param name="IsArray">Whether it is an array.</param>
/// <param name="Size">An array's size.</param>
/// <param name="Initial">What it starts with, as the map's file has it; empty for what its type starts with.</param>
/// <param name="InitialText">That as shown.</param>
/// <param name="Typed">A typed one as its box starts: a text of the strings file as that text. Else empty.</param>
public sealed record VariableView(
    int Id, string Name, string Type, string TypeTitle, bool IsArray, int Size, string Initial, string InitialText, string Typed);

/// <summary>What a parameter can be set to.</summary>
/// <param name="Type">The name of its type.</param>
/// <param name="Presets">The values its type has names for.</param>
/// <param name="Variables">The variables, and the things on the map.</param>
/// <param name="Functions">The functions, by their titles.</param>
/// <param name="Value">Whether it takes a value that is typed in.</param>
/// <param name="Lines">Whether that value can have several lines.</param>
/// <param name="Object">The kind of the object whose id that value is; null for any other value.</param>
/// <param name="Files">The map's files whose path that value can be.</param>
/// <param name="Ready">The values made of what there is where it stands, the likeliest first.</param>
/// <param name="Clicks">What each thing that is clicked on the map gives it.</param>
/// <param name="Number">What there is to know of a number; null for any other value.</param>
public sealed record ParameterChoices(
    string Type,
    IReadOnlyList<Choice> Presets,
    IReadOnlyList<Choice> Variables,
    IReadOnlyList<FunctionChoice> Functions,
    bool Value,
    bool Lines,
    ObjectKind? Object,
    IReadOnlyList<string> Files,
    IReadOnlyList<ReadyValue> Ready,
    IReadOnlyList<MapClick> Clicks,
    NumberRange? Number);

/// <summary>A function that a parameter can be set to.</summary>
/// <param name="Value">Its name in the map's file.</param>
/// <param name="Text">Its title after its category's.</param>
/// <param name="Reads">Its sentence, with the names of its parameters: <c>Owner of [Unit]</c>.</param>
/// <param name="Empty">Whether it gives nothing here, as none of the trigger's events tells what it asks.</param>
public sealed record FunctionChoice(string Value, string Text, string Reads, bool Empty);

/// <summary>What there is to know of a number that a parameter holds.</summary>
/// <param name="Whole">Whether it is a whole number.</param>
/// <param name="Angle">Whether it is degrees round.</param>
/// <param name="Least">The least it can be; null for no such.</param>
/// <param name="Most">The most it can be; null for no such.</param>
public sealed record NumberRange(bool Whole, bool Angle, double? Least, double? Most);

/// <summary>One of the things a parameter can be set to.</summary>
/// <param name="Value">What the map's file then has.</param>
/// <param name="Text">Its name.</param>
public sealed record Choice(string Value, string Text);

/// <summary>What the user can point at on the map to fill a parameter.</summary>
public enum MapPick
{
    /// <summary>A placed unit.</summary>
    Unit,

    /// <summary>A placed item.</summary>
    Item,

    /// <summary>A placed destructable.</summary>
    Destructable,

    /// <summary>A region.</summary>
    Region,

    /// <summary>A camera.</summary>
    Camera,

    /// <summary>A point of the ground.</summary>
    Point,
}

/// <summary>What the page shows of the game's functions.</summary>
/// <param name="Categories">The categories.</param>
/// <param name="Functions">The events, conditions and actions, each kind by their full titles.</param>
/// <param name="VariableTypes">The types a variable can have, in the order of World Editor's dialog.</param>
public sealed record CatalogView(
    IReadOnlyList<FunctionCategory> Categories, IReadOnlyList<FunctionEntry> Functions, IReadOnlyList<VariableType> VariableTypes);

/// <summary>A function a trigger can have.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Category">Its category's key; empty for none.</param>
/// <param name="Title">Its title after its category's: Unit - Create Units Facing Angle.</param>
/// <param name="Sentence">Its sentence.</param>
/// <param name="Hint">World Editor's hint; empty for none.</param>
/// <param name="Often">Its place among those of its kind that are used most, from 0; null for any other.</param>
public sealed record FunctionEntry(
    string Name, FunctionKind Kind, string Category, string Title, IReadOnlyList<SentencePart> Sentence, string Hint, int? Often = null);

/// <summary>A type a variable can have.</summary>
/// <param name="Key">Its key.</param>
/// <param name="Title">Its name.</param>
/// <param name="Presets">The values it has names for, which such a variable can start with.</param>
/// <param name="Value">Whether it can start with a value that is typed in.</param>
/// <param name="Lines">Whether that value can have several lines.</param>
/// <param name="Object">The kind of the object whose id that value is; null for any other value.</param>
public sealed record VariableType(
    string Key, string Title, IReadOnlyList<Choice> Presets, bool Value, bool Lines, ObjectKind? Object);
