namespace MoonwellEditor.Files.Game;

/// <summary>
/// The settings that World Editor has a table for: the gameplay constants, which a map changes in <c>war3mapMisc.txt</c>, and the texts,
/// pictures and sounds of the game's interface, which it changes in <c>war3mapSkin.txt</c>.
/// </summary>
/// <param name="Constants">The gameplay constants, in the order of their table.</param>
/// <param name="Interface">What the interface has, in the order of its table.</param>
/// <param name="PostProcessing">
/// The game's values for how a finished picture is worked over, by <c>section.key</c>, which a map changes in
/// <c>war3mapPostProcessing.txt</c>.
/// </param>
public sealed record SettingData(
    IReadOnlyList<SettingField> Constants, IReadOnlyList<SettingField> Interface, IReadOnlyDictionary<string, string> PostProcessing);

/// <summary>One of those settings: a value of a section of the map's text file.</summary>
/// <param name="Id">
/// What it goes by in the editor: its key, with its section before it where that is not the file's main one (<c>MaxHeroLevel</c>,
/// <c>TWN1.DependencyOr</c>).
/// </param>
/// <param name="Section">The section of the map's file.</param>
/// <param name="Key">The key in that section.</param>
/// <param name="Label">World Editor's label, without its category where that is what it starts with.</param>
/// <param name="Category">What it is listed under: the start of World Editor's label, for those that share it.</param>
/// <param name="Type">The kind of value.</param>
/// <param name="Meta">The table's type as written (<c>unrealList</c>), which says how World Editor writes the value.</param>
/// <param name="Choice">
/// The key of its list in <see cref="GameData.Choices"/>: what a text can be, or what the numbers of a table are for; null for none.
/// </param>
/// <param name="ListOf">For a list of objects, what it holds; null for other types.</param>
/// <param name="Asset">What game file it names; null for none.</param>
/// <param name="Min">The least value World Editor takes, for each number of a list; null for none.</param>
/// <param name="Max">The most value World Editor takes, for each number of a list; null for none.</param>
/// <param name="MaxLength">The most characters World Editor takes; null for a value that is no text.</param>
/// <param name="InStrings">Whether World Editor keeps it with the map's strings, and only the number of its entry in the file.</param>
/// <param name="CanBeEmpty">Whether it can have no value.</param>
/// <param name="Value">The game's value; empty when it has none.</param>
/// <param name="SetValues">The values that are others in one of the balance sets, by set (<c>custom_v1</c>).</param>
public sealed record SettingField(
    string Id,
    string Section,
    string Key,
    string Label,
    string Category,
    FieldType Type,
    string Meta,
    string? Choice,
    ListOf? ListOf,
    AssetKind? Asset,
    double? Min,
    double? Max,
    int? MaxLength,
    bool InStrings,
    bool CanBeEmpty,
    string Value,
    IReadOnlyDictionary<string, string> SetValues)
{
    /// <summary>The game's value where it reads the tables of a balance set (<see cref="MapOptions.Values"/>).</summary>
    public string ValueIn(string? set) => set != null && SetValues.TryGetValue(set, out var value) ? value : Value;
}
