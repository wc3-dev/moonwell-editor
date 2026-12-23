using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The files a map is drawn from, as the game finds them for it: the map's own first, then the game's; and the game's tables,
/// which a map cannot change.
/// </summary>
public interface IGameFiles
{
    /// <summary>A file's bytes in a graphics mode; null when there is none.</summary>
    byte[]? File(string path, GraphicsMode mode);

    /// <summary>Whether the map has a file of its own at a path, which is then the one drawn.</summary>
    bool IsMaps(string path);

    /// <summary>The paths of the game's files below a folder with an extension (<c>.mdx</c>), in a graphics mode.</summary>
    IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode);

    /// <summary>The rows of a table by its path (<c>TerrainArt/CliffTypes.slk</c>); null when there is none.</summary>
    IReadOnlyList<MetaRow>? Table(string path);
}
