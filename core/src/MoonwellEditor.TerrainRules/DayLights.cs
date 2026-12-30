using System.Numerics;
using System.Text;
using Moonwell.ModelFiles;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;

namespace MoonwellEditor.TerrainRules;

/// <summary>One of a map's lights at an hour of the day.</summary>
/// <param name="Toward">The direction toward the light, a unit vector (x east, y north, z up).</param>
/// <param name="Color">The light's colour times its intensity: red, green and blue.</param>
/// <param name="Ambient">The light's ambient intensity: in white in Classic, in its ambient colour in HD and Definitive Edition.</param>
/// <param name="Sky">
/// How strongly the sky lights what the sun does not, in HD and Definitive Edition, which is the light's shadow intensity; 0 in
/// Classic.
/// </param>
public sealed record SceneLight(float[] Toward, float[] Color, float[] Ambient, float Sky = 0);

/// <summary>A map's lights at an hour of the day.</summary>
/// <param name="Terrain">The terrain's light, for the ground and the cliffs.</param>
/// <param name="Units">The units' light, for every placed thing's model.</param>
/// <param name="Sky">For HD and Definitive Edition, the path of the day's environment map; empty in Classic, or without one.</param>
/// <param name="WaterSky">The one the water mirrors by day.</param>
/// <param name="NightSky">The night's environment map.</param>
/// <param name="NightWaterSky">The one the water mirrors at night.</param>
/// <param name="Night">How much of the night's there is, 0 to 1; the rest is the day's.</param>
public sealed record SceneLights(
    SceneLight Terrain,
    SceneLight Units,
    string Sky = "",
    string WaterSky = "",
    string NightSky = "",
    string NightWaterSky = "",
    float Night = 0);

/// <summary>The models of the lights a map has of its own, made in World Editor's Light Editor or in this one's.</summary>
/// <param name="Terrain">The terrain's; null where the map has the tileset's.</param>
/// <param name="Units">The units'; null where the map has the tileset's.</param>
public sealed record OwnLights(byte[]? Terrain, byte[]? Units)
{
    /// <summary>Those of a map with none.</summary>
    public static readonly OwnLights None = new(null, null);
}

/// <summary>What a day and night light lights.</summary>
public enum LightKind
{
    /// <summary>The ground and the cliffs.</summary>
    Terrain,

    /// <summary>Every placed thing.</summary>
    Units,
}

/// <summary>
/// A map's day and night lights, models the game plays over its day: the map's own, else its tileset's. World Editor's data
/// (<c>UI\WorldEditData.txt</c>) names a terrain and a unit model a tileset (<c>[TerrainLights]</c>,
/// <c>[UnitLights]</c>), each a directional light whose colour, intensity, ambient and turn are keyed over its first
/// sequence, one day from midnight (<see cref="LightDay"/>). The game lights by the ambient intensity alone, in
/// white, whatever the ambient colour (measured in 3.0.1 in Classic). HD and Definitive Edition take the ambient colour
/// too, and light by an environment map as well (<c>[DayEnvironmentMap]</c> and <c>[NightEnvironmentMap]</c>, the Default for a
/// tileset with none), by the number after the ambient intensity, the shadow intensity (read in the game's shaders, and measured
/// in 3.0.1).
/// </summary>
public static class DayLights
{
    /// <summary>The hour World Editor shows a map at, which its data calls Noon.</summary>
    public const float Noon = 12;

    /// <summary>World Editor's data, which name the lights.</summary>
    public const string DataFile = "UI/WorldEditData.txt";

    // From when to when the game has day: its units sleep and see less far outside it.
    private const float Dawn = 6;
    private const float Dusk = 18;

    // How many hours before each the one sky starts to go over into the other: a tenth of the day (measured in 3.0.1 in Definitive
    // Edition).
    private const float SkyTurns = 2.4f;

    /// <summary>The light without the tileset's files: high in the south-west.</summary>
    public static readonly SceneLight Default = new([-0.3f, -0.35f, 0.89f], [1f, 1f, 1f], [0.3f, 0.3f, 0.3f]);

    /// <summary>
    /// The lights of a map in a graphics mode: its own, else those of the tileset that lights it (<see cref="TilesetOf"/>). World Editor
    /// writes that one's into the map's script, and the game lights by it (seen in 3.0.1).
    /// </summary>
    public static SceneLights Of(
        MapEnvironment terrain, MapInfo? info, IGameFiles files, GraphicsMode mode, float hour = Noon, OwnLights? own = null) =>
        Read(TilesetOf(terrain, info), files, mode, Letter(terrain.Tileset), hour, own);

    /// <summary>
    /// The lights of a tileset (its letter, <c>L</c>) in a graphics mode, under the sky of <paramref name="land"/>, the
    /// tileset the map is made of: a map lit by another tileset's lights keeps its own's environment map (seen in 3.0.1).
    /// </summary>
    public static SceneLights Read(
        string tileset, IGameFiles files, GraphicsMode mode, string? land = null, float hour = Noon, OwnLights? own = null)
    {
        var data = DataIn(files, mode);

        // The game takes the model a map has of its own in every mode as it is.
        SceneLight Light(LightKind kind, byte[]? model) =>
            (model ?? Stock(data, tileset, kind, files, mode)) is { } file
                ? At(file, hour, mode != GraphicsMode.Sd) ?? Default
                : Default;

        // The data names the pictures the maps were made from; the game holds them as DDS.
        string Sky(string section)
        {
            var named = mode == GraphicsMode.Sd
                ? null
                : Entry(data, section, land ?? tileset) ?? Entry(data, section, "Default");
            var path = named == null ? "" : Path.ChangeExtension(named, ".dds");
            return path != "" && files.Has(path, mode) ? path : "";
        }

        return new SceneLights(
            Light(LightKind.Terrain, own?.Terrain),
            Light(LightKind.Units, own?.Units),
            Sky("DayEnvironmentMap"),
            Sky("DayWaterEnvironmentMap"),
            Sky("NightEnvironmentMap"),
            Sky("NightWaterEnvironmentMap"),
            mode == GraphicsMode.Sd ? 0 : NightAt(hour));
    }

