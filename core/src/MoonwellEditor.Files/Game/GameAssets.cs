using System.Collections.Concurrent;
using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The icons, textures and models the page shows (mdlsvensson, 2026-10-27): the open map's own files first (its imports), then
/// the game's, from the Warcraft III install's storage. Icons go to the page as PNG, the others as the bytes the files hold.
/// The install is the one the game data is read from (<see cref="Use"/>).
/// </summary>
public sealed class GameAssets : IDisposable, IGameFiles
{
    // The icons decoded lately; the tree asks for the same few hundred again and again.
    private const int IconsKept = 4000;

    private readonly Func<IMapStore?> _map;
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

    /// <summary>The assets, of no install yet.</summary>
    /// <param name="map">Gives the open map; it may be called on any thread.</param>
    public GameAssets(Func<IMapStore?> map)
    {
        _map = map;
        Game = new GameAlone(this);
    }

    /// <summary>The game's files alone, for what has nothing to do with the open map.</summary>
    public IGameFiles Game { get; }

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
    public byte[]? File(string path, GraphicsMode mode = GraphicsMode.De, string? tileset = null) =>
        FromMap(path) ?? Game.File(path, mode, tileset);

    /// <inheritdoc/>
    public bool Has(string path, GraphicsMode mode, string? tileset = null) =>
        FromMap(path) != null || Game.Has(path, mode, tileset);

    // The same, or a file only other modes have: the data gives the Priest an icon there, which a list shows in any mode.
    private byte[]? FileOfAny(string path, GraphicsMode mode) => FromMap(path) ?? _files?.Read(path, mode.Key());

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

    /// <summary>
    /// A file of the game's own, whatever the map has at that path; null when there is no install or it has none. It is
    /// Classic's, which has the files that are no graphics.
    /// </summary>
    public byte[]? OfGame(string path) => _files?.Read(path, GraphicsMode.Sd.Key());

    /// <summary>
    /// The game's files that a field can name, as object data writes their paths: icons are the command and passive buttons
    /// (<c>ReplaceableTextures\CommandButtons\BTNPeasant.blp</c>), models every one but the portraits, which World Editor picks
    /// by the model (<c>units\human\Peasant\Peasant.mdl</c>). Empty while there is no install, and for other textures.
    /// </summary>
    public IReadOnlyList<string> ListOf(AssetKind kind, GraphicsMode mode) => kind switch
    {
        AssetKind.Icon =>
        [
            .. new[] { "CommandButtons", "PassiveButtons" }
                .SelectMany(folder => new[] { ".blp", ".dds" }
                    .SelectMany(extension => List($"ReplaceableTextures/{folder}/", extension, mode)))
                .Select(path => Path.ChangeExtension(path, ".blp").Replace('/', '\\'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase),
        ],
        AssetKind.Model =>
        [
            .. List("", ".mdx", mode)
                .Where(path => !path.EndsWith("_portrait.mdx", StringComparison.OrdinalIgnoreCase))
                .Select(path => Path.ChangeExtension(path, ".mdl").Replace('/', '\\'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase),
        ],
        _ => [],
    };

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

        var image = FileOfAny(path, mode) is { } bytes ? Textures.Decode(bytes) : null;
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

    // Where the install keeps what the game shows for a path: in the mode's own folder or, without one there, in Classic's, the
    // tileset's own before the plain one of the same folder. Moonwell finds a tileset's only by its name with the letter in
    // front, so that is asked for too, under the name the game's aliases give the plain one (Cliff0 is Cliff0Legacy).
    private static string? Stored(GameFiles files, string path, GraphicsMode mode, string? tileset)
    {
        // Moonwell follows an alias only from the very name asked for, and the game's aliases of models end in .mdx.
        var plain = files.Find(path, mode.Key(), strict: true)
            ?? (Path.GetExtension(path).Equals(".mdl", StringComparison.OrdinalIgnoreCase)
                ? files.Find(Path.ChangeExtension(path, ".mdx"), mode.Key(), strict: true)
                : null);
        if (string.IsNullOrEmpty(tileset))
        {
            return plain;
        }

        var name = GameFiles.Normalized(plain == null ? path : plain[(plain.LastIndexOf(':') + 1)..]);
        var file = name.LastIndexOf('/') + 1;
        return files.Find(name[..file] + tileset + "_" + name[file..], mode.Key(), strict: true) is { } own
            && own.Contains(":_tilesets/", StringComparison.OrdinalIgnoreCase)
            && (plain == null || IsClassics(plain) || !IsClassics(own))
                ? own
                : plain;
    }

    private static bool IsClassics(string stored) =>
        !stored.Contains(":_DE.w3mod:", StringComparison.OrdinalIgnoreCase) && !stored.Contains(":_HD.w3mod:", StringComparison.OrdinalIgnoreCase);

    private static ConcurrentDictionary<string, byte[]?> NoIcons() => new(StringComparer.OrdinalIgnoreCase);

    // The names a file of that path can have in the map. Object data names a model .mdl, or a unit's without an extension
    // (units\human\Footman\Footman), and the map keeps an imported one as .mdx, as the game keeps its own.
    private static string[] NamesOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        "" => [path, .. NamesOf(path + ".mdl")],
        ".mdl" => [path, Path.ChangeExtension(path, ".mdx")],
        _ => [path],
    };

    // The map's own file of that path, with either slash (imports are named war3mapImported\x.blp and the like).
    private byte[]? FromMap(string path)
    {
        if (_map() is not { } store)
        {
            return null;
        }

        try
        {
            return NamesOf(path).Select(store.ReadImport).FirstOrDefault(bytes => bytes != null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
            or MapArchiveException)
        {
            // An import there but not readable (a protected map's bogus entry) is as good as none: the game's is next.
            return null;
        }
    }

    private sealed class GameAlone(GameAssets assets) : IGameFiles
    {
        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) =>
            assets._files is { } files && Stored(files, path, mode, tileset) is { } found ? files.Storage.Read(found) : null;

        public bool Has(string path, GraphicsMode mode, string? tileset = null) =>
            assets._files is { } files && Stored(files, path, mode, tileset) != null;

        public bool IsMaps(string path) => false;

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => assets.List(folder, extension, mode);

        public IReadOnlyList<MetaRow>? Table(string path) => assets.Table(path);
    }
}
