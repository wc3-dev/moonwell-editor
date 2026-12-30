using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MoonwellEditor.Settings;

/// <summary>What <c>state.json</c> has: values by their keys, in the file's order.</summary>
internal sealed class EditorState
{
    private const string RecentMapsKey = "recentMaps";

    private static readonly JsonWriterOptions Indented = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly OrderedDictionary<string, JsonElement> _values;

    /// <summary>What a file has; nothing for null.</summary>
    public EditorState(JsonElement? file) => _values = ValuesIn(file);

    /// <summary>The maps opened lately, newest first.</summary>
    public IReadOnlyList<string> RecentMaps
    {
        get => Get(RecentMapsKey) is { ValueKind: JsonValueKind.Array } maps
            ? [.. maps.EnumerateArray().Select(map => LenientJson.Text(map)).OfType<string>()]
            : [];
        set => Set(RecentMapsKey, JsonSerializer.SerializeToElement(value));
    }

    /// <summary>A value; null when there is none by that key.</summary>
    public JsonElement? Get(string key) => _values.TryGetValue(key, out var value) ? value : null;

    /// <summary>Keeps a value.</summary>
    public void Set(string key, JsonElement value) => _values[key] = value;

    /// <summary>Keeps a value within another one, and leaves the rest of that one as it is.</summary>
    /// <param name="key">The key of the outermost value.</param>
    /// <param name="within">The keys from there on; none for the value itself. What is no object on the way becomes one.</param>
    /// <param name="change">Gives the new value for the one that is there; null for none.</param>
    public void Change(string key, string[] within, Func<JsonElement?, JsonElement> change) =>
        Set(key, Changed(Get(key), within, change));

    /// <summary>A list of texts with one of them taken out, and another in its place or, where there is none, at its end.</summary>
    /// <param name="list">The list; anything else is an empty one.</param>
    /// <param name="remove">The text to take out; null for none.</param>
    /// <param name="add">The text to put in, unless the list has it; null for none.</param>
    public static JsonElement Listed(JsonElement? list, string? remove, string? add)
    {
        List<JsonElement> items = list is { ValueKind: JsonValueKind.Array } known ? [.. known.EnumerateArray()] : [];
        int PlaceOf(string text) => items.FindIndex(item => LenientJson.Text(item) == text);
        var place = remove == null ? -1 : PlaceOf(remove);
        if (place >= 0)
        {
            items.RemoveAt(place);
        }

        if (add != null && PlaceOf(add) < 0)
        {
            items.Insert(place >= 0 ? place : items.Count, JsonSerializer.SerializeToElement(add));
        }

        return JsonSerializer.SerializeToElement(items);
    }

    /// <summary>The text of the file.</summary>
    public override string ToString()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, Indented))
        {
            writer.WriteStartObject();
            foreach (var (key, value) in _values)
            {
                writer.WritePropertyName(key);
                value.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    private static JsonElement Changed(
        JsonElement? value, string[] within, Func<JsonElement?, JsonElement> change)
    {
        if (within is not [var key, .. var rest])
        {
            return change(value);
        }

        var values = ValuesIn(value);
        values[key] = Changed(values.TryGetValue(key, out var inner) ? inner : null, rest, change);
        return JsonSerializer.SerializeToElement(values);
    }

    // Of a key that is written twice the last one counts.
    private static OrderedDictionary<string, JsonElement> ValuesIn(JsonElement? value)
    {
        var values = new OrderedDictionary<string, JsonElement>();
        if (value is { ValueKind: JsonValueKind.Object } known)
        {
            foreach (var each in known.EnumerateObject())
            {
                values[each.Name] = each.Value;
            }
        }

        return values;
    }
}
