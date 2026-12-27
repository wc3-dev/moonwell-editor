using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;

namespace MoonwellEditor.Session;

/// <summary>
/// Files by the paths that the map's data name them by. Those do not always name one as it is called: a model is <c>.mdl</c> there and
/// <c>.mdx</c> in the map, a texture can have another extension or none, a sound any of those that sounds have, and either slash will do.
/// </summary>
/// <typeparam name="T">What is known of each file.</typeparam>
public sealed class FilePaths<T>
{
    private readonly Dictionary<string, T> _files = new(StringComparer.Ordinal);
    private readonly Func<string, bool> _isThere;

    /// <summary>What is known of the files, by their paths. Of two that a path can stand for, the first counts.</summary>
    /// <param name="files">The files.</param>
    /// <param name="isThere">
    /// Whether the map has another file by a path. A sound's path stands for the first that there is of <see cref="FilePaths.OfSound"/>.
    /// </param>
    public FilePaths(IEnumerable<KeyValuePair<string, T>> files, Func<string, bool>? isThere = null)
    {
        _isThere = isThere ?? (_ => false);
        foreach (var (path, file) in files)
        {
            _files.TryAdd(FilePaths.Key(path, null), file);
        }
    }

    /// <summary>How many files there are.</summary>
    public int Count => _files.Count;

    /// <summary>Finds the file that a path stands for.</summary>
    /// <param name="path">The path, as the data have it.</param>
    /// <param name="kind">
    /// What it names, where that is known; it tells what a path without an extension stands for. One that is a single word is no path then,
    /// as it can be any text.
    /// </param>
    /// <param name="file">What is known of it.</param>
    public bool TryFind(string path, AssetKind? kind, out T file)
    {
        // Few files are looked for in many texts, most of which name no file at all.
        file = default!;
        if (_files.Count == 0 || path.Length == 0)
        {
            return false;
        }

        return _files.TryGetValue(FilePaths.Key(path, kind), out file!)
            || (kind == null && Path.GetExtension(path).Length == 0 && path.AsSpan().ContainsAny('/', '\\')
                && (_files.TryGetValue(FilePaths.Key(path, AssetKind.Model), out file!)
                    || _files.TryGetValue(FilePaths.Key(path, AssetKind.Texture), out file!)))
            || TryFindSound(path, out file);
    }

    private bool TryFindSound(string path, out T file)
    {
        file = default!;
        if (!SoundFile.IsNamedSo(path))
        {
            return false;
        }

        foreach (var each in FilePaths.OfSound(FilePaths.Key(path, null)))
        {
            if (_files.TryGetValue(each, out file!))
            {
                return true;
            }

            if (_isThere(each))
            {
                return false;
            }
        }

        return false;
    }
}

/// <summary>What tells the files of a map apart by the paths that name them.</summary>
public static class FilePaths
{
    // No letter of a path.
    private const string Model = "|model";
    private const string Picture = "|picture";

    /// <summary>The same for all paths that stand for the same file.</summary>
    /// <param name="path">The path.</param>
    /// <param name="kind">What it names, for one without an extension; null when that is not known.</param>
    public static string Key(string path, AssetKind? kind)
    {
        var key = ImportList.Normal(path).ToLowerInvariant();
        var extension = Path.GetExtension(key);
        return extension switch
        {
            ".mdl" or ".mdx" => key[..^extension.Length] + Model,
            ".blp" or ".dds" or ".tga" or ".tif" => key[..^extension.Length] + Picture,
            "" when kind != null => key + (kind == AssetKind.Model ? Model : Picture),
            _ => key,
        };
    }

    /// <summary>
    /// The paths that a sound's path stands for, the first one first: itself, then those of the kinds of sound, as the game takes them
    /// (<see cref="MapSoundFiles.Find"/>).
    /// </summary>
    public static IEnumerable<string> OfSound(string path) =>
        SoundFile.Extensions.Select(extension => Path.ChangeExtension(path, extension)).Prepend(path);

    /// <summary>
    /// A file's new path as a text that named it by its old one would have it: with the same slashes, and with no extension or
    /// another one than the file's where the text has that.
    /// </summary>
    /// <param name="text">What the text has.</param>
    /// <param name="before">The path before.</param>
    /// <param name="now">The path now.</param>
    public static string Like(string text, string before, string now)
    {
        var (written, was, extension) = (Path.GetExtension(text), Path.GetExtension(before), Path.GetExtension(now));
        var kept = written.Equals(was, StringComparison.OrdinalIgnoreCase) || !was.Equals(extension, StringComparison.OrdinalIgnoreCase);
        var path = kept && written.Length > 0 ? now : now[..^extension.Length] + written;
        return text.Contains('/') && !text.Contains('\\') ? path.Replace('\\', '/') : path;
    }
}

/// <summary>What an edit did to files of the map, for the parts whose data name them.</summary>
/// <param name="moved">The new paths of files, by those before.</param>
/// <param name="gone">The paths of files that the map does not have any more.</param>
/// <param name="other">The paths of files that have something else in them now.</param>
/// <param name="isThere">
/// Whether the map has a file by a path before and after the edit, be it only for one graphics mode, teenagers or a language.
/// </param>
/// <param name="places">
/// The paths where the map has another file now, a new one or none any more, each with the folder for its graphics mode, teenagers or
/// language.
/// </param>
public sealed class FileChanges(
    IReadOnlyDictionary<string, string> moved,
    IReadOnlyCollection<string> gone,
    IReadOnlyCollection<string> other,
    Func<string, bool>? isThere = null,
    IReadOnlyCollection<string>? places = null)
{
    private readonly FilePaths<(string Before, string Now)> _moved =
        new(moved.Select(move => KeyValuePair.Create(move.Key, (move.Key, move.Value))), isThere);

    private readonly Func<string, bool> _isThere = isThere ?? (_ => false);

    private readonly HashSet<string> _places = new(places ?? [], StringComparer.OrdinalIgnoreCase);
    private readonly FilePaths<bool> _gone = new(gone.Select(path => KeyValuePair.Create(path, true)), isThere);
    private readonly FilePaths<bool> _other = new(other.Select(path => KeyValuePair.Create(path, true)), isThere);

    /// <summary>Whether a file has another path.</summary>
    public bool Moved => _moved.Count > 0;

    /// <summary>What a text that names a file has to be now; null when it can stay as it is.</summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">What it names, where that is known.</param>
    public string? Renamed(string text, AssetKind? kind = null) =>
        _moved.TryFind(text, kind, out var file) && FilePaths.Like(text, file.Before, file.Now) is var now && now != text ? now : null;

    /// <summary>Whether the map had the file that a path names before the edit, and has it still.</summary>
    public bool IsThere(string path) => _isThere(path);

    /// <summary>Whether the map does not have the file any more that a path names.</summary>
    public bool IsGone(string path) => _gone.TryFind(path, null, out _);

    /// <summary>Whether there is something else in the file that a path names.</summary>
    public bool IsOther(string path) => _other.TryFind(path, null, out _);

    /// <summary>Whether another file is at the very path now, a new one, or none any more.</summary>
    public bool IsAt(string path) => _places.Contains(ImportList.Normal(path));

    /// <summary>The same of any file that the game can take for a path, be it for one graphics mode, teenagers or a language.</summary>
    public bool IsFor(string path)
    {
        var key = FilePaths.Key(path, null);
        return _places.Select(place => FilePaths.Key(place, null))
            .Any(place => place == key || place.EndsWith('\\' + key, StringComparison.Ordinal));
    }
}
