namespace MoonwellEditor.Objects;

/// <summary>What each object's records hold, as text, to tell which objects changed.</summary>
public sealed partial class ObjectsPart
{
    /// <summary>
    /// Every object the map has records of, by kind and id, as one line of text: a custom object's base, and its modifications
    /// sorted. Two equal lines mean equal objects: which of the two files has a modification makes no difference, nor does an
    /// empty record in one of them. So an edit that was changed back in a map without skin files leaves nothing to save. A standard
    /// object with no modifications is left out, as it differs from nothing.
    /// </summary>
    private Dictionary<string, string> Describe()
    {
        var objects = new Dictionary<string, (string From, List<FieldMod> Mods)>(StringComparer.Ordinal);
        void Add(string key, string from, IReadOnlyList<FieldMod> mods)
        {
            if (!objects.TryGetValue(key, out var before))
            {
                objects[key] = before = (from, []);
            }

            before.Mods.AddRange(mods);
        }

        foreach (var (kind, files) in _kinds)
        {
            foreach (var file in files.Files)
            {
                foreach (var entry in file.Custom)
                {
                    Add(CustomKey(kind, entry.Id), $"from {entry.BaseId}: ", entry.Mods);
                }

                foreach (var entry in file.Original.Where(entry => entry.Mods.Count > 0))
                {
                    Add($"{kind} standard {entry.BaseId}", "", entry.Mods);
                }
            }
        }

        return objects.ToDictionary(pair => pair.Key, pair => pair.Value.From + Describe(pair.Value.Mods), StringComparer.Ordinal);
    }

    /// <summary>
    /// What the map says of an object, as one line of text: two objects with equal ones are alike, also when they are of two maps. Null for
    /// a standard object that the map leaves as it is, and for one that it does not have.
    /// </summary>
    public string? ChangesOf(ObjectKind kind, string id) =>
        _kinds[kind].Find(id) is { } found && ((found.Custom && !IsOfCampaign(kind, found)) || IsChanged(kind, found))
            ? $"from {found.BaseId}: {Describe(new[] { false, true }.SelectMany(skin => found.Entry(skin)?.Mods ?? []))}"
            : null;

    private static string CustomKey(ObjectKind kind, string id) => $"{kind} custom {id}";

    private string Describe(IEnumerable<FieldMod> mods) => string.Join(" | ", mods
        .Select(mod => $"{mod.FieldId()} {mod.Level} {mod.Pointer} {Describe(mod.Value)}")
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
