using System.Globalization;
using MoonwellEditor.Files.Game;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.IO.Slk;

namespace MoonwellEditor.TerrainRules;

/// <summary>How the tileset's water looks, from <c>TerrainArt\Water.slk</c>, and the map's own settings for it.</summary>
/// <param name="Texture">
/// The water texture's path without its frame number: <c>ReplaceableTextures\Water\Water</c>, or that in the tileset's own
/// module of the game's files, <c>_Tilesets/I.w3mod:ReplaceableTextures\Water\Water</c>.
/// </param>
/// <param name="Frames">How many frames the texture has (<c>Water00</c> to <c>Water44</c>).</param>
/// <param name="ShallowMin">The shallowest water's colour, 0xAARRGGBB.</param>
/// <param name="ShallowMax">The colour where shallow water ends, 0xAARRGGBB.</param>
/// <param name="DeepMin">The colour where deep water begins, 0xAARRGGBB.</param>
/// <param name="DeepMax">The deepest water's colour, 0xAARRGGBB.</param>
/// <param name="Rate">How many of its frames it plays a second (<c>texRate</c>).</param>
/// <param name="Shore">The foam along its shore; null without the models' names.</param>
/// <param name="Lit">
/// Whether Classic lights it (<c>lighting</c>): not Felwood's, Dungeon's and Underground's, which keep their colours.
/// </param>
/// <param name="Hd">How Reforged and Definitive Edition draw it; null for their defaults.</param>
/// <param name="Tint">The map's water colour, which tints those four, 0xAARRGGBB; white without one.</param>
public sealed record WaterLook(
    string Texture,
    int Frames,
    int ShallowMin,
    int ShallowMax,
    int DeepMin,
    int DeepMax,
    float Rate = 15,
    ShoreLook? Shore = null,
    bool Lit = true,
    HdWater? Hd = null,
    int Tint = -1);

/// <summary>The map's HD water settings (World Editor's Map Options), which Reforged and Definitive Edition draw water by.</summary>
/// <param name="MinOpacity">How much of its own colour it has at the shore, 0 to 1.</param>
/// <param name="MaxOpacity">How much in the deep, 0 to 1.</param>
/// <param name="Reflectivity">How much of the sky it mirrors, 0 to 1.</param>
/// <param name="Emissivity">How much light of its own it gives, 0 to 1.</param>
/// <param name="EdgeSoftness">How deep it is where its edge ends, in parts of the depth the game counts by.</param>
/// <param name="Waves">How strong its waves' slopes are, 0 to 1.</param>
/// <param name="Mirror">How bright the sky it mirrors is, 0 to 1.</param>
/// <param name="Rise">How far its waves lift its surface, in world units.</param>
/// <param name="Color">Its colour instead of its picture's, 0xRRGGBB; null for the picture's.</param>
public sealed record HdWater(
    float MinOpacity,
    float MaxOpacity,
    float Reflectivity,
    float Emissivity,
    float EdgeSoftness,
    float Waves,
    float Mirror,
    float Rise,
    int? Color);

/// <summary>The models the game lays along the water's shore, particle emitters all.</summary>
/// <param name="Straight">The model for a tile the shore runs straight through (<c>shoreSFile</c>).</param>
/// <param name="Inside">The model for a corner of water between land (<c>shoreICFile</c>).</param>
/// <param name="Outside">The model for a corner of land between water (<c>shoreOCFile</c>).</param>
public sealed record ShoreLook(string Straight, string Inside, string Outside);

/// <summary>Where a map's water is.</summary>
/// <param name="Height">The height it stands at where its own height is 0 (the row's <c>height</c> × 128).</param>
/// <param name="Impassable">Whether nothing goes in it: Outland's is an abyss (the row's <c>impassable</c>).</param>
public readonly record struct MapWater(float Height, bool Impassable = false);

/// <summary>A map's water, from the row <c>TerrainArt\Water.slk</c> has for its tileset's shallow water.</summary>
public static class Water
{
    private const string TablePath = "TerrainArt/Water.slk";

    // World Editor fills in the HD water settings since this format of the info file (3.0).
    private const int HdSettingsSince = 39;

    /// <summary>How a map's water looks in a graphics mode.</summary>
    public static WaterLook Of(MapEnvironment terrain, MapInfo? info, IGameFiles files, GraphicsMode mode)
    {
        var row = Row(terrain, files, mode);
        int Colour(string prefix)
        {
            int Part(string channel) => Math.Clamp((int)Number(row, prefix + channel, 255f), 0, 255);
            return (Part("_A") << 24) | (Part("_R") << 16) | (Part("_G") << 8) | Part("_B");
        }

        return new WaterLook(
            Texture(terrain, row, files),
            (int)Number(row, "numTex", 1f),
            Colour("Smin"),
            Colour("Smax"),
            Colour("Dmin"),
            Colour("Dmax"),
            Number(row, "texRate", 15f),
            Shore(row),
            Number(row, "lighting", 1f) != 0,
            LookOf(info).Hd,
            LookOf(info).Tint);
    }

