using System.Numerics;
using System.Text;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Environment;
using War3Net.Build.Info;

namespace MoonwellEditor.TerrainRules;

/// <summary>One of the tileset's lights at noon.</summary>
/// <param name="Toward">The direction toward the light, a unit vector (x east, y north, z up).</param>
/// <param name="Color">The light's colour times its intensity: red, green and blue.</param>
/// <param name="Ambient">The light's ambient intensity: in white in Classic, in its ambient colour in HD and Definitive Edition.</param>
/// <param name="Sky">How strongly the sky lights what the sun does not, in HD and Definitive Edition; 0 in Classic.</param>
public sealed record SceneLight(float[] Toward, float[] Color, float[] Ambient, float Sky = 0);

/// <summary>The tileset's lights at noon, as World Editor shows the map (its lighting set to Noon).</summary>
/// <param name="Terrain">The terrain's light, for the ground and the cliffs.</param>
/// <param name="Units">The units' light, for every placed thing's model.</param>
/// <param name="Sky">For HD and Definitive Edition, the environment map's path; empty in Classic, or without one.</param>
/// <param name="WaterSky">The one the water mirrors.</param>
public sealed record SceneLights(SceneLight Terrain, SceneLight Units, string Sky = "", string WaterSky = "");

/// <summary>
/// The tileset's day and night lights, models the game plays over its day: World Editor's data
/// (<c>UI\WorldEditData.txt</c>) names a terrain and a unit model a tileset (<c>[TerrainLights]</c>,
/// <c>[UnitLights]</c>), each a directional light whose colour, intensity, ambient and turn are keyed over its first
/// sequence, one day from midnight. Noon is that sequence's middle. The game lights by the ambient intensity alone, in
/// white, whatever the ambient colour (measured in 3.0.1 in Classic). HD and Definitive Edition take the ambient colour
/// too, and light by an environment map as well (<c>[DayEnvironmentMap]</c>, its Default for a tileset with none), by the
/// number after the ambient intensity (read in the game's shaders, and measured in 3.0.1).
/// </summary>
public static class DayLights
{
    /// <summary>The light without the tileset's files: high in the south-west.</summary>
    public static readonly SceneLight Default = new([-0.3f, -0.35f, 0.89f], [1f, 1f, 1f], [0.3f, 0.3f, 0.3f]);

    /// <summary>
    /// The lights of a map in a graphics mode: those of the tileset its info names (World Editor's Map Options), else of its
    /// own. World Editor writes that one's into the map's script, and the game lights by it (seen in 3.0.1).
    /// </summary>
    public static SceneLights Of(MapEnvironment terrain, MapInfo? info, IGameFiles files, GraphicsMode mode) =>
        Read(TilesetOf(terrain, info), files, mode, Letter(terrain.Tileset));

    /// <summary>The letter of the tileset whose lights a map has.</summary>
    internal static string TilesetOf(MapEnvironment terrain, MapInfo? info) =>
        Letter(info is { LightEnvironment: not 0 } ? info.LightEnvironment : terrain.Tileset);

    /// <summary>
    /// The lights of a tileset (its letter, <c>L</c>) in a graphics mode, under the sky of <paramref name="land"/>, the
    /// tileset the map is made of: a map lit by another tileset's lights keeps its own's environment map (seen in 3.0.1).
    /// </summary>
    public static SceneLights Read(string tileset, IGameFiles files, GraphicsMode mode, string? land = null)
    {
        var data = files.File("UI/WorldEditData.txt", mode);
        var text = data == null ? "" : Encoding.UTF8.GetString(data);
        string? Entry(string section, string key) => GameText.Entry(text, section, key)?.Trim('"');

        SceneLight Light(string section)
        {
            var path = Entry(section, tileset);
            var model = path == null ? null : files.File(path, mode);
            return (model == null ? null : Noon(model, mode != GraphicsMode.Sd)) ?? Default;
        }

        // The data names the pictures the maps were made from; the game holds them as DDS.
        string Sky(string section)
        {
            var named = mode == GraphicsMode.Sd ? null : Entry(section, land ?? tileset) ?? Entry(section, "Default");
            var path = named == null ? "" : Path.ChangeExtension(named, ".dds");
            return path != "" && files.File(path, mode) != null ? path : "";
        }

        return new SceneLights(
            Light("TerrainLights"), Light("UnitLights"), Sky("DayEnvironmentMap"), Sky("DayWaterEnvironmentMap"));
    }

    /// <summary>
    /// The first directional light of a model file at noon, the middle of its first sequence; null for a file that is
    /// not a model or has no directional light. A light's direction is its node's turn of straight down (the light's
    /// shadows fall that way, as World Editor draws them). Keys are read as linear, their tangents left out. With
    /// <paramref name="sky"/> the ambient light has its own colour and the light its sky's strength (see
    /// <see cref="SceneLight"/>).
    /// </summary>
    public static SceneLight? Noon(byte[] mdx, bool sky = false)
    {
        if (mdx.Length < 4 || Encoding.ASCII.GetString(mdx, 0, 4) != "MDLX")
        {
            return null;
        }

        try
        {
            var version = 800;
            var noon = 0f;
            for (var at = 4; at + 8 <= mdx.Length;)
            {
                var tag = Encoding.ASCII.GetString(mdx, at, 4);
                var size = BitConverter.ToInt32(mdx, at + 4);
                var data = at + 8;
                if (size < 0 || size > mdx.Length - data)
                {
                    return null;
                }

                switch (tag)
                {
                    case "VERS":
                        version = BitConverter.ToInt32(mdx, data);
                        break;
                    case "SEQS" when size >= 88:
                        noon = (BitConverter.ToUInt32(mdx, data + 80) + BitConverter.ToUInt32(mdx, data + 84)) / 2f;
                        break;
                    case "LITE":
                        return Lights(mdx, data, data + size, version, noon, sky);
                }

                at = data + size;
            }
        }
        catch (ArgumentException)
        {
            // a chunk that runs past the end
        }

        return null;
    }