    // How much of the night's sky there is: evenly less until dawn, and evenly more until dusk.
    private static float NightAt(float hour) => hour switch
    {
        < Dawn => Math.Min((Dawn - hour) / SkyTurns, 1),
        < Dusk => Math.Max(1 - ((Dusk - hour) / SkyTurns), 0),
        _ => 1,
    };

    /// <summary>The model of a tileset's light in a graphics mode; null without its files.</summary>
    public static byte[]? Stock(string tileset, LightKind kind, IGameFiles files, GraphicsMode mode) =>
        Stock(DataIn(files, mode), tileset, kind, files, mode);

    /// <summary>The path of that model; null when the data name none.</summary>
    public static string? StockPath(string tileset, LightKind kind, IGameFiles files, GraphicsMode mode) =>
        Entry(DataIn(files, mode), SectionOf(kind), tileset);

    /// <summary>
    /// The game's different lights, each a pair for the terrain and the units: its name, which the game's files give it, and the
    /// letter of a tileset that has it. Most tilesets share one.
    /// </summary>
    public static IReadOnlyList<(string Name, string Tileset)> StockLights(IGameFiles files, GraphicsMode mode)
    {
        var data = DataIn(files, mode);
        return
        [
            .. Enum.GetValues<Tileset>()
                .Select(tileset => (Tileset: Letter(tileset), Path: Entry(data, SectionOf(LightKind.Terrain), Letter(tileset))))
                .Where(light => light.Path != null)
                .Select(light => (Name: NameOf(light.Path!), light.Tileset))
                .DistinctBy(light => light.Name)
                .OrderBy(light => light.Name, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// The first directional light of a model file at an hour of the day; null for a file that is not a model or has no
    /// directional light. With <paramref name="sky"/> the ambient light has its own colour and the light its sky's strength (see
    /// <see cref="SceneLight"/>).
    /// </summary>
    public static SceneLight? At(byte[] file, float hour, bool sky = false)
    {
        if (LightDay.Read(file) is not { } model
            || model.Lights.FirstOrDefault(each => each.Type == LightType.Directional) is not { } light)
        {
            return null;
        }

        var time = LightDay.TimeAt(model, hour);
        var intensity = Number(light.Intensity, 1);
        var ambient = Number(light.AmbIntensity, 0);
        return new SceneLight(
            TowardOf(LightDay.At(light.Rotation, time)),
            [.. Color(light.Color).Select(channel => channel * intensity)],
            sky ? [.. Color(light.AmbColor).Select(channel => channel * ambient)] : [ambient, ambient, ambient],
            sky ? Number(light.ShadowIntensity, 0) : 0);

        float Number(LightValue value, float none) => LightDay.At(value, time) is [var number] ? number : none;

        // A model has its colours blue first (measured in 3.0.1).
        float[] Color(LightValue value) => LightDay.At(value, time) is [var blue, var green, var red] ? [red, green, blue] : [1, 1, 1];
    }

    /// <summary>
    /// The direction toward a light by its node's turn, which turns straight up there: the light's shadows fall the other way, as
    /// World Editor draws them. Straight up for a light without one.
    /// </summary>
    public static float[] TowardOf(float[]? turn)
    {
        if (turn is not [var x, var y, var z, var w])
        {
            return [0, 0, 1];
        }

        var toward = Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, Quaternion.Normalize(new Quaternion(x, y, z, w))));
        return [toward.X, toward.Y, toward.Z];
    }

    /// <summary>
    /// The letter of the tileset whose lights a map has when it has none of its own, as its script has them: the one that its info names
    /// for that (World Editor's Map Options), else the info's own. Only without an info it is the ground's.
    /// </summary>
    /// <param name="terrain">The map's ground; null when it has none or it cannot be read.</param>
    /// <param name="info">The map's info; null when it has none or it cannot be read.</param>
    public static string TilesetOf(MapEnvironment? terrain, MapInfo? info) => Letter(info switch
    {
        { LightEnvironment: not 0 } => info.LightEnvironment,
        { Tileset: not 0 } => info.Tileset,
        _ => terrain?.Tileset ?? Tileset.LordaeronSummer,
    });

    private static string Letter(Tileset tileset) => ((char)tileset).ToString();

    private static string SectionOf(LightKind kind) => kind == LightKind.Terrain ? "TerrainLights" : "UnitLights";

    private static string DataIn(IGameFiles files, GraphicsMode mode) =>
        files.File(DataFile, mode) is { } data ? Encoding.UTF8.GetString(data) : "";

    private static string? Entry(string data, string section, string key) => GameText.Entry(data, section, key)?.Trim('"');

    private static byte[]? Stock(string data, string tileset, LightKind kind, IGameFiles files, GraphicsMode mode) =>
        Entry(data, SectionOf(kind), tileset) is { } path ? files.File(path, mode) : null;

    // Environment\DNC\DNCLordaeron\DNCLordaeronTerrain\DNCLordaeronTerrain.mdl is Lordaeron's.
    private static string NameOf(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path.Replace('\\', '/'));
        name = name.StartsWith("DNC", StringComparison.OrdinalIgnoreCase) ? name[3..] : name;
        return name.EndsWith("Terrain", StringComparison.OrdinalIgnoreCase) ? name[..^"Terrain".Length] : name;
    }
}
