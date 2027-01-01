using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The icons, textures and models the page shows (mdlsvensson, 2026-10-27): the open map's own files first (its imports), then
/// the game's, from the Warcraft III install's storage. Icons go to the page as PNG, the others as the bytes the files hold.
/// The install is the one the game data is read from (<see cref="Use"/>).
/// </summary>
public sealed class GameAssets : IDisposable, IGameFiles
{
    // The kinds of picture that a map can have in the place of each other.
    private static readonly string[] Pictures = [".blp", ".dds", ".tga"];

    // How many pixels a picture has at most that is not large (LargeAtOnce).
    private const int NotLarge = 1024 * 1024;

    private readonly Func<IMapImports?> _map;
    private readonly TaskCompletionSource _first = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // An install put aside for another stays open until the end: a request may still be reading it.
    private readonly List<Opened> _retired = [];
    private volatile Opened? _opened;

    // The install's tables, opened when the first is asked for, and the folders listed. Both are the install's alone.
    private readonly Lock _install = new();
    private readonly Dictionary<(string Folder, string Extension, GraphicsMode Mode), IReadOnlyList<string>> _lists = [];
    private GameTables? _tables;
    private bool _disposed;

    // By mode and path as asked. Another map or install gets a new one, so an icon still being read for the old one is not
    // kept for it.
    private volatile KeptIcons _icons = new();

    /// <summary>The assets, of no install yet.</summary>
    /// <param name="map">Gives the open map's files; it may be called on any thread.</param>
    public GameAssets(Func<IMapImports?> map)
    {
        _map = map;
        Game = new GameAlone(this);
    }

    /// <summary>
    /// The places for large pictures that icons are made of: one of the largest takes 150 MB meanwhile, and the page asks for all that
    /// show. Tests take them too.
    /// </summary>
    internal SemaphoreSlim LargeAtOnce { get; } = new(2);

    /// <inheritdoc/>
    public IGameFiles Game { get; }

    /// <summary>The files as the game finds them for a map that is not the open one, such as one that is made or only read.</summary>
    /// <param name="map">That map's files.</param>
    public IGameFiles With(IMapImports map) => new GameWithMap(this, map);

    /// <summary>
    /// Ends once the first install is open, or there is none (<see cref="UseNone"/>). Awaiting it never throws.
    /// </summary>
    public Task Loading => _first.Task;

    /// <summary>Takes the files of an install that is open already, in place of any before. After the end they are closed at once.</summary>
    public void Use(GameFiles files)
    {
        lock (_install)
        {
            if (_disposed)
            {
                files.Dispose();
                return;
            }

            if (_opened?.Files != files)
            {
                if (_opened is { } before)
                {
                    _retired.Add(before);
                }

                _opened = new Opened(files, new PackedFiles(files.Storage));
            }

            _tables = null;
            _lists.Clear();
        }

        _icons = new KeptIcons();
        _first.TrySetResult();
    }

    /// <summary>Says that there is no install to wait for: only the map's own files are found, unless one comes later.</summary>
    public void UseNone() => _first.TrySetResult();

    /// <summary>Raised with the paths that object data name them by when files of the open map are others now.</summary>
    public event Action<IReadOnlyList<string>>? FilesChanged;

    /// <summary>Forgets the icons read, for a map that was opened or read again.</summary>
    public void MapChanged() => _icons = new KeptIcons();

    /// <summary>Says that files of the open map came, went or have something else in them.</summary>
    public void MapFilesChanged(IReadOnlyList<string> paths)
    {
        MapChanged();
        FilesChanged?.Invoke(paths);
    }

    /// <inheritdoc/>
    public byte[]? File(string path, GraphicsMode mode = GraphicsMode.De, string? tileset = null) =>
        FromMap(path, mode).Bytes ?? Game.File(path, mode, tileset);

    /// <summary>
    /// The map's file of exactly that path; null when it has none. The one that a graphics mode shows in its place is another.
    /// </summary>
    public byte[]? OfMap(string path) => FromMap([path]).Bytes;