    private static string Letter(War3Net.Build.Common.Tileset tileset) => ((char)tileset).ToString();

    // The first directional light in a LITE chunk at a frame.
    private static SceneLight? Lights(byte[] mdx, int start, int end, int version, float frame, bool sky)
    {
        for (var at = start; at < end;)
        {
            var size = BitConverter.ToInt32(mdx, at);
            var node = at + 4;
            if (size <= 0 || size > end - at)
            {
                return null;
            }

            var nodeSize = BitConverter.ToInt32(mdx, node);
            if (nodeSize < 96 || nodeSize > size - 4)
            {
                return null;
            }
            var turn = Quaternion.Identity;
            foreach (var (tag, keys) in Tracks(mdx, node + 96, node + nodeSize))
            {
                if (tag == "KGRT")
                {
                    var q = At(keys, frame);
                    turn = Quaternion.Normalize(new Quaternion(q[0], q[1], q[2], q[3]));
                }
            }

            var statics = node + nodeSize;
            var type = BitConverter.ToInt32(mdx, statics);
            // Version 1800 has one number more before the attenuation and six after the ambient intensity.
            var colourAt = statics + (version > 800 ? 16 : 12);
            float Static(int index) => BitConverter.ToSingle(mdx, colourAt + index * 4);
            float[] colour = [Static(0), Static(1), Static(2)];
            var intensity = Static(3);
            float[] ambientColour = [Static(4), Static(5), Static(6)];
            var ambient = Static(7);
            foreach (var (tag, keys) in Tracks(mdx, colourAt + (version > 800 ? 14 : 8) * 4, at + size))
            {
                var value = At(keys, frame);
                switch (tag)
                {
                    case "KLAC":
                        // Keys hold blue, green and red; the static colour red, green and blue (both measured in 3.0.1).
                        colour = [value[2], value[1], value[0]];
                        break;
                    case "KLAI":
                        intensity = value[0];
                        break;
                    case "KLBC":
                        ambientColour = [value[2], value[1], value[0]];
                        break;
                    case "KLBI":
                        ambient = value[0];
                        break;
                }
            }

            if (type == 1)
            {
                var toward = Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, turn));
                return new SceneLight(
                    [toward.X, toward.Y, toward.Z],
                    colour.Select(channel => channel * intensity).ToArray(),
                    sky ? ambientColour.Select(channel => channel * ambient).ToArray() : [ambient, ambient, ambient],
                    sky && version > 800 ? Static(8) : 0f);
            }

            at += size;
        }

        return null;
    }

    // The tracks a node or light holds, each its tag and keys (frame and value); stops at a tag it does not know.
    private static List<(string Tag, List<(int Frame, float[] Value)> Keys)> Tracks(byte[] mdx, int at, int end)
    {
        var sizes = new Dictionary<string, int>
        {
            ["KGTR"] = 3, ["KGRT"] = 4, ["KGSC"] = 3, ["KLAS"] = 1, ["KLAE"] = 1, ["KLAC"] = 3, ["KLAI"] = 1,
            ["KLBC"] = 3, ["KLBI"] = 1, ["KLAV"] = 1,
        };
        var tracks = new List<(string, List<(int, float[])>)>();
        while (at + 16 <= end)
        {
            var tag = Encoding.ASCII.GetString(mdx, at, 4);
            if (!sizes.TryGetValue(tag, out var width))
            {
                break;
            }

            var count = BitConverter.ToInt32(mdx, at + 4);
            var tangents = BitConverter.ToInt32(mdx, at + 8) > 1;
            var key = at + 16;
            var keyBytes = 4 + (width * 4 * (tangents ? 3 : 1));
            if (count < 0 || count > (end - key) / keyBytes)
            {
                break;
            }

            var keys = new List<(int, float[])>();
            for (var i = 0; i < count; i++)
            {
                var value = new float[width];
                for (var j = 0; j < width; j++)
                {
                    value[j] = BitConverter.ToSingle(mdx, key + 4 + j * 4);
                }

                keys.Add((BitConverter.ToInt32(mdx, key), value));
                key += 4 + width * 4 * (tangents ? 3 : 1);
            }

            tracks.Add((tag, keys));
            at = key;
        }

        return tracks;
    }

    // A track's value at a frame: linear between the keys either side, the first or last key outside them.
    private static float[] At(List<(int Frame, float[] Value)> keys, float frame)
    {
        if (keys.Count == 0)
        {
            return [0f, 0f, 0f, 1f];
        }

        var after = keys.FindIndex(key => key.Frame >= frame);
        if (after <= 0)
        {
            return after == 0 ? keys[0].Value : keys[^1].Value;
        }

        var (from, to) = (keys[after - 1], keys[after]);
        var t = (frame - from.Frame) / Math.Max(to.Frame - from.Frame, 1);
        return from.Value.Select((value, index) => value + (to.Value[index] - value) * t).ToArray();
    }
}
