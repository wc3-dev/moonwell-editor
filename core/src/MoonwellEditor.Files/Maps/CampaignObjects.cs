using System.Text;
using System.Text.RegularExpressions;

namespace MoonwellEditor.Files;

/// <summary>
/// The objects of a campaign, which all its maps have. A map's own object files say only what is other in it: World Editor and the game
/// lay them over the campaign's, field by field. Here a map's are joined with these, and taken apart again for a save.
/// </summary>
public sealed partial class CampaignObjects
{
    private static readonly bool[] MainAndSkin = [false, true];

    private readonly Dictionary<(ObjectKind Kind, bool Skin), byte[]> _bytes = [];
    private readonly Dictionary<(ObjectKind Kind, bool Skin), ObjectFile> _files = [];

    // The files of each kind that were joined last, as they are on disk and as they were given.
    private readonly Dictionary<ObjectKind, (byte[]?[] Raw, byte[]?[] Joined)> _joined = [];

    private readonly WtsFile? _strings;

    private CampaignObjects(WtsFile? strings) => _strings = strings;

    /// <summary>Reads the objects of a campaign. What cannot be read of them, its maps go without.</summary>
    /// <param name="campaign">The campaign, by a map's names for its files.</param>
    public static CampaignObjects Read(IMapStore campaign)
    {
        var strings = MissingFiles.OrNull(() => campaign.Read(WtsFile.FileName)) is { } wts ? WtsFile.Read(wts) : null;
        var objects = new CampaignObjects(strings);
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            foreach (var skin in MainAndSkin)
            {
                if (Parsed(kind, MissingFiles.OrNull(() => campaign.Read(NameOf(kind, skin)))) is not { } file)
                {
                    continue;
                }

                // Its texts are in its own strings, which have other numbers than a map's.
                foreach (var mod in file.Original.Concat(file.Custom).SelectMany(entry => entry.Mods))
                {
                    if (mod.Value is FieldValue.Text text && WtsFile.TriggerString(text.Value) is { } number && strings?.Get(number) is { } shown)
                    {
                        mod.Value = new FieldValue.Text(shown);
                    }
                }

                objects._files[(kind, skin)] = file;
                objects._bytes[(kind, skin)] = file.ToBytes();
            }
        }

