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

    private readonly OrderedDictionary<string, JsonElement> _values = [];

    /// <summary>What a file has; nothing for null.</summary>
    public EditorState(JsonElement? file)
    {
        if (file is { } known)
        {
            foreach (var each in known.EnumerateObject())
            {
                _values[each.Name] = each.Value;
            }
        }
    }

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
}
