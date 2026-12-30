using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.TestSupport;

/// <summary>A game with no files at all: no models, no textures, no tables.</summary>
public sealed class NoGameFiles : IGameFiles
{
    /// <inheritdoc/>
    public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => null;

    /// <inheritdoc/>
    public bool Has(string path, GraphicsMode mode, string? tileset = null) => false;

    /// <inheritdoc/>
    public bool IsMaps(string path) => false;

    /// <inheritdoc/>
    public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => [];

    /// <inheritdoc/>
    public IReadOnlyList<MetaRow>? Table(string path) => null;
}
