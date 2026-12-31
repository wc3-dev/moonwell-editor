using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>
/// The map's strings file (<c>war3map.wts</c>), whose entries any of the map's texts can name as <c>TRIGSTR_n</c>. An entry
/// is changed or left, and none is ever taken out; new ones come only from the map's settings, for texts that the game
/// looks for there (<see cref="Add"/>).
/// </summary>
public sealed partial class MapStrings : IMapPart
{
    private WtsFile? _file;
    private byte[]? _saved;

    internal MapStrings(OpenMap map)
    {
        var isRead = map.TryRead(WtsFile.FileName, out _saved);
        _file = _saved == null ? null : WtsFile.Read(_saved);
        if ((isRead ? map.Store.WriteProblem(WtsFile.FileName) : Texts.Get("map.damagedFile", ("name", WtsFile.FileName))) is { } problem)
        {
            ReadOnly = true;
            Problems = [Texts.Get("map.stringsReadOnly", ("problem", problem))];
        }
    }

    /// <inheritdoc/>
    public string Name => "strings";

    /// <inheritdoc/>
    public IReadOnlyList<string> Problems { get; } = [];

    /// <summary>True when the file cannot be written (see <see cref="IMapStore.WriteProblem"/>), or is damaged and cannot be read.</summary>
    public bool ReadOnly { get; }

    /// <summary>An entry's text; null when the file has no such entry.</summary>
    public string? Get(int number) => _file?.Get(number);

    /// <summary>The numbers of the entries that a file of the map names, each as often as it does.</summary>
    public static IEnumerable<int> EntriesIn(byte[] file) =>
        Entry().Matches(Encoding.Latin1.GetString(file)).Select(match => WtsFile.TriggerString(match.Value)).OfType<int>();

    /// <summary>A text as the map shows it: a <c>TRIGSTR_n</c> as its entry has it, any other as it is.</summary>
    public string Shown(string text) =>
        WtsFile.TriggerString(text) is { } number && Get(number) is { } shown ? shown : text;

    /// <summary>
    /// Changes an entry's text as a step of <paramref name="edit"/>. False, and nothing is changed, when there is no such
    /// entry, the file is read only, or it cannot hold the text (a line that is only <c>}</c>).
    /// </summary>
    public bool Set(Edit edit, int number, string text)
    {
        if (_file == null || ReadOnly)
        {
            return false;
        }

        var held = _file.Held(number);
        if (!_file.Set(number, text))
        {
            return false;
        }

        edit.Did(() => _file.Set(number, text), () => _file.Restore(number, held));
        edit.Touch(this);
        return true;
    }

    /// <summary>
    /// Adds an entry as a step of <paramref name="edit"/>, also to a map without the file, and gives the text that names it; null, and
    /// nothing is changed, when the file is read only or cannot hold the text.
    /// </summary>
    public string? Add(Edit edit, string text)
    {
        var file = ReadOnly ? null : _file ?? WtsFile.New();
        if (file?.Add(text) is not { } number)
        {
            return null;
        }

        _file = file;
        edit.Did(() => file.Restore(number, [.. text.Replace("\r\n", "\n").Split('\n')]), () => file.Remove(number));
        edit.Touch(this);
        return $"TRIGSTR_{number:000}";
    }

    /// <summary>1 when the file differs from the map's, however many entries do; else 0.</summary>
    public int Changes() => FileBytes.Same(Bytes(), _saved) ? 0 : 1;

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        if (!ReadOnly && Bytes() is { } bytes)
        {
            save.Put(WtsFile.FileName, bytes);
        }
    }

    /// <inheritdoc/>
    public void Saved() => _saved = Bytes();

    /// <summary>The file's bytes as it is now; null when the map has none.</summary>
    internal byte[]? Bytes() => _saved == null && _file?.IsNew != false ? null : _file?.ToBytes();

    [GeneratedRegex("TRIGSTR_[0-9]+")]
    private static partial Regex Entry();
}
