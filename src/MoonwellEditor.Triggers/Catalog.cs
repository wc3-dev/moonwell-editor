namespace MoonwellEditor.Triggers;

/// <summary>A piece of a function's sentence: text, or the place of an argument.</summary>
/// <param name="Text">The text, or the argument's name (<c>Time</c>).</param>
/// <param name="Argument">The argument's number from 0; null for text.</param>
public sealed record SentencePart(string Text, int? Argument = null);

/// <summary>A category of functions.</summary>
/// <param name="Key">Its key in the game's file (<c>TC_UNIT</c>).</param>
/// <param name="Title">Its name.</param>
/// <param name="Icon">Its icon's path in the game.</param>
/// <param name="Shown">False when World Editor leaves its name out of a function's title.</param>
public sealed record FunctionCategory(string Key, string Title, string Icon, bool Shown);

/// <summary>A type of value, of a variable or of a function's argument.</summary>
/// <param name="Key">Its key in the game's file (<c>unitcode</c>).</param>
/// <param name="Title">Its name.</param>
/// <param name="Variable">Whether a variable may have it.</param>
/// <param name="Base">The type of the script it is made of (<c>integer</c>); null when it is one itself.</param>
/// <param name="AsBase">Whether a parameter of it takes what gives its base type too, as World Editor's String does.</param>
/// <param name="Default">What a variable of it starts with in the script when the map gives no value; null for nothing.</param>
/// <param name="OfFiles">Whether its values are the paths of files, which can be the map's own beside those that have a name.</param>
internal sealed record CatalogType(string Key, string Title, bool Variable, string? Base, bool AsBase, string? Default, bool OfFiles)
{
    /// <summary>Its type in the script.</summary>
    public string Script => Base ?? Key;
}

/// <summary>A value that a type offers by name.</summary>
/// <param name="Key">The name a map's file holds (<c>Player00</c>).</param>
/// <param name="Type">The type it is a value of.</param>
/// <param name="Title">Its name (Player 1 (Red)).</param>
/// <param name="Code">What it is in the script.</param>
internal sealed record CatalogPreset(string Key, string Type, string Title, string Code);

/// <summary>A function a trigger can use.</summary>
/// <param name="Name">Its name in a map's file.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Category">Its category; null when the game's file names none.</param>
/// <param name="Title">Its name in World Editor's lists.</param>
/// <param name="Sentence">Its sentence.</param>
/// <param name="Arguments">The types of its arguments.</param>
/// <param name="Defaults">What a new one's arguments hold; empty for nothing. There may be fewer than arguments, or more.</param>
/// <param name="Returns">What a call gives; empty for the other kinds.</param>
/// <param name="InEvents">Whether a call may be used in an event's arguments.</param>
/// <param name="ScriptName">Its name in the script.</param>
/// <param name="Hint">World Editor's hint; empty for none.</param>
/// <param name="Offered">Whether the user can choose it; a file can have it all the same.</param>
/// <param name="Limits">The least and the most that each argument can be; null for no such. There may be fewer than arguments.</param>
internal sealed record CatalogFunction(
    string Name,
    FunctionKind Kind,
    FunctionCategory? Category,
    string Title,
    IReadOnlyList<SentencePart> Sentence,
    IReadOnlyList<string> Arguments,
    IReadOnlyList<string> Defaults,
    string Returns,
    bool InEvents,
    string ScriptName,
    string Hint,
    bool Offered,
    IReadOnlyList<(double? Least, double? Most)> Limits)
{
    /// <summary>Its name in a list of all categories, as World Editor writes it: Unit - Create Units Facing Angle.</summary>
    public string FullTitle => Category is { Shown: true } ? $"{Category.Title} - {Title}" : Title;

    /// <summary>Its sentence, with the names of its arguments: Owner of [Unit].</summary>
    public string Reads => string.Concat(Sentence.Select(part => part.Argument == null ? part.Text : $"[{part.Text}]"));
}
