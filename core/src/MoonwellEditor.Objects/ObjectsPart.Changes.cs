using MoonwellEditor.Files;

namespace MoonwellEditor.Objects;

/// <summary>What each object's records hold, as text, to tell which objects changed.</summary>
public sealed partial class ObjectsPart
{
    /// <summary>
    /// Every object the map has records of, by kind and id, as one line of text: for each of its entries (main file first)
    /// the file, a custom object's base, and its modifications sorted. Two equal lines mean equal records. A standard object
    /// with no modifications is left out, as it differs from nothing.
    /// </summary>
    private Dictionary<string, string> Describe()
    {
        var objects = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string key, string line) =>
            objects[key] = objects.TryGetValue(key, out var before) ? before + " || " + line : line;

        foreach (var (kind, files) in _kinds)
        {
            foreach (var skin in new[] { false, true })
            {
                var side = skin ? "skin" : "main";
                foreach (var entry in files.File(skin)?.Custom ?? [])
                {
                    Add($"{kind} custom {entry.Id}", $"{side} from {entry.BaseId}: {Describe(entry)}");
                }

                foreach (var entry in files.File(skin)?.Original ?? [])
                {
                    if (entry.Mods.Count > 0)
                    {
                        Add($"{kind} standard {entry.BaseId}", $"{side}: {Describe(entry)}");
                    }
                }
            }
        }

        return objects;
    }

    private string Describe(ObjectEntry entry) => string.Join(" | ", entry.Mods
        .Select(mod => $"{mod.Field} {mod.Level} {mod.Pointer} {Describe(mod.Value)}")
        .Order(StringComparer.Ordinal));

    // A value with its type. A real number is written as its bits, so only an equal number is equal; a text is written as
    // the map shows it, with its length first, so no text can look like the end of one and the start of the next.
    private string Describe(FieldValue value)
    {
        switch (value)
        {
            case FieldValue.Int whole:
                return "int " + whole.Value;
            case FieldValue.Real real:
                return "real " + BitConverter.SingleToInt32Bits(real.Value);
            case FieldValue.Unreal unreal:
                return "unreal " + BitConverter.SingleToInt32Bits(unreal.Value);
            case FieldValue.Text text:
                var shown = _map.Strings.Shown(text.Value);
                return $"text {shown.Length}:{shown}";
            default:
                throw new ArgumentOutOfRangeException(nameof(value), value, null);
        }
    }
}
