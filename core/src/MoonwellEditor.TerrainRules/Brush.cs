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

    /// <summary>Evens the ground out toward its neighbours' height, as much under all of the brush.</summary>
    Smooth,

    /// <summary>
    /// World Editor's smooth turned round: moves the ground away from the height it has with no hills, by a part of its neighbours'
    /// height.
    /// </summary>
    Roughen,

    /// <summary>Raises or lowers each corner by chance, up to 64 units with any brush.</summary>
    Noise,

    /// <summary>Lays the tileset's blight on the corners, and rough dirt under it and here and there around it.</summary>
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

    /// <summary>
    /// Makes a ramp where the cliff under the mouse is a level high: a line of three corners down from its edge, or three by three at
    /// a corner of it, with a brush of any size.
    /// </summary>
    Ramp,

    /// <summary>
    /// Makes the corners shallow water: a cliff level down, under water standing as World Editor's does below the
    /// ground where the stroke began (38.4 deep there), or as high as the water it began in. Not on land that has no level below it
    /// (<see cref="GroundTools.IsTooLow"/>).
    /// </summary>
    ShallowWater,

    /// <summary>Makes the corners deep water: two cliff levels down, under the same water (166.4 deep there). Not on land below level 2.</summary>
    DeepWater,
}

/// <summary>A brush's outline.</summary>
public enum BrushShape
{
    /// <summary>A round brush, whose corners are those in a true circle.</summary>
    Circle,

    /// <summary>A square brush.</summary>
    Square,

    /// <summary>World Editor's round brush, which has half a tile less all around, and a corner alone at each of its four ends.</summary>
    WorldEditorCircle,
}

/// <summary>A ground brush.</summary>
/// <param name="Shape">Its outline.</param>
/// <param name="Size">1 to 8, as World Editor's: 2 × size − 1 corners across.</param>
/// <param name="Strength">How strong a raise, a lower or noise is: 1 for World Editor's, 2 for twice as strong.</param>
public sealed record Brush(BrushShape Shape, int Size, float Strength);

/// <summary>What the steps of one stroke share, worked out where it began.</summary>
/// <param name="Texture">The tile the corners get: its number in the map's list; -1 to leave their tiles.</param>
/// <param name="Plateau">The corner's height where the stroke began: what a plateau brings the corners to.</param>
/// <param name="Level">
/// The cliff level the stroke began on; in water, that of the land around it (<see cref="GroundTools.StartAt"/>).
/// </param>
/// <param name="CliffType">The cliff type a cliff tool gives the corners: its number in the map's list.</param>
/// <param name="KeepWater">Whether a cliff tool leaves the corners' water as it is; else it takes the water away.</param>
/// <param name="BlightTile">The tile blight lays under and around itself: its number in the map's list; -1 for none.</param>
/// <param name="Water">The height of the water the stroke began in, as its corner has it; null for one begun on land.</param>
public sealed record StrokeStart(
    int Texture, float Plateau, int Level, int CliffType, bool KeepWater = false, int BlightTile = -1, float? Water = null);
