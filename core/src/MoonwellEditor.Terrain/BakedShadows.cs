using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;

namespace MoonwellEditor.Terrain;

/// <summary>A shadow that a building or a destructable casts on the ground in Classic.</summary>
/// <param name="X">Where what casts it stands.</param>
/// <param name="Y">Where what casts it stands.</param>
/// <param name="Picture">Its picture's path: a pixel a quarter tile, in shadow where it is not see-through, the red one at the place.</param>
internal sealed record CastShadow(float X, float Y, string Picture);

/// <summary>
/// The shadows on the ground, a byte a quarter tile: those World Editor bakes, and in Classic those that the game adds for the
/// map's buildings, gates and trees (seen in 3.0.1).
/// </summary>
internal static class BakedShadows
{
    /// <summary>
    /// The map's own shadows with the ones cast added. <paramref name="baked"/> is <c>war3map.shd</c>; without it, or with one of
    /// another size, nothing else is in shadow.
    /// </summary>
    public static byte[] With(byte[]? baked, TerrainGrid grid, IReadOnlyList<CastShadow> cast, TypeLooks looks)
    {
        const float Quarter = 32f;
        var (across, up) = ((grid.Columns - 1) * GroundRules.QuartersAcross, (grid.Rows - 1) * GroundRules.QuartersAcross);
        var shadows = baked?.Length == across * up ? (byte[])baked.Clone() : new byte[across * up];
        foreach (var (x, y, path) in cast)
        {
            if (looks.PictureAt(path) is not { } picture)
            {
                continue;
            }

            var place = PlaceIn(picture);
            var left = (int)MathF.Floor((x - grid.Left) / Quarter) - place.X;
            var top = (int)MathF.Floor((y - grid.Bottom) / Quarter) + place.Y;
            for (var pixel = 0; pixel < picture.Width * picture.Height; pixel++)
            {
                var (column, row) = (left + (pixel % picture.Width), top - (pixel / picture.Width));
                if (picture.Pixels[(pixel * 4) + 3] > 127 && column >= 0 && column < across && row >= 0 && row < up)
                {
                    shadows[(row * across) + column] = 255;
                }
            }
        }

        return shadows;
    }

    /// <summary>The corners round the tiles a cast shadow can be on; null for one without a picture.</summary>
    public static TileRect? AreaOf(CastShadow cast, Ground ground, TypeLooks looks)
    {
        if (looks.PictureAt(cast.Picture) is not { } picture)
        {
            return null;
        }

        var (column, row) = ground.TileAt(cast.X, cast.Y);
        var reach = ReachOf(picture);
        return new TileRect(column - reach, row - reach, column + 1 + reach, row + 1 + reach);
    }

    /// <summary>How many tiles away from the one it stands on something casts a shadow; null when it has none.</summary>
    public static int? ReachOf(CastShadow cast, TypeLooks looks) => looks.PictureAt(cast.Picture) is { } picture ? ReachOf(picture) : null;

    // The red pixel can be at any edge.
    private static int ReachOf(Rgba picture) => (Math.Max(picture.Width, picture.Height) / GroundRules.QuartersAcross) + 1;

    // The red pixel; the middle one without it.
    private static (int X, int Y) PlaceIn(Rgba picture)
    {
        for (var pixel = 0; pixel < picture.Width * picture.Height; pixel++)
        {
            if (picture.Pixels[pixel * 4] > 200 && picture.Pixels[(pixel * 4) + 1] < 60 && picture.Pixels[(pixel * 4) + 3] > 127)
            {
                return (pixel % picture.Width, pixel / picture.Width);
            }
        }

        return (picture.Width / 2, picture.Height / 2);
    }
}