        return objects;
    }

    /// <summary>A text file of the campaign's with its texts written out, for a map, which has other strings.</summary>
    public byte[] WrittenOut(byte[] file) => Encoding.UTF8.GetBytes(Entry().Replace(
        Encoding.UTF8.GetString(file),
        match => WtsFile.TriggerString(match.Value) is { } number && _strings?.Get(number) is { } text ? text.ReplaceLineEndings("|n") : match.Value));

    /// <summary>The kind and the file, main or skin, that a name is of; null for any other file of a map.</summary>
    public static (ObjectKind Kind, bool Skin)? FileOf(string name)
    {
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            foreach (var skin in MainAndSkin)
            {
                if (name.Equals(NameOf(kind, skin), StringComparison.OrdinalIgnoreCase))
                {
                    return (kind, skin);
                }
            }
        }

        return null;
    }

    /// <summary>The main or the skin file of a kind, with its texts written out; null when the campaign has none.</summary>
    public ObjectFile? File(ObjectKind kind, bool skin) => _files.GetValueOrDefault((kind, skin));

    /// <summary>The value that the campaign gives a field of an object, custom or standard; null when it gives it none.</summary>
    /// <param name="kind">The object's kind.</param>
    /// <param name="id">Its id.</param>
    /// <param name="baseId">The standard object that it is made from, its own id for a standard one.</param>
    /// <param name="field">The field.</param>
    /// <param name="level">The level; 0 for a field without.</param>
    /// <param name="skin">Whether the field is one of the skin file, where a map from before there was one does not have it.</param>
    public FieldValue? Value(ObjectKind kind, string id, string baseId, string field, int level, bool skin) =>
        (Last(EntryOf(kind, skin, id, baseId), field, level) ?? Last(EntryOf(kind, !skin, id, baseId), field, level))?.Value;

    /// <summary>Whether these are the same as others, to the last value and text.</summary>
    public bool IsSame(CampaignObjects other) => _bytes.Count == other._bytes.Count
        && _bytes.All(file => other._bytes.TryGetValue(file.Key, out var bytes) && FileBytes.Same(file.Value, bytes));

    /// <summary>Whether the campaign has a custom object. One by the same id that is made from another standard object is not the same.</summary>
    public bool Has(ObjectKind kind, string id, string baseId) =>
        MainAndSkin.Any(skin => File(kind, skin)?.Custom.Any(entry => entry.Id == id && entry.BaseId == baseId) == true);

    /// <summary>A map's object file with the campaign's objects in it; null when neither has it.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="ofSkin">Whether it is the skin file.</param>
    /// <param name="read">Reads a file of the map.</param>
    public byte[]? Joined(ObjectKind kind, bool ofSkin, Func<string, byte[]?> read)
    {
        if (!MainAndSkin.Any(skin => _bytes.ContainsKey((kind, skin))))
        {
            return read(NameOf(kind, ofSkin));
        }

        byte[]?[] raw = [.. MainAndSkin.Select(skin => read(NameOf(kind, skin)))];
        if (!_joined.TryGetValue(kind, out var known) || !raw.Zip(known.Raw).All(pair => FileBytes.Same(pair.First, pair.Second)))
        {
            _joined[kind] = known = (raw, Join(kind, raw));
        }

        return known.Joined[ofSkin ? 1 : 0];
    }

    /// <summary>
    /// The object files of a save as the map in the campaign has them: without what is the campaign's. The other files stay as they are.
    /// </summary>
    /// <param name="files">The files of the save, with the campaign's objects in them.</param>
    /// <param name="read">Reads a file of the map as it is now.</param>
    public IReadOnlyList<(string Name, byte[]? Bytes)> Apart(IReadOnlyList<(string Name, byte[]? Bytes)> files, Func<string, byte[]?> read)
    {
        var apart = new List<(string Name, byte[]? Bytes)>();
        foreach (var (name, bytes) in files)
        {
            if (bytes == null || FileOf(name) is not var (kind, skin) || Parsed(kind, bytes) is not { } file)
            {
                apart.Add((name, bytes));
                continue;
            }

            TakeOut(kind, skin, file);
            if (file.Original.Count + file.Custom.Count > 0 || read(name) != null)
            {
                apart.Add((name, file.ToBytes()));
            }
        }

        return apart;
    }

    /// <summary>Keeps what was given to a save of the map, so that it reads the same afterwards, to the last byte.</summary>
    /// <param name="files">The files of the save, with the campaign's objects in them.</param>
    /// <param name="read">Reads a file of the map as it is after the save.</param>
    public void Keep(IReadOnlyList<(string Name, byte[]? Bytes)> files, Func<string, byte[]?> read)
    {
        foreach (var (name, bytes) in files)
        {
            if (FileOf(name) is not var (kind, skin) || !_joined.TryGetValue(kind, out var known))
            {
                continue;
            }

            var joined = known.Joined.ToArray();
            joined[skin ? 1 : 0] = bytes;
            _joined[kind] = ([.. MainAndSkin.Select(each => read(NameOf(kind, each)))], joined);
        }
    }

    [GeneratedRegex("TRIGSTR_[0-9]+")]
    private static partial Regex Entry();

    // A file has a field of three letters with a zero behind them, and the game's data does not. Of several the last one counts.
    private static FieldMod? Last(ObjectEntry? entry, string field, int level) =>
        entry?.Mods.LastOrDefault(mod => mod.Level == level && mod.Field.TrimEnd('\0') == field.TrimEnd('\0'));

    private static string NameOf(ObjectKind kind, bool skin) => skin ? Kinds.SkinName(kind) : Kinds.MainName(kind);

    private static ObjectFile? Parsed(ObjectKind kind, byte[]? bytes)
    {
        try
        {
            return bytes == null ? null : ObjectFile.ReadExact(kind, bytes, "");
        }
        catch (ObjectFileException)
        {
            return null;
        }
    }

    private static ObjectEntry? In(ObjectFile? file, bool custom, string id) => custom
        ? file?.Custom.FirstOrDefault(entry => entry.Id == id)
        : file?.Original.FirstOrDefault(entry => entry.BaseId == id);

    // None where the campaign's object by the id is made from another standard object: the map's is then its own.
    private ObjectEntry? EntryOf(ObjectKind kind, bool skin, string id, string baseId) =>
        (In(File(kind, skin), custom: true, id) ?? In(File(kind, skin), custom: false, id)) is { } entry && entry.BaseId == baseId ? entry : null;

    private byte[]?[] Join(ObjectKind kind, byte[]?[] raw)
    {
        ObjectFile?[] own = [.. raw.Select(bytes => Parsed(kind, bytes))];
        if (raw.Zip(own).Any(pair => pair.First != null && pair.Second == null))
        {
            // One that cannot be read stays as it is, and says so to whoever reads it.
            return raw;
        }

        ObjectFile[] joined = [.. MainAndSkin.Select(skin => Parsed(kind, _bytes.GetValueOrDefault((kind, skin))) ?? ObjectFile.Empty(kind))];
        foreach (var entry in own.OfType<ObjectFile>().SelectMany(file => file.Custom))
        {
            foreach (var file in joined)
            {
                if (In(file, custom: true, entry.Id) is { } there && there.BaseId != entry.BaseId)
                {
                    // Another object by the same id is the map's alone, with nothing of the campaign's in either file.
                    file.Remove(there);
                }
            }
        }

        foreach (var skin in MainAndSkin)
        {
            var (into, other) = skin ? (joined[1], joined[0]) : (joined[0], joined[1]);
            var beside = own[skin ? 0 : 1];
            foreach (var entry in own[skin ? 1 : 0] is { } file ? file.Original.Concat(file.Custom) : [])
            {
                var custom = entry.Id.Length > 0;
                var id = custom ? entry.Id : entry.BaseId;
                var record = In(into, custom, id) ?? (custom ? into.AddCustom(entry.BaseId, id) : into.AddOriginal(id));
                foreach (var mod in entry.Mods)
                {
                    record.Set(mod.Field, mod.Level, mod.Pointer, mod.Value);

                    // The campaign can have the field in the other file, as one from before there was a skin file has.
                    if (In(other, custom, id) is { } theirs && theirs.Find(mod.Field, mod.Level) is { } hidden
                        && In(beside, custom, id)?.Find(mod.Field, mod.Level) == null)
                    {
                        theirs.Remove(hidden);
                    }
                }
            }
        }

        return
        [
            .. MainAndSkin.Select(skin => raw[skin ? 1 : 0] == null && !_bytes.ContainsKey((kind, skin)) ? null : joined[skin ? 1 : 0].ToBytes()),
        ];
    }

    private void TakeOut(ObjectKind kind, bool skin, ObjectFile file)
    {
        foreach (var entry in file.Original.Concat(file.Custom).ToList())
        {
            var custom = entry.Id.Length > 0;
            var id = custom ? entry.Id : entry.BaseId;
            if (EntryOf(kind, skin, id, entry.BaseId) == null && EntryOf(kind, !skin, id, entry.BaseId) == null)
            {
                continue;
            }

            foreach (var mod in entry.Mods.Where(mod => Equals(Value(kind, id, entry.BaseId, mod.Field, mod.Level, skin), mod.Value)).ToList())
            {
                entry.Remove(mod);
            }

            if (entry.Mods.Count == 0)
            {
                file.Remove(entry);
            }
        }
    }
}
