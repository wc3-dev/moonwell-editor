namespace MoonwellEditor.TerrainRules;

/// <summary>What a ground brush does to the corners under it.</summary>
public enum GroundTool
{
    /// <summary>Gives the corners a tile.</summary>
    Paint,

    /// <summary>Raises the ground, most in the brush's middle.</summary>
    Raise,

    /// <summary>Lowers the ground, most in the brush's middle.</summary>
    Lower,

    /// <summary>Brings the ground to the height where the stroke began.</summary>
    Plateau,

    /// <summary>Evens the ground out toward its neighbours' height.</summary>
    Smooth,

    /// <summary>Moves the ground away from its neighbours' height: a smooth turned round.</summary>
    Roughen,

    /// <summary>Raises or lowers each corner by chance, up to the brush's strength in its middle.</summary>
    Noise,

    /// <summary>Lays the tileset's blight on the corners.</summary>
    Blight,

    /// <summary>Takes the blight off the corners.</summary>
    BlightRemove,

    /// <summary>Marks the corners as boundary: nothing walks, flies or builds there.</summary>
    Boundary,

    /// <summary>Takes the boundary mark off the corners.</summary>
    BoundaryRemove,

    /// <summary>Makes the corners two cliff levels higher than where the stroke began, in the cliff type chosen.</summary>
    CliffUpTwo,

    /// <summary>Makes the corners a cliff level higher than where the stroke began, in the cliff type chosen.</summary>
    CliffUp,

    /// <summary>Makes the corners a cliff level lower than where the stroke began, in the cliff type chosen.</summary>
    CliffDown,

    /// <summary>Makes the corners two cliff levels lower than where the stroke began, in the cliff type chosen.</summary>
    CliffDownTwo,

    /// <summary>Brings the corners to the cliff level where the stroke began, in the cliff type chosen.</summary>
    CliffLevel,

    /// <summary>Flags the corners as a ramp's: three rows across a cliff of one level make a ramp up it.</summary>
    Ramp,

    /// <summary>
    /// Makes the corners shallow water: a cliff level down, under water standing as World Editor's does below the
    /// ground where the stroke began (38.4 deep there).
    /// </summary>
    ShallowWater,

    /// <summary>Makes the corners deep water: two cliff levels down, under the same water (166.4 deep there).</summary>
    DeepWater,
}

/// <summary>A brush's outline.</summary>
public enum BrushShape
{
    /// <summary>A round brush.</summary>
    Circle,

    /// <summary>A square brush.</summary>
    Square,
}

/// <summary>A ground brush.</summary>
/// <param name="Shape">Its outline.</param>
/// <param name="Size">1 to 8, as World Editor's: 2 × size − 1 corners across.</param>
/// <param name="Strength">
/// How far a raise, a lower or noise moves the ground in the brush's middle at each step, in game units.
/// </param>
public sealed record Brush(BrushShape Shape, int Size, float Strength);

/// <summary>What the steps of one stroke share, worked out where it began.</summary>
/// <param name="Texture">The tile the corners get: its number in the map's list; -1 to leave their tiles.</param>
/// <param name="Plateau">The corner's height where the stroke began: what a plateau brings the corners to.</param>
/// <param name="Level">
/// The cliff level the stroke began on; in water, the land's: the water's height above the corner's, + 2.
/// </param>
/// <param name="CliffType">The cliff type a cliff tool gives the corners: its number in the map's list.</param>
/// <param name="KeepWater">Whether a cliff tool leaves the corners' water as it is; else it takes the water away.</param>
public sealed record StrokeStart(int Texture, float Plateau, int Level, int CliffType, bool KeepWater = false);
