using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using MoonwellEditor.Files;
using War3Net.Build.Import;

namespace MoonwellEditor.Triggers;

/// <summary>Where a card is on its category's grid, in the versions of the editor that show one.</summary>
/// <param name="X">Its left edge, in the grid's units.</param>
/// <param name="Y">Its top edge.</param>
/// <param name="Folded">Whether it shows only its title bar.</param>
internal sealed record CardPlace(int X, int Y, bool Folded);

/// <summary>
/// The file with the cards' places, and with what the script has when that is behind the triggers (<see cref="KeptTriggers"/>).
/// A map's trigger files have no room for those, so they are in a file of the editor's own, which the map lists among its
/// imports. Nothing else depends on it. This version has no grid: it keeps the places for those that do, and lets go of one when its
/// item is deleted or goes to another category.
/// </summary>
/// <remarks>
/// Its form is public: other versions of the editor read and write it. Keys are added, never renamed or taken away.
/// </remarks>
internal static class CardLayout
{
    /// <summary>The file's name in the map.</summary>
    public const string FileName = "war3map.triggerlayout.json";

    // An import at a path of its own in the archive, not under war3mapImported: 13, as Blizzard's maps have it.
    private const ImportedFileFlags OwnPath = ImportedFileFlags.UNK1 | ImportedFileFlags.UNK4 | ImportedFileFlags.UNK8;

    /// <summary>The places by the items' ids; none for a file that cannot be read.</summary>
    public static ImmutableDictionary<int, CardPlace> Read(byte[]? bytes) =>
        Read(bytes, "cards", PlacesIn) ?? ImmutableDictionary<int, CardPlace>.Empty;

    /// <summary>The triggers the script had when the file was written; null when it had the map's.</summary>
    public static KeptTriggers? Kept(byte[]? bytes) => Read(bytes, "kept", KeptIn);

    /// <summary>Whether what a file has can be read. Of one that has nothing in it nothing is lost.</summary>
    public static bool IsWhole(byte[] bytes)
    {
        try
        {
            using var file = JsonDocument.Parse(bytes.Length == 0 ? "{}"u8.ToArray() : bytes);
            if (file.RootElement.TryGetProperty("cards", out var cards))
            {
                PlacesIn(cards);
            }

            if (file.RootElement.TryGetProperty("kept", out var kept))
            {
                KeptIn(kept);
            }

            return true;
        }
        catch (Exception exception) when (IsOfForm(exception))
        {
            return false;
        }
    }

    /// <summary>The file for the places, and for the triggers the script has when they are not the map's.</summary>
    public static byte[] Write(ImmutableDictionary<int, CardPlace> places, KeptTriggers? kept = null)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", 1);
            writer.WriteStartObject("cards");
            foreach (var (id, place) in places.OrderBy(card => card.Key))
            {
                writer.WriteStartObject(id.ToString(CultureInfo.InvariantCulture));
                writer.WriteNumber("x", place.X);
                writer.WriteNumber("y", place.Y);
                writer.WriteBoolean("folded", place.Folded);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            if (kept != null)
            {
                writer.WriteStartObject("kept");
                writer.WriteString("script", kept.Script);
                writer.WriteString("code", kept.Code);
                writer.WriteStartArray("triggers");
                foreach (var name in kept.Names.Order(StringComparer.Ordinal))
                {
                    writer.WriteStringValue(name);
                }

                writer.WriteEndArray();
                if (kept.Functions.Count > 0)
                {
                    writer.WriteStartArray("functions");
                    foreach (var name in kept.Functions.Order(StringComparer.Ordinal))
                    {
                        writer.WriteStringValue(name);
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    /// <summary>
    /// The map's list of imports with the file in it, as World Editor's save drops a file no import names. Null when it is in it
    /// already, or when the list cannot be written: the map works without the places.
    /// </summary>
    public static byte[]? ImportsWith(byte[]? imports) => ImportList.With(imports, FileName, OwnPath);

    private static ImmutableDictionary<int, CardPlace> PlacesIn(JsonElement cards)
    {
        var places = ImmutableDictionary.CreateBuilder<int, CardPlace>();
        foreach (var card in cards.EnumerateObject())
        {
            if (int.TryParse(card.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            {
                places[id] = new CardPlace(
                    card.Value.GetProperty("x").GetInt32(),
                    card.Value.GetProperty("y").GetInt32(),
                    card.Value.GetProperty("folded").GetBoolean());
            }
        }

        return places.ToImmutable();
    }

    private static KeptTriggers KeptIn(JsonElement kept) => new(
        kept.GetProperty("triggers").EnumerateArray().Select(name => name.GetString()!).ToHashSet(StringComparer.Ordinal),
        kept.GetProperty("code").GetString(),
        kept.GetProperty("script").GetString()!)
    {
        Functions = kept.TryGetProperty("functions", out var functions) ? NamesIn(functions) : new HashSet<string>(),
    };

    // A list of names that the rest of the file can do without: none when it is something else.
    private static HashSet<string> NamesIn(JsonElement list) =>
        list.ValueKind == JsonValueKind.Array && list.EnumerateArray().All(name => name.ValueKind == JsonValueKind.String)
            ? list.EnumerateArray().Select(name => name.GetString()!).ToHashSet(StringComparer.Ordinal)
            : [];

    // Something of the file; null when it is not there or has another form.
    private static T? Read<T>(byte[]? bytes, string key, Func<JsonElement, T> read)
        where T : class
    {
        try
        {
            using var file = JsonDocument.Parse(bytes ?? "{}"u8.ToArray());
            return file.RootElement.TryGetProperty(key, out var value) ? read(value) : null;
        }
        catch (Exception exception) when (IsOfForm(exception))
        {
            return null;
        }
    }

    // Whether that is what a file with another form throws.
    private static bool IsOfForm(Exception exception) =>
        exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException;
}
