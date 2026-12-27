using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>The files of one save, while the map's parts put theirs in it, one part after another.</summary>
public sealed class SaveFiles
{
    private readonly MapFiles _files;
    private readonly Dictionary<string, FileRead> _before = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FileChange> _changes = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _order = [];
    private readonly List<string> _notes = [];
    private readonly Dictionary<string, byte[]> _outside = new(StringComparer.OrdinalIgnoreCase);

    internal SaveFiles(MapFiles files) => _files = files;

    /// <summary>
    /// The files that differ from the map's, in the order they are written. Those that go come last: what a folder's save that
    /// fails part way has not written yet can be made from them.
    /// </summary>
    internal IReadOnlyList<FileChange> Changes => [.. _order.Select(name => _changes[name]).OrderBy(change => change.Bytes == null)];

    /// <summary>The files outside the map, by their paths.</summary>
    internal IReadOnlyDictionary<string, byte[]> Outside => _outside;

    /// <summary>What the parts want the user to know.</summary>
    internal IReadOnlyList<string> Notes => _notes;

    /// <summary>
    /// A file as it was before the save: as the map's parts read it, or on disk for one no part holds. Null for none.
    /// </summary>
    public byte[]? Before(string name) => BeforeOf(name).Bytes;

    /// <summary>A file as the save leaves it so far: as a part put it, else as it was before. Null for none.</summary>
    public byte[]? Read(string name) => _changes.TryGetValue(name, out var change) ? change.Bytes : Before(name);

    /// <summary>The names of the files that the parts have put so far, other than the map's.</summary>
    public IReadOnlyList<string> Written => _order;

    /// <summary>Whether a part put a file other than the map's.</summary>
    public bool Changed(string name) => _changes.ContainsKey(name);

    /// <summary>Puts a file into the save; one equal to the map's is not written.</summary>
    public void Put(string name, byte[] bytes) => Change(name, bytes);

    /// <summary>Has the save take a file from the map: an imported one only, which the user took out or moved.</summary>
    public void Remove(string name) => Change(name, null);

    /// <summary>Reads files that the save is about to ask for, all at once: an archive is opened for each otherwise.</summary>
    public void ReadAhead(IEnumerable<string> names)
    {
        foreach (var (name, file) in _files.NowAll([.. names.Where(name => !_before.ContainsKey(name)).Distinct(StringComparer.OrdinalIgnoreCase)]))
        {
            _before[name] = file;
        }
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

    /// <summary>
    /// Puts a file outside the map into the save, which <see cref="OutsideFiles.Read"/> gave. A copy of the map does without it.
    /// </summary>
    public void PutOutside(string path, byte[] bytes) => _outside[path] = bytes;

    /// <summary>Tells the user something about a save that works.</summary>
    public void Note(string text) => _notes.Add(text);

    private void Change(string name, byte[]? bytes)
    {
        var before = BeforeOf(name);
        if (FileBytes.Same(before.Bytes, bytes))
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

    private FileRead BeforeOf(string name)
    {
        if (!_before.TryGetValue(name, out var file))
        {
            _before[name] = file = _files.Now(name);
        }

        return file;
    }
}
