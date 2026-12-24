using MoonwellEditor.Bridge;

namespace MoonwellEditor.Files.Game;

/// <summary>The game's and the open map's pictures and models, which the page loads by address.</summary>
public sealed class AssetsSubject(GameAssets assets) : Subject("assets")
{
    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<ListArgs, IReadOnlyList<string>>("list", args => assets.ListOf(args.Kind, args.Mode)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<FileAddress> Files =>
    [
        FileAddress.Of<IconArgs>("icon", Icon),
        FileAddress.Of<FileArgs>("file", File),
    ];

    // The first ones wait for the install to open.
    private async Task<PageFile?> Icon(IconArgs args)
    {
        await assets.Loading;
        return await Task.Run(() => assets.Icon(args.Path, args.Mode)) is { } png ? new PageFile("image/png", png) : null;
    }

    private async Task<PageFile?> File(FileArgs args)
    {
        await assets.Loading;
        return await Task.Run(() => assets.File(args.Path, args.Mode, args.Tileset)) is { } bytes
            ? new PageFile("application/octet-stream", bytes)
            : null;
    }
}

/// <summary>The game's files to pick from for a field.</summary>
/// <param name="Kind">What the field names.</param>
/// <param name="Mode">The graphics mode, as some have files of their own.</param>
public sealed record ListArgs(AssetKind Kind, GraphicsMode Mode);

/// <summary>What <c>/assets/icon</c> takes: any texture, which it gives as PNG.</summary>
/// <param name="Path">Its path as object data writes it (<c>ReplaceableTextures\CommandButtons\BTNFootman.blp</c>).</param>
/// <param name="Mode">The graphics mode it is shown in.</param>
public sealed record IconArgs(string Path, GraphicsMode Mode = GraphicsMode.De);

/// <summary>What <c>/assets/file</c> takes: any file of the map or the game, which it gives as it is.</summary>
/// <param name="Path">Its path as object data writes it (<c>units\human\Footman\Footman.mdl</c>).</param>
/// <param name="Mode">The graphics mode it is shown in.</param>
/// <param name="Tileset">The letter of the tileset it is shown on, which has some files of its own; none for the plain file.</param>
public sealed record FileArgs(string Path, GraphicsMode Mode = GraphicsMode.De, string? Tileset = null);
