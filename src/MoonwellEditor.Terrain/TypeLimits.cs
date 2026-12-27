namespace MoonwellEditor.Terrain;

/// <summary>How the things of a type turn.</summary>
public enum Turning
{
    /// <summary>Any way.</summary>
    Freely,

    /// <summary>By quarters: the pathing texture is another when it is turned, so the nearest quarter counts.</summary>
    Quarters,

    /// <summary>Not at all: the type has a facing of its own.</summary>
    Never,
}

/// <summary>What the game makes of the scale that a map has for a doodad, the same along each axis.</summary>
/// <param name="Least">The least of its type: a smaller one counts as this.</param>
/// <param name="Most">The most of its type.</param>
/// <param name="Own">The type's own scale in the graphics mode, which it is multiplied by then.</param>
/// <param name="Classic">The same in Classic, which the page needs where it goes by how large the thing is there.</param>
public sealed record ScaleLimits(float Least, float Most, float Own, float Classic)
{
    /// <summary>The scale that counts for one in the map's file.</summary>
    internal float Counted(float scale) => MathF.Max(MathF.Min(scale, Most), Least);
}

/// <summary>
/// What a thing's type keeps it to, whatever its file or the user says. The page shows by this how a thing will stand before the core
/// has put it there.
/// </summary>
/// <param name="CellsX">
/// The cells along x of the pathing texture that it keeps to a grid by, as that lies unturned; 0 for one that stands anywhere.
/// </param>
/// <param name="CellsY">The same along y.</param>
/// <param name="Turns">How it turns. A building faces any way, but its texture always lies the same.</param>
/// <param name="Scales">What the game makes of its scale; null for one that is as large as its file says.</param>
public sealed record TypeLimits(int CellsX, int CellsY, Turning Turns, ScaleLimits? Scales);
