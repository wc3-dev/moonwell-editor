namespace MoonwellEditor.Terrain;

/// <summary>
/// The room a thing takes up, where World Editor puts nothing else that takes some: a building's, doodad's or destructable's
/// pathing texture, or the circle a unit walks in. Counted in the 466 maps of the install (3.0.1, 2026-12-25), but for what their
/// makers put into each other on purpose: no two textures share a cell, no two units on the ground and no two in the air are nearer
/// than their circles, and no circle on the ground has a cell of a texture in it where nothing walks. Items, start locations and
/// bridges stand anywhere.
/// </summary>
/// <param name="Radius">How far a unit's circle reaches; 0 for a thing with a texture.</param>
/// <param name="Air">Whether it is a unit that flies, over all but the others that do.</param>
/// <param name="Across">The texture's cells of 32 from left to right, as it lies in its file; 0 for a unit.</param>
/// <param name="Up">Its cells from bottom to top.</param>
/// <param name="Cells">
/// A digit for each cell, row by row from the bottom left: 2 where nothing walks, 1 where only nothing is built, 0 for none of it.
/// </param>
public sealed record Body(float Radius, bool Air = false, int Across = 0, int Up = 0, string Cells = "");
