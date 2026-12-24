namespace MoonwellEditor.Session;

/// <summary>The files of one save, while the map's parts put theirs in it, one part after another.</summary>
public sealed class SaveFiles
{
    private readonly MapFiles _files;
    private readonly Dictionary<string, FileRead> _before = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FileChange> _changes = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _order = [];
    private readonly List<string> _notes = [];

    internal SaveFiles(MapFiles files) => _files = files;

    /// <summary>The files that differ from the map's, in the order they are written.</summary>
    internal IReadOnlyList<FileChange> Changes => [.. _order.Select(name => _changes[name])];

    /// <summary>What the parts want the user to know.</summary>
    internal string Notes => string.Join(" ", _notes);

    /// <summary>
    /// A file as it was before the save: as the map's parts read it, or on disk for one no part holds. Null for none.
    /// </summary>
    public byte[]? Before(string name) => BeforeOf(name).Bytes;

    /// <summary>A file as the save leaves it so far: as a part put it, else as it was before. Null for none.</summary>
    public byte[]? Read(string name) => _changes.TryGetValue(name, out var change) ? change.Bytes : Before(name);

    /// <summary>Whether a part put a file other than the map's.</summary>
    public bool Changed(string name) => _changes.ContainsKey(name);

    /// <summary>Puts a file into the save; one equal to the map's is not written. The map's own is never deleted.</summary>
    public void Put(string name, byte[] bytes)
    {
        var before = BeforeOf(name);
        if (MapFiles.Same(before.Bytes, bytes))
        {
            _changes.Remove(name);
            _order.Remove(name);
            return;
        }

        if (!_changes.ContainsKey(name))
        {
            _order.Add(name);
        }

        _changes[name] = new FileChange(name, before, bytes);
    }

    /// <summary>
    /// Puts a file that is made from others into the save, to be written before all that are in it so far. A folder's files are
    /// written one by one: when one fails, the next save still finds the others changed, and makes this one again.
    /// </summary>
    public void PutAhead(string name, byte[] bytes)
    {
        Put(name, bytes);
        if (_order.Remove(name))
        {
            _order.Insert(0, name);
        }
    }

    /// <summary>Tells the user something about a save that works.</summary>
    public void Note(string text) => _notes.Add(text);

    private FileRead BeforeOf(string name)
    {
        if (!_before.TryGetValue(name, out var file))
        {
            _before[name] = file = _files.Now(name);
        }

        return file;
    }
}
