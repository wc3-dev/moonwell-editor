namespace MoonwellEditor.Terrain;

/// <summary>How the things of a type turn.</summary>
public enum Turning
{
    /// <summary>Any way.</summary>
    Freely,

    /// <summary>By quarters: the pathing texture is another when it is turned, so the nearest quarter counts.</summary>
    Quarters,

    /// <summary>
    /// Not at all: the type has a facing of its own, or it is a building, which World Editor does not turn, or an item or a start location,
    /// whose facing the game has no use for.
    /// </summary>
    Never,
}

/// <summary>Which things stand on the water over the ground.</summary>
public enum Floating
{
    /// <summary>One that stands on the ground, however deep that is.</summary>
    Never,

    /// <summary>One that floats, hovers or flies: wherever there is water.</summary>
    Always,

    /// <summary>One that both walks and swims: where the pathing has ships only.</summary>
    WhereShipsGo,
}

/// <summary>How a unit stands on ground that is not level.</summary>
/// <param name="Reach">How far from its middle the ground counts, to the east, west, north and south.</param>
/// <param name="Highest">Whether it stands on the highest of those four points and the middle, and not on the middle.</param>
/// <param name="MostPitch">How far it leans with the ground to the front and the back at the most, in radians.</param>
/// <param name="MostRoll">The same to its sides.</param>
public sealed record Footing(float Reach, bool Highest, float MostPitch, float MostRoll);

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
/// <param name="Turns">How it turns. An uprooted building faces any way, but its texture always lies the same.</param>
/// <param name="Scales">What the game makes of its scale; null for one that is as large as its file says.</param>
/// <param name="Floats">Whether it stands on the water. One whose height the file fixes does not.</param>
/// <param name="Footing">How it stands on a slope; null for one that stands upright on the ground at its middle.</param>
/// <param name="Walks">
/// Whether it is a unit that goes where one walks, as one that hovers does too, and so stands nowhere that only ships go
/// (<see cref="DeepWater"/>).
/// </param>
public sealed record TypeLimits(
    int CellsX, int CellsY, Turning Turns, ScaleLimits? Scales, Floating Floats = Floating.Never, Footing? Footing = null,
    bool Walks = false);
