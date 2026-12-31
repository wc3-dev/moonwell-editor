using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The files a map is drawn from, as the game finds them for it: the map's own first, then the game's; and the game's tables,
/// which a map cannot change.
/// </summary>
public interface IGameFiles
{
    /// <summary>The game's files alone, without those of the map.</summary>
    IGameFiles Game => this;

    /// <summary>
    /// A file's bytes in a graphics mode, the mode's own or else Classic's; null when there is none, though another mode may
    /// have one: the game shows nothing for it then (seen in 3.0.1).
    /// </summary>
    /// <param name="path">The path as object data writes it.</param>
    /// <param name="mode">The graphics mode.</param>
    /// <param name="tileset">The letter of the map's tileset, whose own file comes before the plain one; null for the plain one.</param>
    byte[]? File(string path, GraphicsMode mode, string? tileset = null);

    /// <summary>Whether there is such a file, without reading the game's.</summary>
    bool Has(string path, GraphicsMode mode, string? tileset = null);

    /// <summary>Whether the map has a file of its own at a path, which is then the one drawn.</summary>
    bool IsMaps(string path);

    /// <summary>The same in a graphics mode, where a file that the map has for another mode alone does not count.</summary>
    bool IsMaps(string path, GraphicsMode mode) => IsMaps(path);

    /// <summary>The paths of the game's files below a folder with an extension (<c>.mdx</c>), in a graphics mode.</summary>
    IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode);

    /// <summary>The rows of a table by its path (<c>TerrainArt/CliffTypes.slk</c>); null when there is none.</summary>
    IReadOnlyList<MetaRow>? Table(string path);
}
