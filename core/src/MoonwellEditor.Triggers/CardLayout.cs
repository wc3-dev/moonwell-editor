using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using War3Net.Build.Extensions;
using War3Net.Build.Import;

namespace MoonwellEditor.Triggers;

/// <summary>Where a card is on its category's grid.</summary>
/// <param name="X">Its left edge, in the grid's units.</param>
/// <param name="Y">Its top edge.</param>
/// <param name="Folded">Whether it shows only its title bar.</param>
public sealed record CardPlace(int X, int Y, bool Folded);

/// <summary>
/// The file with the cards' places, and with what the script has when that is behind the triggers (<see cref="KeptTriggers"/>).
/// A map's trigger files have no room for those, so they are in a file of the editor's own, which the map lists among its
/// imports. Nothing else depends on it: a map without it has its cards laid out anew.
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
    public static ImmutableDictionary<int, CardPlace> Read(byte[]? bytes) => Read(bytes, "cards", cards =>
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
    }) ?? ImmutableDictionary<int, CardPlace>.Empty;

    /// <summary>The triggers the script had when the file was written; null when it had the map's.</summary>
    public static KeptTriggers? Kept(byte[]? bytes) => Read(bytes, "kept", kept => new KeptTriggers(
        kept.GetProperty("triggers").EnumerateArray().Select(name => name.GetString()!).ToHashSet(StringComparer.Ordinal),
        kept.GetProperty("code").GetString(),
        kept.GetProperty("script").GetString()!));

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
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    /// <summary>
    /// The map's list of imports (<c>war3map.imp</c>) with the file in it, as World Editor's save drops a file no import names.
    /// Null when it is in it already, or when the list cannot be read and written back to the same bytes: the map works without
    /// the places.
    /// </summary>
    public static byte[]? ImportsWith(byte[]? imports)
    {
        var files = imports == null ? new ImportedFiles(ImportedFilesFormatVersion.v1) : ReadImports(imports);
        if (files == null || files.Files.Exists(file => file.FullPath.Equals(FileName, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        files.Files.Add(new ImportedFile { Flags = OwnPath, FullPath = FileName });
        return Bytes(files);
    }

    // Something of the file; null when it is not there or has another form.
    private static T? Read<T>(byte[]? bytes, string key, Func<JsonElement, T> read)
        where T : class
    {
        try
        {
            using var file = JsonDocument.Parse(bytes ?? "{}"u8.ToArray());
            return file.RootElement.TryGetProperty(key, out var value) ? read(value) : null;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException
            or FormatException)
        {
            return null;
        }
    }

    private static ImportedFiles? ReadImports(byte[] bytes)
    {
        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            var files = reader.ReadImportedFiles();
            return Bytes(files).AsSpan().SequenceEqual(bytes) ? files : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static byte[] Bytes(ImportedFiles files)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(files);
        }

        return stream.ToArray();
    }
}
