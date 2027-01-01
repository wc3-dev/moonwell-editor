using MoonwellEditor.Files;

namespace MoonwellEditor.Objects;

/// <summary>
/// One kind's object files as the map has them: the main (<c>war3map.w3u</c>) and the skin file
/// (<c>war3mapSkin.w3u</c>), either of which may be missing.
/// </summary>
/// <param name="kind">The kind.</param>
/// <param name="main">The main file; null when the map has none or War3Net cannot read it.</param>
/// <param name="skin">The skin file, likewise.</param>
/// <param name="problem">
/// Why the kind is read only, null when it is not: a file War3Net cannot read, or read but cannot write back exactly (which
/// is kept for showing), or one the map's store cannot write.
/// </param>
internal sealed class KindFiles(ObjectKind kind, ObjectFile? main, ObjectFile? skin, string? problem)
{
    /// <summary>Why the kind is read only, or null.</summary>
    public string? Problem { get; } = problem;

    /// <summary>The main file and the skin file, those there are.</summary>
    public IEnumerable<ObjectFile> Files => new[] { main, skin }.OfType<ObjectFile>();

    /// <summary>The name of a kind's main or skin file.</summary>
    public static string NameOf(ObjectKind kind, bool skin) => skin ? Kinds.SkinName(kind) : Kinds.MainName(kind);

    /// <summary>The main or the skin file; null when there is none.</summary>
    public ObjectFile? File(bool ofSkin) => ofSkin ? skin : main;

    /// <summary>Puts a file where the map had none, or takes it away again.</summary>
    public void SetFile(bool ofSkin, ObjectFile? file)
    {
        if (ofSkin)
        {
            skin = file;
        }
        else
        {
            main = file;
        }
    }

    /// <summary>
    /// The map's records of the object with this id: its custom object when it has one, else its changes to the standard
    /// object of that id; null when it has neither.
    /// </summary>
    public MapObject? Find(string id)
    {
        var inMain = main?.Custom.FirstOrDefault(entry => entry.Id == id);
        var inSkin = skin?.Custom.FirstOrDefault(entry => entry.Id == id);
        if (inMain != null || inSkin != null)
        {
            return new MapObject(id, (inMain ?? inSkin)!.BaseId, true, inMain, inSkin);
        }

        return OriginalOf(id);
    }

    /// <summary>The map's changes to the standard object with this id, also where a custom object has the id too; null for none.</summary>
    public MapObject? OriginalOf(string id)
    {
        var inMain = main?.Original.FirstOrDefault(entry => entry.BaseId == id);
        var inSkin = skin?.Original.FirstOrDefault(entry => entry.BaseId == id);
        return inMain != null || inSkin != null ? new MapObject(id, id, false, inMain, inSkin) : null;
    }

    /// <summary>The custom objects: the main file's in its order, then those only the skin file has.</summary>
    public IReadOnlyList<MapObject> Customs() => Merged(file => file.Custom, entry => entry.Id, true);

    /// <summary>The map's changes to standard objects.</summary>
    public IReadOnlyList<MapObject> Originals() => Merged(file => file.Original, entry => entry.BaseId, false);

    /// <summary>
    /// Why an object of this kind cannot be edited: the kind's problem, or a record of the object in a version 3 file whose
    /// set count is not 1 (what more sets would mean is not known). Null when it can be edited.
    /// </summary>
    public string? ReadOnly(MapObject? found)
    {
        if (Problem != null || found == null)
        {
            return Problem;
        }

        foreach (var ofSkin in new[] { false, true })
        {
            if (File(ofSkin) is { Version: >= 3 } && found.Entry(ofSkin) is { SetCount: not 1 } entry)
            {
                return Texts.Get(
                    "map.setCount", ("id", found.Id), ("file", NameOf(kind, ofSkin)), ("count", entry.SetCount));
            }
        }

        return null;
    }

    // Each object once, with its entries in both files; the first entry of an id in a file counts, as Find takes it.
    private List<MapObject> Merged(
        Func<ObjectFile, IReadOnlyList<ObjectEntry>> entries, Func<ObjectEntry, string> idOf, bool custom)
    {
        var objects = new OrderedDictionary<string, MapObject>(StringComparer.Ordinal);
        foreach (var entry in main == null ? [] : entries(main))
        {
            objects.TryAdd(idOf(entry), new MapObject(idOf(entry), entry.BaseId, custom, entry, null));
        }

        foreach (var entry in skin == null ? [] : entries(skin))
        {
            var id = idOf(entry);
            if (!objects.TryGetValue(id, out var found))
            {
                objects[id] = new MapObject(id, entry.BaseId, custom, null, entry);
            }
            else if (found.Skin == null)
            {
                objects[id] = found with { Skin = entry };
            }
        }

        return [.. objects.Values];
    }
}

/// <summary>The map's records of one object: its entry in the main file and in the skin file (either may be missing).</summary>
/// <param name="Id">The object's id.</param>
/// <param name="BaseId">The standard object it is based on (its own id for changes to a standard object).</param>
/// <param name="Custom">True for a custom object, false for changes to a standard object.</param>
/// <param name="Main">The entry in the main file, or null.</param>
/// <param name="Skin">The entry in the skin file, or null.</param>
internal sealed record MapObject(string Id, string BaseId, bool Custom, ObjectEntry? Main, ObjectEntry? Skin)
{
    /// <summary>True when either entry has a modification.</summary>
    public bool HasMods => (Main?.Mods.Count ?? 0) + (Skin?.Mods.Count ?? 0) > 0;

    private Dictionary<(bool OfSkin, string Field, int Level), FieldMod>? Mods { get; init; }

    /// <summary>The entry in the main or the skin file, or null.</summary>
    public ObjectEntry? Entry(bool ofSkin) => ofSkin ? Skin : Main;

    /// <summary>The modification of a field at a level in the main or the skin file; null when there is none.</summary>
    public FieldMod? Find(bool ofSkin, string field, int level) =>
        Mods == null ? Entry(ofSkin)?.Last(field, level) : Mods.GetValueOrDefault((ofSkin, field, level));

    /// <summary>
    /// The same with its modifications put in order as they are now, for whoever looks up many of them: an entry goes through all it
    /// has for each. It is not for one that is edited.
    /// </summary>
    public MapObject Indexed()
    {
        var mods = new Dictionary<(bool OfSkin, string Field, int Level), FieldMod>();
        foreach (var ofSkin in new[] { false, true })
        {
            foreach (var mod in Entry(ofSkin)?.Mods ?? [])
            {
                mods[(ofSkin, mod.FieldId(), mod.Level)] = mod;
            }
        }

        return this with { Mods = mods };
    }
}

/// <summary>What an object's entry in a file holds.</summary>
internal static class Entries
{
    /// <summary>
    /// The id of the field that a modification is of, as the game's data has it: Curse's chance to miss is <c>Crs</c>, and a file has
    /// that with a zero behind it, as its ids are of four letters.
    /// </summary>
    public static string FieldId(this FieldMod mod) => mod.Field.TrimEnd('\0');

    /// <summary>
    /// The modification of a field at a level that counts, or null when there is none. Of several it is the last: World Editor keeps
    /// that one's value alone.
    /// </summary>
    public static FieldMod? Last(this ObjectEntry entry, string field, int level) =>
        entry.Mods.LastOrDefault(mod => mod.Level == level && mod.FieldId() == field);
}
