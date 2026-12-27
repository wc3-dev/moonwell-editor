using System.Globalization;
using System.Text;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Terrain;

/// <summary>The shadows that Classic draws of placed things.</summary>
internal static class ThingShadows
{
    /// <summary>The shadow a type casts on the ground at a place, by the field that names its picture; null for none.</summary>
    public static CastShadow? CastBy(TypeLook? look, string field, float x, float y) =>
        look?.Text(field) is { Length: > 0 } picture && picture is not ("_" or "none")
            ? new CastShadow(x, y, Picture(Path.ChangeExtension(picture, null)))
            : null;

    /// <summary>
    /// A unit type's shadow image; null for none ("_" or nothing) or one of no size, and for a building: an ancient has one for
    /// when it walks (seen in 3.0.1).
    /// </summary>
    public static UnitShadow? Under(TypeLook look)
    {
        static bool Named(string? picture) => !string.IsNullOrWhiteSpace(picture) && picture != "_";
        if (look.Text("ushu") is not { } image || !Named(image) || Named(look.Text("ushb")))
        {
            return null;
        }

        var shadow = new UnitShadow(
            Picture(image),
            look.Number("ushx", 0f),
            look.Number("ushy", 0f),
            look.Number("ushw", 0f),
            look.Number("ushh", 0f),
            look.Number("ushr", 0f) != 0f);
        return shadow.Width > 0 && shadow.Height > 0 ? shadow : null;
    }

    /// <summary>The shadow image all items have; null without the game's file that says so.</summary>
    public static UnitShadow? OfItems(IGameFiles game)
    {
        if (game.File("Units/MiscData.txt", GraphicsMode.Sd) is not { } bytes)
        {
            return null;
        }

        var text = Encoding.UTF8.GetString(bytes);
        float[] Pair(string key) => [.. (GameText.Entry(text, "Misc", key) ?? "").Split(',').Select(Number)];
        static float Number(string part) => float.TryParse(part, CultureInfo.InvariantCulture, out var value) ? value : 0f;
        return GameText.Entry(text, "Misc", "ItemShadowFile") is { Length: > 0 } image
            && Pair("ItemShadowSize") is [> 0f and var width, > 0f and var height] && Pair("ItemShadowOffset") is [var x, var y]
                ? new UnitShadow(Picture(image), x, y, width, height, OnWater: false)
                : null;
    }

    private static string Picture(string name) => $@"ReplaceableTextures\Shadows\{name}.blp";
}