    /// <summary>
    /// The same as <see cref="File"/>, but of a DDS only its header and those of its images that are no longer than
    /// <paramref name="side"/> either way.
    /// </summary>
    public byte[]? Short(string path, GraphicsMode mode, string? tileset, int side)
    {
        if (FromMap(path, mode).Bytes is { } own)
        {
            return ShortDds.Of(own, side);
        }

        return _opened is { } game && Stored(game.Files, path, mode, tileset) is { } found ? game.Packed.ReadShort(found, side) : null;
    }

    /// <inheritdoc/>
    public bool Has(string path, GraphicsMode mode, string? tileset = null) =>
        FromMap(path, mode).Bytes != null || Game.Has(path, mode, tileset);

    /// <inheritdoc/>
    public bool IsMaps(string path) => Enum.GetValues<GraphicsMode>().Any(mode => IsMaps(path, mode));

    /// <inheritdoc/>
    public bool IsMaps(string path, GraphicsMode mode) => FromMap(path, mode).Bytes != null;

    /// <inheritdoc/>
    public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode)
    {
        lock (_install)
        {
            if (_opened?.Files is not { } files)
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
    public byte[]? OfGame(string path) => _opened?.Files.Read(path, GraphicsMode.Sd.Key());

    /// <summary>
    /// The game's files that a field can name, as object data writes their paths: icons are the command and passive buttons
    /// (<c>ReplaceableTextures\CommandButtons\BTNPeasant.blp</c>), models every one but the portraits, which World Editor picks
    /// by the model (<c>units\human\Peasant\Peasant.mdl</c>), and other textures those of the interface. Empty while there is no
    /// install.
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
        _ =>
        [
            .. new[] { ".blp", ".dds" }.SelectMany(extension => List("UI/", extension, mode))
                .Select(path => Path.ChangeExtension(path, ".blp").Replace('/', '\\'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase),
        ],
    };

    /// <inheritdoc/>
    public IReadOnlyList<MetaRow>? Table(string path)
    {
        lock (_install)
        {
            return _opened?.Files is { } files ? (_tables ??= GameTables.OpenInstall(files)).Table(path) : null;
        }
    }

    /// <summary>An icon (any texture) as PNG, in a graphics mode; null when there is none or it cannot be decoded.</summary>
    public Task<byte[]?> Icon(string path, GraphicsMode mode = GraphicsMode.De) =>
        IconOf(mode.Key() + "|" + path, () =>
        {
            // Of the game's, also a file only other modes have: the data gives the Priest an icon there, which a list shows in any mode.
            var (own, isSure) = FromMap(PicturesOf(path), mode);
            return (own ?? _opened?.Files.Read(path, mode.Key()), isSure);
        });

    /// <summary>The same of the map's file of exactly that path.</summary>
    public Task<byte[]?> IconOfMap(string path) => IconOf("map|" + path, () => FromMap([path]));

    private async Task<byte[]?> IconOf(string key, Func<(byte[]? Bytes, bool IsSure)> read)
    {
        var icons = _icons;
        if (icons.TryGet(key, out var known))
        {
            return known;
        }

        var (bytes, isSure) = read();
        var png = bytes == null ? null : await PngOf(bytes);

        // A miss before the install is open is asked again later, and so is what a file stood in for that another program held.
        if (isSure && (_opened != null || png != null))
        {
            icons.Keep(key, png);
        }

        return png;
    }

    private async Task<byte[]?> PngOf(byte[] bytes)
    {
        var isLarge = Textures.SizeOf(bytes) is var (width, height) && width * height > NotLarge;
        if (isLarge)
        {
            await LargeAtOnce.WaitAsync();
        }

        try
        {
            return Textures.Decode(bytes) is { } image ? Textures.Png(image) : null;
        }
        finally
        {
            if (isLarge)
            {
                LargeAtOnce.Release();
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_install)
        {
            _disposed = true;
            _tables?.Dispose();
            _tables = null;
            foreach (var opened in _opened is { } last ? _retired.Append(last) : _retired)
            {
                opened.Packed.Dispose();
                opened.Files.Dispose();
            }

            _retired.Clear();
            _opened = null;
        }
    }

    // Where the install keeps what the game shows for a path: in the mode's own folder or, without one there, in Classic's, the
    // tileset's own before the plain one of the same folder. Moonwell finds a tileset's only by its name with the letter in
    // front, so that is asked for too, under the name the game's aliases give the plain one (Cliff0 is Cliff0Legacy).
    private static string? Stored(GameFiles files, string path, GraphicsMode mode, string? tileset)
    {
        // Moonwell follows an alias only from the very name asked for, and the game's aliases of models end in .mdx. Object data
        // names one .mdl, or without an extension.
        var plain = files.Find(path, mode.Key(), strict: true)
            ?? (Path.GetExtension(path).ToLowerInvariant() is ".mdl" or ""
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

    // The names a file of that path can have in the map. Object data names a model .mdl, or a unit's without an extension
    // (units\human\Footman\Footman), and the map keeps an imported one as .mdx, as the game keeps its own. A picture can be of
    // another kind than its name says.
    private static string[] NamesOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        "" => [path, .. NamesOf(path + ".mdl")],
        ".mdl" => [path, Path.ChangeExtension(path, ".mdx")],
        ".blp" or ".dds" or ".tga" or ".tif" => PicturesOf(path),
        _ => [path],
    };

    // The same for a picture, which a path without an extension can name too.
    private static string[] PicturesOf(string path) =>
        [.. Pictures.Select(extension => Path.ChangeExtension(path, extension)).Prepend(path).Distinct(StringComparer.OrdinalIgnoreCase)];

    // Where the map keeps the files it has for one graphics mode alone. Those go before the ones for all.
    private static string? FolderOf(GraphicsMode mode) => mode switch
    {
        GraphicsMode.Hd => @"_HD.w3mod\",
        GraphicsMode.De => @"_DE.w3mod\",
        _ => null,
    };

    // The map's own file of that path, with either slash (imports are named war3mapImported\x.blp and the like).
    private (byte[]? Bytes, bool IsSure) FromMap(string path, GraphicsMode mode) => FromMap(NamesOf(path), mode);

    private (byte[]? Bytes, bool IsSure) FromMap(string[] names, GraphicsMode mode) => FromMap(InMode(names, mode));

    private (byte[]? Bytes, bool IsSure) FromMap(IEnumerable<string> paths) => FromMap(_map(), paths);

    private static IEnumerable<string> InMode(string[] names, GraphicsMode mode) =>
        FolderOf(mode) is { } folder ? names.Select(name => folder + name).Concat(names) : names;

    // The first of those paths that a map has a file at. It is not sure where one before it could not be read: that may only be
    // held by another program for now.
    private static (byte[]? Bytes, bool IsSure) FromMap(IMapImports? map, IEnumerable<string> paths)
    {
        var isSure = true;
        if (map != null)
        {
            foreach (var path in paths)
            {
                // An import there but not readable (a protected map's bogus entry) is as good as none: the next is taken, or the game's.
                isSure &= MissingFiles.TryRead(() => map.ReadImport(path), out var bytes);
                if (bytes != null)
                {
                    return (bytes, isSure);
                }
            }
        }

        return (null, isSure);
    }

    // An install that is open: its files, and what unpacks them.
    private sealed record Opened(GameFiles Files, PackedFiles Packed);

    private sealed class GameAlone(GameAssets assets) : IGameFiles
    {
        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) =>
            assets._opened is { } game && Stored(game.Files, path, mode, tileset) is { } found ? game.Packed.Read(found) : null;

        public bool Has(string path, GraphicsMode mode, string? tileset = null) =>
            assets._opened is { } game && Stored(game.Files, path, mode, tileset) != null;

        public bool IsMaps(string path) => false;

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => assets.List(folder, extension, mode);

        public IReadOnlyList<MetaRow>? Table(string path) => assets.Table(path);
    }

    private sealed class GameWithMap(GameAssets assets, IMapImports map) : IGameFiles
    {
        public IGameFiles Game => assets.Game;

        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => Own(path, mode) ?? Game.File(path, mode, tileset);

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => Own(path, mode) != null || Game.Has(path, mode, tileset);

        public bool IsMaps(string path) => Enum.GetValues<GraphicsMode>().Any(mode => Own(path, mode) != null);

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => Game.List(folder, extension, mode);

        public IReadOnlyList<MetaRow>? Table(string path) => Game.Table(path);

        private byte[]? Own(string path, GraphicsMode mode) => FromMap(map, InMode(NamesOf(path), mode)).Bytes;
    }
}
