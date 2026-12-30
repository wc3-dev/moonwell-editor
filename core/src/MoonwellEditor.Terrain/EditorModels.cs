namespace MoonwellEditor.Terrain;

/// <summary>
/// World Editor's own models, which it draws what has no model with (<c>UI\WorldEditData.txt</c>, <c>[WorldEditArt]</c>), and
/// how large those are that stand for a type picked by chance (<c>[TerrainEditor]</c>). That of a type without a model is among
/// the <see cref="ThingRules"/>.
/// </summary>
internal static class EditorModels
{
    /// <summary>A player's start location, in the player's colour.</summary>
    public const string StartLocation = @"Objects\StartLocation\StartLocation.mdl";

    /// <summary>A type picked by chance when the game starts.</summary>
    public const string Random = @"Objects\RandomObject\RandomObject.mdl";

    /// <summary>A random type's scale and that of its selection circle; null for any other type.</summary>
    public static (float Scale, float Circle)? OfRandom(string id) =>
        id == ThingRules.RandomUnit ? (2.5f, 1f)
        : id == ThingRules.RandomBuilding ? (5f, 2f)
        : id == ThingRules.RandomItem ? (1.5f, 1f)
        : null;
}
