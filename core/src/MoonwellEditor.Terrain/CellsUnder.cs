using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The cells of the map's pathing that a thing covers, by column and row: those of its pathing texture, or of the square around a unit's
/// or an item's circle, or the one that it stands in.
/// </summary>
internal static class CellsUnder
{
    // Units that stand right beside each other come this near by the digits of their places alone, as when they are turned together.
    public const float Touching = 0.05f;

    // The facing at which a texture is not turned.
    public const float Unturned = 1.5f * MathF.PI;

    /// <summary>All that a thing covers, off the map too.</summary>
    public static IEnumerable<(int X, int Y)> Of(PlacedThing thing, MapEnvironment terrain)
    {
        if (thing.Body is not { Across: > 0 } body)
        {
            var (left, bottom, right, top) = SquareOf(thing, terrain);
            return
                from y in Enumerable.Range(bottom, top - bottom + 1)
                from x in Enumerable.Range(left, right - left + 1)
                select (x, y);
        }

        var lie = Lie(thing, terrain);
        return
            from y in Enumerable.Range(lie.Bottom, lie.Up)
            from x in Enumerable.Range(lie.Left, lie.Across)
            where On(lie, body, x, y) != '0'
            select (x, y);
    }

    /// <summary>
    /// The first and the last column and row of the square around a thing's circle. World Editor goes by that where the circle comes near
    /// a cell slantwise: a unit that reaches 48 is refused 47 off along both axes, and taken at 52 (tried in 3.0.1, 2026-12-30).
    /// </summary>
    public static (int Left, int Bottom, int Right, int Top) SquareOf(PlacedThing thing, MapEnvironment terrain)
    {
        var (x, y) = (thing.X - terrain.Left, thing.Y - terrain.Bottom);
        var reach = MathF.Max((thing.Body?.Radius ?? 0) - Touching, 0);
        return (At(x - reach), At(y - reach), At(x + reach), At(y + reach));

        static int At(float place) => (int)MathF.Floor(place / PathingRules.CellSize);
    }

    /// <summary>How a thing's texture lies; a building's the same whichever way it faces.</summary>
    public static PictureLie Lie(PlacedThing thing, MapEnvironment terrain) =>
        Lie(thing.X, thing.Y, thing.Body!, thing.Kind == ThingKind.Unit ? Unturned : thing.Facing, terrain);

    /// <summary>How a texture lies at a place.</summary>
    public static PictureLie Lie(float x, float y, Body body, float facing, MapEnvironment terrain) =>
        PictureLie.Of(body.Across, body.Up, x - terrain.Left, y - terrain.Bottom, facing);

    /// <summary>What a texture has on one of the cells it lies on.</summary>
    public static char On(PictureLie lie, Body body, int x, int y)
    {
        var (column, row) = lie.PixelAt(x, y);
        return body.Cells[(row * body.Across) + column];
    }
}
