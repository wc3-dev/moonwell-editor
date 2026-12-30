using System.Text.Json;

namespace MoonwellEditor.Settings;

/// <summary>
/// Reads JSON that a person edits: comments and trailing commas are allowed, as VS Code reads its own files. Of a key written twice the
/// last one counts, as it does for the page.
/// </summary>
internal static class LenientJson
{
    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// The JSON object in a text, empty for one with nothing in it but white space and comments; null for no text, or one with
    /// a mistake.
    /// </summary>
    public static JsonElement? ObjectIn(string? text) =>
        text != null && (Parsed(text) ?? Parsed(text + "\n{}")) is { ValueKind: JsonValueKind.Object } found ? found : null;

    /// <summary>A value of an object; null when it has none by that key, or is no object.</summary>
    public static JsonElement? Get(JsonElement from, string key) =>
        from.ValueKind == JsonValueKind.Object && from.TryGetProperty(key, out var value) ? value : null;

    /// <summary>A value that is a text; null for any other.</summary>
    public static string? Text(JsonElement? value) => value is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    private static JsonElement? Parsed(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, Options);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
