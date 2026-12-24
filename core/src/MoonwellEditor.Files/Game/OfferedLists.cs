using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The lists World Editor offers for fields the data keeps as text (mdlsvensson, 2026-10-27): a building's ground texture is
/// one of the game's splats, and a building's or a destructable's shadow is one that a standard building or destructable has.
/// </summary>
internal static class OfferedLists
{
    /// <summary>The metadata types of those fields, which are the names of the lists too.</summary>
    public const string Splat = "uberSplat";

    /// <inheritdoc cref="Splat"/>
    public const string Shadow = "shadowTexture";

    /// <summary>The table of the splats.</summary>
    public const string SplatTable = "splats/ubersplatdata.slk";

    // A shadow is named by the objects that have it, cut after this many characters.
    private const int NamesLimit = 48;

    /// <summary>Whether fields of a metadata type have such a list.</summary>
    public static bool Has(string type) => type is Splat or Shadow;

    /// <summary>
    /// The ground textures: None, then each splat by World Editor's name for it, in the order of the names; one with no name
    /// shows its code. The table's first row, INIT, is not a splat.
    /// </summary>
    /// <param name="table">The rows of <see cref="SplatTable"/>.</param>
    /// <param name="label">Gives World Editor's text for a key, or the key when it has none.</param>
    public static ChoiceList Splats(IReadOnlyList<MetaRow> table, Func<string, string> label) => List(table
        .Where(row => row.Id != "INIT")
        .Select(row =>
        {
            var key = "WESTRING_UBERSPLAT_" + row.Id;
            var name = label(key);
            return new ChoiceEntry(row.Id, name == key ? row.Id : name, []);
        })
        .OrderBy(entry => entry.Label, StringComparer.OrdinalIgnoreCase)
        .ThenBy(entry => entry.Value, StringComparer.Ordinal));

    /// <summary>
    /// The shadows: None, then those of the standard buildings and those of the standard destructables, each once, named by the
    /// objects that have it and in the order of those names.
    /// </summary>
    public static ChoiceList Shadows(KindData units, KindData destructables) => List(
    [
        .. ShadowsOf(units, "ushb", Texts.Get("choice.buildings")),
        .. ShadowsOf(destructables, "bshd", Texts.Get("choice.destructables")),
    ]);

    private static ChoiceList List(IEnumerable<ChoiceEntry> entries) =>
        new(false, FieldStore.String, [new ChoiceEntry("", Texts.Get("choice.none"), []), .. entries]);

    private static IEnumerable<ChoiceEntry> ShadowsOf(KindData data, string field, string heading) => data.Objects
        .OrderBy(standard => standard.Row)
        .Select(standard => (Value: standard.Values.GetValueOrDefault(field, "").Trim(), Name: FileNames.NameOf(standard)))
        .Where(each => each.Value is not ("" or "_"))
        .GroupBy(each => FileNames.Key(each.Value), StringComparer.Ordinal)
        .Select(file => new ChoiceEntry(
            file.First().Value, FileNames.Joined(file.Select(each => each.Name).Distinct(), NamesLimit), [], heading))
        .OrderBy(entry => entry.Label, StringComparer.OrdinalIgnoreCase);
}