    /// <summary>What a map's info says of its water: the settings of Reforged's, null where it has none, and the tint, 0xAARRGGBB.</summary>
    public static (HdWater? Hd, int Tint) LookOf(MapInfo? info) => (
        HdOf(info), info != null && info.MapFlags.HasFlag(MapFlags.HasWaterTintingColor) ? info.WaterTintingColor.ToArgb() : -1);

    /// <summary>Where a map's water is.</summary>
    public static MapWater On(MapEnvironment terrain, IGameFiles files)
    {
        var row = Row(terrain, files, GraphicsMode.Sd);
        return new MapWater(Number(row, "height", -0.7f) * 128f, Number(row, "impassable", 0) != 0);
    }

    // The tileset's shallow water: a row of the table a graphics mode has of its own, whose colours are others, else of
    // Classic's.
    private static IReadOnlyDictionary<string, string> Row(MapEnvironment terrain, IGameFiles files, GraphicsMode mode)
    {
        var id = (char)terrain.Tileset + "Sha";
        var own = mode == GraphicsMode.Sd || files.Game.File(TablePath, mode) is not { } bytes ? null : Row(bytes, id);
        return own ?? (files.Table(TablePath) ?? []).FirstOrDefault(row => row.Id == id)?.Columns ?? new Dictionary<string, string>();
    }

    // The row of a SYLK table whose first column is `id`, by its columns' names; null without it.
    private static Dictionary<string, string>? Row(byte[] table, string id)
    {
        SylkTable sylk;
        try
        {
            using var stream = new MemoryStream(table);
            sylk = new SylkParser(keepText: true).Parse(stream);
        }
        catch (Exception exception) when (exception is InvalidDataException or FormatException or ArgumentException)
        {
            return null;
        }

        string Cell(int x, int y) => sylk[x, y]?.ToString()?.Trim() ?? "";
        var at = Enumerable.Range(1, Math.Max(sylk.Rows, 1)).FirstOrDefault(y => Cell(0, y) == id);
        return at == 0
            ? null
            : Enumerable.Range(0, sylk.Columns).Where(x => Cell(x, 0) != "").DistinctBy(x => Cell(x, 0))
                .ToDictionary(x => Cell(x, 0), x => Cell(x, at));
    }

    private static HdWater? HdOf(MapInfo? info) => info == null || (int)info.FormatVersion < HdSettingsSince
        ? null
        : new HdWater(
            info.HDWaterMinOpacity / 100f,
            info.HDWaterMaxOpacity / 100f,
            info.HDWaterReflectivity / 100f,
            info.HDWaterEmissivity / 100f,
            info.HDWaterEdgeSoftness / 100f,
            info.HDWaterWavesNormalMapStrength / 100f,
            info.HDWaterEnvmapReflectivity / 100f,
            info.HDWaterWavesVertexDisplacement,
            info.HDWaterOverrideColor.A == 0 ? null : info.HDWaterOverrideColor.ToArgb() & 0xFFFFFF);

    // Ten tilesets, Icecrown among them, have pictures of their own under the common name, in their module of the game's
    // files, which the game shows in Classic. A picture the map imports by the common name goes before both (each seen in
    // 3.0.1).
    private static string Texture(MapEnvironment terrain, IReadOnlyDictionary<string, string> row, IGameFiles files)
    {
        const string first = "00.blp";
        var common = row.GetValueOrDefault("texFile", "");
        return common != "" && OwnOf(terrain, common + first, files) is { } own ? own[..^first.Length] : common;
    }

    // Each model is in a folder of its name, its first variation (every row has one).
    private static ShoreLook? Shore(IReadOnlyDictionary<string, string> row)
    {
        var folder = row.GetValueOrDefault("shoreDir", "");
        string Model(string column) => row.GetValueOrDefault(column, "") is { Length: > 0 } name ? $@"{folder}\{name}\{name}0.mdx" : "";
        return folder == "" ? null : new ShoreLook(Model("shoreSFile"), Model("shoreICFile"), Model("shoreOCFile"));
    }

    // The picture a tileset has of its own under a common name; null when it has none, or the map imports that one.
    private static string? OwnOf(MapEnvironment terrain, string picture, IGameFiles files)
    {
        var own = $"_Tilesets/{(char)terrain.Tileset}.w3mod:{picture}";
        return !files.IsMaps(picture) && files.File(own, GraphicsMode.Sd) != null ? own : null;
    }

    private static float Number(IReadOnlyDictionary<string, string> row, string column, float fallback) =>
        float.TryParse(row.GetValueOrDefault(column), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
}
