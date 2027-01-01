using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;
using Color = System.Drawing.Color;

namespace MoonwellEditor.Terrain;

/// <summary>
/// A picture of a map from above, which the core makes without a page: the mean colour of each tile, lit from the north-west, the water
/// over it, and a dot for each doodad and destructable.
/// </summary>
internal static class MapOverview
{
    // How many pixels a tile has each way: a tree is one.
    private const int TilePixels = 2;

    // How much a slope of a whole cliff level takes away or adds, and the darkest and the lightest it makes the ground.
    private const float Relief = 0.9f;
    private const float Darkest = 0.45f;
    private const float Lightest = 1.5f;

    // How much of the water's colour the shallowest has, and at which depth it has almost all of it.
    private const float ShallowPart = 0.4f;
    private const float DeepPart = 0.9f;
    private const float Deep = 160f;

    private const float Dot = 0.55f;

    private static readonly Color Blight = Color.FromArgb(74, 62, 66);

    /// <summary>A map as a PNG, north at the top.</summary>
    public static byte[] Png(TerrainState state, IGameFiles game)
    {
        var terrain = state.NeedGround().Terrain;
        return Textures.Png(Of(
            state, game, new MapRect(terrain.Left, terrain.Bottom, terrain.Right, terrain.Top), (int)terrain.Width * TilePixels, (int)terrain.Height * TilePixels));
    }

    /// <summary>A map's playable area as the minimap shows it: in the middle of a square, with black beside it.</summary>
    public static byte[] Minimap(TerrainState state, IGameFiles game)
    {
        var area = Terrain.Minimap.BoundsOf(state);
        var (size, most) = (ToolRules.MinimapSize, Math.Max(area.Right - area.Left, area.Top - area.Bottom));
        var (across, up) = (Side(area.Right - area.Left), Side(area.Top - area.Bottom));
        var picture = Of(state, game, area, across, up);
        var pixels = new byte[size * size * 4];
        var (left, top) = ((size - across) / 2, (size - up) / 2);
        for (var row = 0; row < up; row++)
        {
            Array.Copy(picture.Pixels, row * across * 4, pixels, (((row + top) * size) + left) * 4, across * 4);
        }

        return pixels;

        int Side(float length) => Math.Max((int)MathF.Round(size * length / most), 1);
    }

    /// <summary>A texture's colour as a whole; black without one.</summary>
    public static Color ColorOf(byte[]? texture)
    {
        if (texture == null || Textures.Decode(texture) is not { } image)
        {
            return Color.Black;
        }

        var (red, green, blue, all) = (0L, 0L, 0L, 0L);
        for (var at = 0; at < image.Pixels.Length; at += 4)
        {
            var alpha = image.Pixels[at + 3];
            red += image.Pixels[at] * alpha;
            green += image.Pixels[at + 1] * alpha;
            blue += image.Pixels[at + 2] * alpha;
            all += alpha;
        }

        return all == 0 ? Color.Black : Color.FromArgb((int)(red / all), (int)(green / all), (int)(blue / all));
    }

    private static Rgba Of(TerrainState state, IGameFiles game, MapRect area, int width, int height)
    {
        var terrain = state.NeedGround().Terrain;
        var (grid, columns) = (state.Grid!, (int)terrain.Width + 1);
        var tiles = terrain.TerrainTypes.Select(type => ColorOf(state.Types.AnyTexture(GameTypes.IdOf(type)))).ToList();
        var water = Color.FromArgb(Water.Of(terrain, state.Info, game, GraphicsMode.Sd).DeepMax);
        var things = Things(state, area, width, height);
        var pixels = new byte[width * height * 4];
        var half = GroundRules.TileSize / 2f;
        for (var row = 0; row < height; row++)
        {
            for (var column = 0; column < width; column++)
            {
                var x = area.Left + ((column + 0.5f) * (area.Right - area.Left) / width);
                var y = area.Top - ((row + 0.5f) * (area.Top - area.Bottom) / height);
                var (red, green, blue) = GroundAt(x, y);
                var ground = grid.GroundAt(x, y);
                var slope = (grid.GroundAt(x + half, y - half) - grid.GroundAt(x - half, y + half)) / GroundRules.TileSize;
                var light = Math.Clamp(1f + (slope * Relief), Darkest, Lightest) * (things[(row * width) + column] ? Dot : 1f);
                (red, green, blue) = (red * light, green * light, blue * light);
                if (grid.WaterAt(x, y) is { } surface)
                {
                    var part = float.Lerp(ShallowPart, DeepPart, Math.Clamp((surface - ground) / Deep, 0f, 1f));
                    (red, green, blue) = (float.Lerp(red, water.R, part), float.Lerp(green, water.G, part), float.Lerp(blue, water.B, part));
                }

                var at = ((row * width) + column) * 4;
                (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (Byte(red), Byte(green), Byte(blue), byte.MaxValue);
            }
        }

        return new Rgba(width, height, pixels);

        // The colours of the four corners around a point, as much of each as it is near.
        (float Red, float Green, float Blue) GroundAt(float x, float y)
        {
            var (across, up) = ((x - terrain.Left) / GroundRules.TileSize, (y - terrain.Bottom) / GroundRules.TileSize);
            var (column, row) = (Math.Clamp((int)across, 0, columns - 2), Math.Clamp((int)up, 0, (int)terrain.Height - 1));
            var (right, top) = (across - column, up - row);
            var (red, green, blue) = (0f, 0f, 0f);
            for (var corner = 0; corner < 4; corner++)
            {
                var (i, j) = (corner & 1, corner >> 1);
                var tile = terrain.TerrainTiles[((row + j) * columns) + column + i];
                var color = tile.IsBlighted ? Blight : tile.Texture < tiles.Count ? tiles[tile.Texture] : Color.Black;
                var part = (i == 0 ? 1f - right : right) * (j == 0 ? 1f - top : top);
                (red, green, blue) = (red + (color.R * part), green + (color.G * part), blue + (color.B * part));
            }

            return (red, green, blue);
        }

        static byte Byte(float value) => (byte)Math.Clamp(MathF.Round(value), 0f, 255f);
    }

    // Which pixels have a doodad or a destructable on them.
    private static bool[] Things(TerrainState state, MapRect area, int width, int height)
    {
        var dots = new bool[width * height];
        foreach (var place in state.Things.All.Values.OfType<DoodadData>().Select(ThingEdits.PlaceOf))
        {
            var column = (int)MathF.Floor((place.X - area.Left) / (area.Right - area.Left) * width);
            var row = (int)MathF.Floor((area.Top - place.Y) / (area.Top - area.Bottom) * height);
            if (column >= 0 && row >= 0 && column < width && row < height)
            {
                dots[(row * width) + column] = true;
            }
        }

        return dots;
    }
}
