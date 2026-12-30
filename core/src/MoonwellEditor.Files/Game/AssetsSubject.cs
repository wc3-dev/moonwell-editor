using MoonwellEditor.Bridge;

namespace MoonwellEditor.Files.Game;

/// <summary>The game's and the open map's pictures and models, which the page loads by address.</summary>
public sealed class AssetsSubject : Subject
{
    private readonly GameAssets _assets;
    private readonly Event<ChangedFiles> _changed = new("changed");

    /// <summary>The subject.</summary>
    /// <param name="assets">The pictures and models.</param>
    public AssetsSubject(GameAssets assets)
        : base("assets")
    {
        _assets = assets;
        assets.FilesChanged += paths => _changed.Send(new ChangedFiles(paths));
    }

    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<ListArgs, IReadOnlyList<string>>("list", args => _assets.ListOf(args.Kind, args.Mode)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_changed];

    /// <inheritdoc/>
    public override IReadOnlyList<FileAddress> Files =>
    [
        FileAddress.Of<IconArgs>("icon", Icon),
        FileAddress.Of<FileArgs>("file", File),
    ];

    // The first ones wait for the install to open.
    private async Task<PageFile?> Icon(IconArgs args)
    {
        await _assets.Loading;
        return await Task.Run(() => args.Exact ? _assets.IconOfMap(args.Path) : _assets.Icon(args.Path, args.Mode)) is { } png ? new PageFile("image/png", png) : null;
    }

    private async Task<PageFile?> File(FileArgs args)
    {
        await _assets.Loading;
        return await Task.Run(() => Find(args)) is { } bytes ? new PageFile("application/octet-stream", bytes) : null;
    }

    private byte[]? Find(FileArgs args) => args switch
    {
        { Exact: true } => _assets.OfMap(args.Path),
        { Side: { } side } => _assets.Short(args.Path, args.Mode, args.Tileset, side),
        _ => _assets.File(args.Path, args.Mode, args.Tileset),
    };
}

/// <summary>
/// Files of the open map that came, went or have something else in them, as after an import: what the page made of them is not right
/// any more. It is told before <c>map.changed</c>.
/// </summary>
/// <param name="Paths">Their paths as object data write them.</param>
public sealed record ChangedFiles(IReadOnlyList<string> Paths);

/// <summary>The game's files to pick from for a field.</summary>
/// <param name="Kind">What the field names.</param>
/// <param name="Mode">The graphics mode, as some have files of their own.</param>
public sealed record ListArgs(AssetKind Kind, GraphicsMode Mode);

/// <summary>What <c>/assets/icon</c> takes: any texture, which it gives as PNG.</summary>
/// <param name="Path">Its path as object data writes it (<c>ReplaceableTextures\CommandButtons\BTNFootman.blp</c>).</param>
/// <param name="Mode">The graphics mode it is shown in.</param>
/// <param name="Exact">Whether it is the map's file of exactly that path, whatever the graphics mode shows in its place.</param>
public sealed record IconArgs(string Path, GraphicsMode Mode = GraphicsMode.De, bool Exact = false);

/// <summary>What <c>/assets/file</c> takes: any file of the map or the game, which it gives as it is.</summary>
/// <param name="Path">Its path as object data writes it (<c>units\human\Footman\Footman.mdl</c>).</param>
/// <param name="Mode">The graphics mode it is shown in.</param>
/// <param name="Tileset">The letter of the tileset it is shown on, which has some files of its own; none for the plain file.</param>
/// <param name="Side">
/// Leaves out the images of a DDS that are longer than this either way, so that the rest is there soon: its header stays as it is.
/// </param>
/// <param name="Exact">
/// Whether it is the map's file of exactly that path, and all of it, whatever the graphics mode shows in its place.
/// </param>
public sealed record FileArgs(
    string Path, GraphicsMode Mode = GraphicsMode.De, string? Tileset = null, int? Side = null, bool Exact = false);
