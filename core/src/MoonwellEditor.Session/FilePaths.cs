using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Session;

/// <summary>
/// Files by the paths that the map's data name them by. Those do not always name one as it is called: a model is <c>.mdl</c> there and
/// <c>.mdx</c> in the map, a texture can have another extension or none, and either slash will do.
/// </summary>
/// <typeparam name="T">What is known of each file.</typeparam>
public sealed class FilePaths<T>
{
    private readonly Dictionary<string, T> _files = new(StringComparer.Ordinal);

    /// <summary>What is known of the files, by their paths. Of two that a path can stand for, the first counts.</summary>
    public FilePaths(IEnumerable<KeyValuePair<string, T>> files)
    {
        foreach (var (path, file) in files)
        {
            _files.TryAdd(FilePaths.Key(path, null), file);
        }
    }

    /// <summary>How many files there are.</summary>
    public int Count => _files.Count;

    /// <summary>Finds the file that a path stands for.</summary>
    /// <param name="path">The path, as the data have it.</param>
    /// <param name="kind">What it names, where that is known; it tells what a path without an extension stands for.</param>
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
            || (kind == null && Path.GetExtension(path).Length == 0
                && (_files.TryGetValue(FilePaths.Key(path, AssetKind.Model), out file!)
                    || _files.TryGetValue(FilePaths.Key(path, AssetKind.Texture), out file!)));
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
        var key = path.Trim().Replace('/', '\\').TrimStart('\\').ToLowerInvariant();
        var extension = Path.GetExtension(key);
        return extension switch
        {
            ".mdl" or ".mdx" => key[..^extension.Length] + Model,
            ".blp" or ".dds" or ".tga" => key[..^extension.Length] + Picture,
            "" when kind != null => key + (kind == AssetKind.Model ? Model : Picture),
            _ => key,
        };
    }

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
public sealed class FileChanges(
    IReadOnlyDictionary<string, string> moved, IReadOnlyCollection<string> gone, IReadOnlyCollection<string> other)
{
    private readonly FilePaths<(string Before, string Now)> _moved =
        new(moved.Select(move => KeyValuePair.Create(move.Key, (move.Key, move.Value))));

    private readonly FilePaths<bool> _gone = new(gone.Select(path => KeyValuePair.Create(path, true)));
    private readonly FilePaths<bool> _other = new(other.Select(path => KeyValuePair.Create(path, true)));

    /// <summary>Whether a file has another path.</summary>
    public bool Moved => _moved.Count > 0;

    /// <summary>What a text that names a file has to be now; null when it can stay as it is.</summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">What it names, where that is known.</param>
    public string? Renamed(string text, AssetKind? kind = null) =>
        _moved.TryFind(text, kind, out var file) && FilePaths.Like(text, file.Before, file.Now) is var now && now != text ? now : null;

    /// <summary>Whether the map does not have the file any more that a path names.</summary>
    public bool IsGone(string path) => _gone.TryFind(path, null, out _);

    /// <summary>Whether there is something else in the file that a path names.</summary>
    public bool IsOther(string path) => _other.TryFind(path, null, out _);
}
