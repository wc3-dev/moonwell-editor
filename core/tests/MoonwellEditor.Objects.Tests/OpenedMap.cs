namespace MoonwellEditor.Objects.Tests;

/// <summary>An open map with its objects and strings, as the tests of objects drive it.</summary>
internal sealed class OpenedMap
{
    private readonly Func<ObjectKind, byte[], string, ObjectFile> _read;
    private readonly GameData _game;

    private OpenedMap(IMapStore store, GameData game, Func<ObjectKind, byte[], string, ObjectFile> read)
    {
        _game = game;
        _read = read;
        Map = new OpenMap(store, map => [new ObjectsPart(map, game, read), map.Strings]);
    }

    public OpenMap Map { get; }

    public ObjectsPart Objects => Map.Part<ObjectsPart>();

    public MapStrings Strings => Map.Strings;

    public IReadOnlyList<string> Problems => Map.Problems;

    public bool Dirty => Map.State().Dirty;

    /// <summary>Opens a map with the data of the install on this computer, or with <paramref name="game"/>.</summary>
    public static OpenedMap Open(string path, GameData? game = null) =>
        new(MapStore.Open(path), game ?? TestGame.Install, (kind, bytes, name) => ObjectFile.ReadExact(kind, bytes, name));

    /// <summary>
    /// Opens a map as if War3Net could not write its <c>war3map.w3a</c> back exactly (War3Net writes every known file back
    /// exactly, so the tests stand in such a file): what it writes back lacks the last 4 bytes.
    /// </summary>
    public static OpenedMap OpenLossy(string path) =>
        new(MapStore.Open(path), TestGame.Install, (kind, bytes, name) => name == "war3map.w3a"
            ? ObjectFile.ReadExact(kind, bytes, name, read => read.ToBytes()[..^4])
            : ObjectFile.ReadExact(kind, bytes, name));

    /// <summary>The map read again from the disk.</summary>
    public OpenedMap Reopened() => new(Map.Store, _game, _read);

    public IReadOnlyList<TreeEntry> Tree(ObjectKind kind) => Objects.Tree(kind);

    public ObjectView Object(ObjectKind kind, string id) => Objects.Object(kind, id);

    /// <summary>An object's field at a level (0 for a field without levels).</summary>
    public FieldView Field(ObjectKind kind, string id, string field, int level = 0) => Object(kind, id).Field(field, level);

    public void Set(ObjectKind kind, string id, string field, int level, string? value) =>
        Objects.Set(kind, id, [new NewValue(field, level, value)]);

    /// <summary>Sets several fields of an object as one edit.</summary>
    public void SetAll(ObjectKind kind, string id, params NewValue[] values) => Objects.Set(kind, id, values);

    public ObjectFile? FileOf(ObjectKind kind, bool skin) => Objects.FileOf(kind, skin);

    public bool Undo() => Map.Undo();

    public bool Redo() => Map.Redo();

    public SaveReport Save() => Map.Save();

    /// <summary>What every kind's files and the strings file hold, to compare two states.</summary>
    public List<string> Snapshot()
    {
        var lines = new List<string>();
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            foreach (var skin in new[] { false, true })
            {
                var bytes = FileOf(kind, skin)?.ToBytes();
                lines.Add($"{kind} {skin}: {(bytes == null ? "none" : Convert.ToHexString(bytes))}");
            }
        }

        lines.Add("strings: " + string.Join("|", Enumerable.Range(0, 100).Select(number => Strings.Get(number))));
        return lines;
    }
}

internal static class ViewExtensions
{
    /// <summary>The one field of that id and level.</summary>
    public static FieldView Field(this ObjectView view, string field, int level = 0) =>
        Assert.Single(view.Fields, candidate => candidate.Id == field && candidate.Level == level);
}
