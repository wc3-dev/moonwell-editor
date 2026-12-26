using System.Text;
using War3Net.Build.Extensions;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>The game's <c>UI\TriggerData.txt</c>: what each of its sections lists, in the file's order.</summary>
internal sealed class CatalogFile
{
    /// <summary>The section with the functions of each kind.</summary>
    public static IReadOnlyDictionary<FunctionKind, string> FunctionSections { get; } = new Dictionary<FunctionKind, string>
    {
        [FunctionKind.Event] = "TriggerEvents",
        [FunctionKind.Condition] = "TriggerConditions",
        [FunctionKind.Action] = "TriggerActions",
        [FunctionKind.Call] = "TriggerCalls",
    };

    private readonly Dictionary<string, List<CatalogEntry>> _sections = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the file's text. The game's own file has lines with no value and lines that name another function than the one
    /// they are at; those say nothing.
    /// </summary>
    public CatalogFile(string text)
    {
        List<CatalogEntry> section = [];
        foreach (var each in text.Split('\n'))
        {
            var line = each.Trim();
            if (line.StartsWith('['))
            {
                _sections[line.Trim('[', ']')] = section = [];
                continue;
            }

            // Older files have a line with a - for its =.
            var end = line.Contains('=') ? line.IndexOf('=') : line.IndexOf('-');
            if (end <= 0 || line.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            var (key, value) = (line[..end], line[(end + 1)..]);
            if (!key.StartsWith('_'))
            {
                section.Add(new CatalogEntry(key, value));
            }
            else if (section.LastOrDefault() is { } last && last.FieldOf(key) is { } field)
            {
                last.Fields[field] = value;
            }
        }
    }

    /// <summary>What a section lists; the first of a key counts, as one value is there twice.</summary>
    public IEnumerable<CatalogEntry> Section(string name) =>
        _sections.GetValueOrDefault(name, []).DistinctBy(entry => entry.Key, StringComparer.Ordinal);

    /// <summary>Puts more into a section, before what it has.</summary>
    public void PutFirst(string name, IEnumerable<CatalogEntry> entries) =>
        _sections[name] = [.. entries, .. _sections.GetValueOrDefault(name, [])];

    /// <summary>
    /// What War3Net needs to read a map's triggers: how many arguments each function has. Its own reader stops at lines the
    /// game's file has, so it gets a file with nothing else in it.
    /// </summary>
    public TriggerData ForWar3Net()
    {
        var text = new StringBuilder();
        foreach (var (kind, section) in FunctionSections)
        {
            text.Append($"[{section}]\n");
            foreach (var entry in Section(section))
            {
                IEnumerable<string> before = kind == FunctionKind.Call ? ["0", "0", "nothing"] : ["0"];
                text.Append($"{entry.Key}={string.Join(',', before.Concat(entry.Arguments(kind)))}\n");
                text.Append($"_{entry.Key}_Defaults=\n");
            }
        }

        return new StringReader(text.ToString()).ReadTriggerData();
    }
}

/// <summary>One thing a section lists: <c>abilcode=0,1,1,WESTRING_TRIGTYPE_abilcode,integer</c>.</summary>
/// <param name="Key">Its key.</param>
/// <param name="Text">What it says, as in the file: values with a comma between them.</param>
internal sealed record CatalogEntry(string Key, string Text)
{
    // The one field whose name the file leaves out: _BlzGetUnitCollisionSize=TC_UNIT.
    private const string Unnamed = "Category";

    /// <summary>What the lines after it add, by name: <c>_CreateNUnitsAtLoc_Defaults=...</c> is its <c>Defaults</c>.</summary>
    public Dictionary<string, string> Fields { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>One of its values; empty when it has no such.</summary>
    /// <param name="index">Its number from 0.</param>
    /// <param name="count">How many values there are: the last one may have commas in it.</param>
    public string Value(int index, int count) => Text.Split(',', count).ElementAtOrDefault(index)?.Trim() ?? "";

    /// <summary>A field; empty when it has no such.</summary>
    public string Field(string name) => Fields.GetValueOrDefault(name, "");

    /// <summary>A function's arguments, by their types. Before them is a game version, and for a call two values more.</summary>
    public IReadOnlyList<string> Arguments(FunctionKind kind) =>
    [
        .. Text.Split(',')
            .Skip(kind == FunctionKind.Call ? 3 : 1)
            .Select(type => type.Trim())
            .Where(type => type is not ("" or "nothing")),
    ];

    /// <summary>The field a line adds to it; null for a line that is about another function.</summary>
    public string? FieldOf(string key)
    {
        var own = "_" + Key;
        return string.Equals(key, own, StringComparison.OrdinalIgnoreCase) ? Unnamed
            : key.StartsWith(own + "_", StringComparison.OrdinalIgnoreCase) ? key[(own.Length + 1)..]
            : null;
    }
}
