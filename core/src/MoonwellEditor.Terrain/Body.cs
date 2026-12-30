namespace MoonwellEditor.Terrain;

/// <summary>
/// The room a thing takes up, where World Editor puts nothing else that takes some: a building's, doodad's or destructable's
/// pathing texture, or the circle of a unit or an item. In the 466 maps of the install (3.0.1, counted 2026-12-25 and 2026-12-30), but for
/// what their makers put into each other on purpose, no two textures share a cell, no two circles on the ground and no two in the air are
/// nearer than they reach, no circle on the ground has a cell of a texture in the square around it where nothing walks, and none in the air
/// one of a doodad where nothing flies. Start locations and bridges stand anywhere.
/// </summary>
/// <param name="Radius">How far the circle reaches; 0 for a thing with a texture.</param>
/// <param name="Air">Whether it is a unit that flies, over all but the others that do and doodads that nothing flies over.</param>
/// <param name="Across">The texture's cells of 32 from left to right, as it lies in its file; 0 for a circle.</param>
/// <param name="Up">Its cells from bottom to top.</param>
/// <param name="Cells">
/// A digit for each cell, row by row from the bottom left: 2 where nothing walks, 4 where nothing flies and 6 for both, 1 where only
/// nothing is built, 0 for none of it.
/// </param>
public sealed record Body(float Radius, bool Air = false, int Across = 0, int Up = 0, string Cells = "")
{
    /// <summary>The bit of a cell's digit where nothing walks.</summary>
    internal const int NoWalking = 2;

    /// <summary>The bit of a cell's digit where nothing flies.</summary>
    internal const int NoFlying = 4;
}
