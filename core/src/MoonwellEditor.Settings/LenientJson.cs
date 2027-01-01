using System.Text.Json;
using System.Text.RegularExpressions;

namespace MoonwellEditor.Settings;

/// <summary>
/// Reads JSON that a person edits: comments and trailing commas are allowed, as VS Code reads its own files. Of a key written twice the
/// last one counts, as it does for the page.
/// </summary>
internal static partial class LenientJson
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
            using var document = JsonDocument.Parse(Readable(json), Options);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // JSON can have half a letter (of a pair of surrogates), at which the reader throws only once it is asked for the text. And it takes
    // the two line ends that only Unicode has for a mistake in a comment, which the page does not.
    private static string Readable(string json) =>
        Escape().Replace(json, escape => escape.Groups["half"].Success ? @"\ufffd" : escape.Value)
            .Replace("\u2028", @"\u2028").Replace("\u2029", @"\u2029");

    // A whole pair, half of one, or any other escape: what stands behind a backslash that is a letter of the text itself is none.
    [GeneratedRegex(@"\\ud[89ab][0-9a-f]{2}\\ud[c-f][0-9a-f]{2}|(?<half>\\ud[89a-f][0-9a-f]{2})|\\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Escape();
}
