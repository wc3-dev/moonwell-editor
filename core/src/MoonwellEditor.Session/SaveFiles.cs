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
    /// The files that differ from the map's, in the order they are written. Those that go come last: what a folder's save that broke
    /// off part way has not written yet can be made from them. Only one that stands where the next file has to be goes before that.
    /// </summary>
    internal IReadOnlyList<FileChange> Changes
    {
        get
        {
            var changes = _order.Select(name => _changes[name]).ToList();
            var gone = changes.Where(change => change.Bytes == null).ToList();
            var ordered = new List<FileChange>();
            foreach (var change in changes.Where(change => change.Bytes != null))
            {
                var before = gone.Where(other => IsBelow(change.Name, other.Name) || IsBelow(other.Name, change.Name)).ToList();
                ordered.AddRange([.. before, change]);
                gone.RemoveAll(before.Contains);
            }

            return [.. ordered, .. gone];
        }
    }

    /// <summary>
    /// Whether the map is a folder and goes into an archive, from which World Editor's save drops what its list of imports does not have.
    /// </summary>
    public bool Packs { get; init; }

    /// <summary>Whether it is written elsewhere, for a copy of the map: the map stays as it is, whatever becomes of the copy.</summary>
    public bool Copies { get; init; }

    /// <summary>Whether the mark of a melee map in its info is settled (<see cref="OpenMap.Mark"/>).</summary>
    internal bool IsMarked { get; set; }

    /// <summary>The files outside the map, by their paths.</summary>
    internal IReadOnlyDictionary<string, byte[]> Outside => _outside;

    /// <summary>What the parts want the user to know.</summary>
    internal IReadOnlyList<string> Notes => _notes;

    /// <summary>
    /// A file as it was before the save: as the map's parts read it, or on disk for one no part holds. Null for none, and for a
    /// damaged one (<see cref="IsDamaged"/>).
    /// </summary>
    public byte[]? Before(string name) => BeforeOf(name).Bytes;

    /// <summary>Whether the map has a file, but one that is damaged: there are no bytes of it before the save.</summary>
    public bool IsDamaged(string name) => BeforeOf(name).Damaged;

    /// <summary>A file as the save leaves it so far: as a part put it, else as it was before (<see cref="Before"/>). Null for none.</summary>
    public byte[]? Read(string name) => _changes.TryGetValue(name, out var change) ? change.Bytes : Before(name);

    /// <summary>The names of the files that the parts have put so far, other than the map's.</summary>
    public IReadOnlyList<string> Written => _order;

    /// <summary>The names of the files that the map has on disk now.</summary>
    /// <exception cref="Bridge.RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public IEnumerable<string> NamesOnDisk() => _files.Names();

    /// <summary>Whether a part put a file other than the map's.</summary>
    public bool Changed(string name) => _changes.ContainsKey(name);

    /// <summary>Puts a file into the save; one equal to the map's is not written.</summary>
    public void Put(string name, byte[] bytes) => Change(name, bytes);

    /// <summary>
    /// Has the save take a file from the map. That is only an imported one that the user took out or moved, a light's model that an earlier
    /// save brought and an undo took back, a text file with settings that has none left, or the script in the other language.
    /// </summary>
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
    /// Puts a file that is made from others into the save, to be written before all that are in it so far. A folder's files take their
    /// places one by one: when that breaks off, as when the computer goes out, the next save still finds the others changed, and makes
    /// this one again.
    /// </summary>
    public void PutAhead(string name, byte[] bytes)
    {
        Put(name, bytes);
        if (OrderIndex(name) is >= 0 and var index)
        {
            var existing = _order[index];
            _order.RemoveAt(index);
            _order.Insert(0, existing);
        }
    }

    /// <summary>
    /// Puts a file outside the map into the save, which <see cref="OutsideFiles.Read"/> gave. A copy of the map does without it.
    /// </summary>
    public void PutOutside(string path, byte[] bytes) => _outside[path] = bytes;

    /// <summary>Tells the user something about a save that works.</summary>
    public void Note(string text) => _notes.Add(text);

    // On disk a folder cannot have the name of a file.
    private static bool IsBelow(string name, string folder) =>
        name.Length > folder.Length && name[folder.Length] == '\\' && name.StartsWith(folder, StringComparison.OrdinalIgnoreCase);

    private int OrderIndex(string name) =>
        _order.FindIndex(existing => existing.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void Change(string name, byte[]? bytes)
    {
        var before = BeforeOf(name);
        if (!before.Damaged && FileBytes.Same(before.Bytes, bytes))
        {
            _changes.Remove(name);
            if (OrderIndex(name) is >= 0 and var index)
            {
                _order.RemoveAt(index);
            }

            return;
        }

        var existing = OrderIndex(name);
        if (existing < 0)
        {
            _order.Add(name);
        }
        else
        {
            name = _order[existing];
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
