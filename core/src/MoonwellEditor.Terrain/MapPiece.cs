namespace MoonwellEditor.Terrain;

/// <summary>A map whose terrain can be a piece of a new one.</summary>
/// <param name="Path">Its full path.</param>
/// <param name="Name">The name of its folder or its archive, <c>Arena.w3x</c>.</param>
/// <param name="Title">What it is called in the game; empty without a name.</param>
/// <param name="Tileset">The letter of its tileset.</param>
/// <param name="TilesetName">The tileset's name.</param>
/// <param name="Width">How many tiles it is across.</param>
/// <param name="Height">How many tiles it is from the bottom to the top.</param>
/// <param name="Playable">Its playable area; all of it for a map that does not say.</param>
/// <param name="Doodads">How many doodads and destructables are on it; null when its file of them cannot be read.</param>
/// <param name="Picture">What it looks like from above, all of it, north at the top: a PNG.</param>
public sealed record PieceMap(
    string Path,
    string Name,
    string Title,
    string Tileset,
    string TilesetName,
    int Width,
    int Height,
    CornerArea Playable,
    int? Doodads,
    byte[] Picture);

/// <summary>Which maps to ask the user for.</summary>
/// <param name="Folder">True for a map that is a folder, false for archives.</param>
public sealed record AskPiecesArgs(bool Folder = false);

/// <summary>A map to look at.</summary>
/// <param name="Path">Its path, as <c>map.open</c> takes it.</param>
public sealed record PieceArgs(string Path);

/// <summary>A part of a map's terrain, and where it goes among the others of a new map.</summary>
/// <param name="Path">The map's path.</param>
/// <param name="Part">Which part of the map, by its corners, before it is mirrored and turned.</param>
/// <param name="Left">Where the part's left edge goes, in tiles from any point that is the same for all pieces.</param>
/// <param name="Bottom">Where its bottom edge goes.</param>
/// <param name="Turns">How many quarters it is turned counter-clockwise, 0 to 3, once it is mirrored.</param>
/// <param name="Mirrored">Whether east and west change places.</param>
/// <param name="Levels">How many cliff levels it goes up, its water with it; down when negative.</param>
public sealed record MapPiece(
    string Path, CornerArea Part, int Left, int Bottom, int Turns = 0, bool Mirrored = false, int Levels = 0);

/// <summary>A new map whose terrain is pieced together from others'.</summary>
/// <param name="Pieces">The pieces. Where two overlap the later one shows.</param>
/// <param name="Tileset">The letter of its tileset, which gives it its water and its light. It lists the tiles of all the pieces.</param>
/// <param name="Doodads">Whether the doodads and destructables come along.</param>
/// <param name="Blend">Over how many tiles on either side of a seam the heights go from one piece's to the other's.</param>
/// <param name="Lua">Whether its script is Lua, else JASS.</param>
/// <param name="Path">
/// Where its archive goes, with or without <c>.w3x</c>; null to ask the user in a dialog of the system's.
/// </param>
public sealed record JoinMapsArgs(
    IReadOnlyList<MapPiece> Pieces, string Tileset, bool Doodads = true, int Blend = 4, bool Lua = false, string? Path = null);

/// <summary>The map that was pieced together.</summary>
/// <param name="Path">Its path.</param>
/// <param name="Notes">What the user should know: what of the pieces is not in it as it was.</param>
public sealed record JoinedMap(string Path, IReadOnlyList<string> Notes);

/// <summary>What both sides know of a map that is pieced together, besides a new map's margins (<see cref="NewMapRules"/>).</summary>
public static class JoinRules
{
    /// <summary>Over how many tiles heights are blended until the user says something else.</summary>
    public static int Blend => 4;

    /// <summary>Over how many the user can choose to. 0 leaves both sides as they are.</summary>
    public static IReadOnlyList<int> Blends { get; } = [0, 2, 4, 8, 16];
}
