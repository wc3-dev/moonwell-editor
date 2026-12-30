namespace MoonwellEditor.Terrain;

/// <summary>What both sides know of the things placed on a map.</summary>
public static class ThingRules
{
    /// <summary>The type a player's start location is of.</summary>
    public static string StartLocation => "sloc";

    /// <summary>The type that stands for a unit picked by chance when the game starts.</summary>
    public static string RandomUnit => "uDNR";

    /// <summary>The type that stands for a building picked by chance when the game starts.</summary>
    public static string RandomBuilding => "bDNR";

    /// <summary>The type that stands for an item picked by chance when the game starts.</summary>
    public static string RandomItem => "iDNR";

    /// <summary>The gold mine's type.</summary>
    public static string GoldMine => "ngol";

    /// <summary>
    /// World Editor's model for a type that neither the map nor the game has and for one without a model: a checkered box. It
    /// stands see-through over a thing whose own model shows nothing, too.
    /// </summary>
    public static string UnknownModel => @"Objects\InvalidObject\InvalidObject.mdl";

    /// <summary>The least a doodad's or destructable's scale can be, along each axis.</summary>
    public static float LeastScale => 0.1f;

    /// <summary>The most it can be.</summary>
    public static float MostScale => 10f;

    /// <summary>How far apart the places are that a type with a pathing texture keeps to.</summary>
    public static int Grid => 64;

    /// <summary>The facing a new thing has, in degrees counter-clockwise from east.</summary>
    public static int Facing => 270;

    /// <summary>How many items a unit can carry.</summary>
    public static int ItemSlots => 6;
}
