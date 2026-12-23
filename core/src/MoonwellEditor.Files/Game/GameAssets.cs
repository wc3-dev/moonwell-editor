using System.Collections.Concurrent;
using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The icons, textures and models the page shows (mdlsvensson, 2026-10-27): the open map's own files first (its imports), then
/// the game's, from the Warcraft III install's storage. Icons go to the page as PNG, the others as the bytes the files hold.
/// The install is the one the game data is read from (<see cref="Use"/>).
/// </summary>
/// <param name="map">Gives the open map; it may be called on any thread.</param>
public sealed class GameAssets(Func<IMapStore?> map) : IDisposable, IGameFiles
{
    // The icons decoded lately; the tree asks for the same few hundred again and again.
    private const int IconsKept = 4000;

    private readonly TaskCompletionSource _first = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // An install put aside for another stays open until the end: a request may still be reading it.
    private readonly List<GameFiles> _retired = [];
    private volatile GameFiles? _files;

    // The install's tables, opened when the first is asked for, and the folders listed. Both are the install's alone.
    private readonly Lock _install = new();
    private readonly Dictionary<(string Folder, string Extension, GraphicsMode Mode), IReadOnlyList<string>> _lists = [];
    private GameTables? _tables;

    // By mode and path as asked. Another map or install gets a new one, so an icon still being read for the old one is not
    // kept for it.
    private volatile ConcurrentDictionary<string, byte[]?> _icons = NoIcons();

    /// <summary>
    /// Ends once the first install is open, or there is none (<see cref="UseNone"/>). Awaiting it never throws.
    /// </summary>
    public Task Loading => _first.Task;

    /// <summary>Takes the files of an install that is open already, in place of any before.</summary>
    public void Use(GameFiles files)
    {
        lock (_install)
        {
            if (_files is { } before && before != files)
            {
                _retired.Add(before);
            }

            _files = files;
            _tables = null;
            _lists.Clear();
        }

        _icons = NoIcons();
        _first.TrySetResult();
    }

    /// <summary>Says that there is no install to wait for: only the map's own files are found, unless one comes later.</summary>
    public void UseNone() => _first.TrySetResult();

    /// <summary>Forgets the icons read, for a map opened or read again: its imports may differ.</summary>
    public void MapChanged() => _icons = NoIcons();

    /// <inheritdoc/>
    public byte[]? File(string path, GraphicsMode mode = GraphicsMode.De) =>
        FromMap(path) ?? _files?.Read(path, mode.Key());

    /// <inheritdoc/>
    public bool IsMaps(string path) => FromMap(path) != null;

    /// <inheritdoc/>
    public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode)
    {
        lock (_install)
        {
            if (_files is not { } files)
            {
                return [];
            }

            if (!_lists.TryGetValue((folder, extension, mode), out var known))
            {
                known = _lists[(folder, extension, mode)] = files.List(folder, mode.Key(), extension);
            }

            return known;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<MetaRow>? Table(string path)
    {
        lock (_install)
        {
            return _files is { } files ? (_tables ??= GameTables.OpenInstall(files)).Table(path) : null;
        }
    }

    /// <summary>An icon (any texture) as PNG, in a graphics mode; null when there is none or it cannot be decoded.</summary>
    public byte[]? Icon(string path, GraphicsMode mode = GraphicsMode.De)
    {
        var icons = _icons;
        var key = mode.Key() + "|" + path;
        if (icons.TryGetValue(key, out var known))
        {
            return known;
        }

        var image = File(path, mode) is { } bytes ? Textures.Decode(bytes) : null;
        var png = image == null ? null : Textures.Png(image);
        if (_files != null || png != null)
        {
            // A miss before the install is open is asked again later.
            if (icons.Count >= IconsKept)
            {
                icons.Clear();
            }

            icons[key] = png;
        }

        return png;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _tables?.Dispose();
        _files?.Dispose();
        foreach (var files in _retired)
        {
            files.Dispose();
        }
    }

    private static ConcurrentDictionary<string, byte[]?> NoIcons() => new(StringComparer.OrdinalIgnoreCase);

    // The map's own file of that path, with either slash (imports are named war3mapImported\x.blp and the like). Object
    // data names a model .mdl, and the map keeps an imported one as .mdx, as the game keeps its own.
    private byte[]? FromMap(string path)
    {
        if (map() is not { } store)
        {
            return null;
        }

        try
        {
            return store.ReadImport(path)
                ?? (Path.GetExtension(path).Equals(".mdl", StringComparison.OrdinalIgnoreCase)
                    ? store.ReadImport(Path.ChangeExtension(path, ".mdx"))
                    : null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
            or MapArchiveException)
        {
            // An import there but not readable (a protected map's bogus entry) is as good as none: the game's is next.
            return null;
        }
    }
}
