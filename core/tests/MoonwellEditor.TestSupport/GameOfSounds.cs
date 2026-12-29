using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.TestSupport;

/// <summary>A game with a few sound files, each a tenth of a second long, and nothing else.</summary>
/// <param name="paths">Their paths, with <c>/</c>.</param>
public sealed class GameOfSounds(params string[] paths) : IGameFiles
{
    /// <inheritdoc/>
    public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => Has(path, mode) ? SoundBytes.Wav(100) : null;

    /// <inheritdoc/>
    public bool Has(string path, GraphicsMode mode, string? tileset = null) => paths.Contains(path.Replace('\\', '/'));

    /// <inheritdoc/>
    public bool IsMaps(string path) => false;

    /// <inheritdoc/>
    public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) =>
        [.. paths.Where(path => path.EndsWith(extension, StringComparison.Ordinal))];

    /// <inheritdoc/>
    public IReadOnlyList<MetaRow>? Table(string path) => null;
}
