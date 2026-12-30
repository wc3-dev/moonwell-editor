using System.Text;
using War3Net.Build.Common;
using War3Net.Build.Info;

namespace MoonwellEditor.TerrainRules.Tests;

public sealed class DayLightsTests
{
    [InstallFact]
    public void Classic_Lordaeron_noon_is_the_sun_from_the_south_west()
    {
        var files = TestGame.Files;

        var lights = DayLights.Read("L", files, GraphicsMode.Sd);

        // FDirectSun's one rotation turns straight up toward the south-west, 38 degrees above the ground.
        Near([-0.6755f, -0.4058f, 0.6157f], lights.Terrain.Toward);
        Near([1.2949f, 1.2949f, 1.2949f], lights.Terrain.Color); // white, 0.9961, at intensity 1.3
        Near([0.2f, 0.2f, 0.2f], lights.Terrain.Ambient); // its intensity, whatever its colour
        Near(lights.Terrain.Toward, lights.Units.Toward);
        Near([0.3f, 0.3f, 0.3f], lights.Units.Ambient);
        Assert.Equal(0f, lights.Terrain.Sky);
        Assert.Empty(lights.Sky);
        Assert.Empty(lights.WaterSky);
    }

    [InstallFact]
    public void Definitive_Lordaeron_noon_is_between_its_keys()
    {
        var files = TestGame.Files;

        var lights = DayLights.Read("L", files, GraphicsMode.De);

        // Noon is frame 33367 of 3367 to 63367: the rotation and colour between their keys either side.
        Near([-0.2357f, -0.4120f, 0.8802f], lights.Terrain.Toward);
        Near([0.9955f, 0.9575f, 0.9542f], lights.Terrain.Color);
        Near([0f, 0f, 0.1f], lights.Terrain.Ambient); // blue, at intensity 0.1
        Assert.Equal(0.12f, lights.Terrain.Sky, 0.002f);
        Assert.Equal(@"Environment\EnvironmentMap\LordaeronSummer\day_ibl.dds", Slashes(lights.Sky), ignoreCase: true);
        Assert.Equal(@"Environment\EnvironmentMap\LordaeronSummer\water_ibl.dds", Slashes(lights.WaterSky), ignoreCase: true);
    }

    [InstallFact]
    public void Icecrown_takes_its_own_lights_and_Lordaeron_Summers_sky()
    {
        var files = TestGame.Files;

        // World Editor's data gives Icecrown Lordaeron's lights and no environment map of its own.
        Assert.Equal(DayLights.Read("L", files, GraphicsMode.De), DayLights.Read("I", files, GraphicsMode.De), new SameLights());
    }

    [Fact]
    public void A_map_has_the_lights_its_info_names_else_of_the_infos_tileset_and_without_one_of_its_ground()
    {
        var terrain = Grids.Flat(2, 2);
        var info = new MapInfo(MapInfoFormatVersion.v31);

        Assert.Equal("L", DayLights.TilesetOf(terrain, null));
        Assert.Equal("L", DayLights.TilesetOf(terrain, info));

        // The script goes by the info, also when the ground has another one.
        info.Tileset = Tileset.Ashenvale;
        Assert.Equal("A", DayLights.TilesetOf(terrain, info));
        info.LightEnvironment = Tileset.DalaranRuins;
        Assert.Equal("J", DayLights.TilesetOf(terrain, info));

        Assert.Equal("L", DayLights.TilesetOf(null, null));
    }

    [InstallFact]
    public void Another_tilesets_lights_shine_under_the_maps_own_sky()
    {
        var terrain = Grids.Flat(2, 2);
        var info = new MapInfo(MapInfoFormatVersion.v31) { LightEnvironment = Tileset.DalaranRuins };

        var lights = DayLights.Of(terrain, info, TestGame.Files, GraphicsMode.De);

        Assert.Equal(DayLights.Read("J", TestGame.Files, GraphicsMode.De).Terrain.Color, lights.Terrain.Color);
        Assert.Equal(DayLights.Read("L", TestGame.Files, GraphicsMode.De).Sky, lights.Sky);
    }

    [InstallFact]
    public void At_night_the_sky_is_another_and_the_light_dimmer()
    {
        var files = TestGame.Files;

        var night = DayLights.Read("L", files, GraphicsMode.De, hour: 0);

        // The first key of the day, and the last one of the day before.
        Near([0.298f * 0.7f, 0.5137f * 0.7f, 1f * 0.7f], night.Terrain.Color);
        Near([0.796f * 0.7f, 0.5294f * 0.7f, 0.3098f * 0.7f], [.. DayLights.Read("L", files, GraphicsMode.De, hour: 24).Terrain.Color.Reverse()]);
        Assert.EndsWith("day_ibl.dds", night.Sky, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("night_ibl.dds", night.NightSky, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("water_ibl.dds", night.NightWaterSky, StringComparison.OrdinalIgnoreCase);
    }

    // Measured in the game (3.0.1, Definitive Edition) every quarter of an hour.
    [Theory]
    [InlineData(0, 1)]
    [InlineData(3.6f, 1)]
    [InlineData(4.8f, 0.5f)]
    [InlineData(6, 0)]
    [InlineData(15.6f, 0)]
    [InlineData(16.8f, 0.5f)]
    [InlineData(18, 1)]
    [InlineData(24, 1)]
    public void The_nights_sky_comes_and_goes_over_the_hours_before_dusk_and_dawn(float hour, float night)
    {
        var files = new NoGameFiles();

        Assert.Equal(night, DayLights.Read("L", files, GraphicsMode.De, hour: hour).Night, 0.0001f);
        Assert.Equal(0, DayLights.Read("L", files, GraphicsMode.Sd, hour: hour).Night);
    }

    [Fact]
    public void A_map_with_its_own_lights_is_lit_by_them_in_every_mode()
    {
        var own = new OwnLights(Fixtures.Bytes("we-lights/classic.mdl"), null);

        var classic = DayLights.Read("L", new NoGameFiles(), GraphicsMode.Sd, own: own);
        var definitive = DayLights.Read("L", new NoGameFiles(), GraphicsMode.De, own: own);

        Near([1.2949f, 1.2949f, 1.2949f], classic.Terrain.Color);
        Near([-0.6755f, -0.4058f, 0.6157f], classic.Terrain.Toward);
        Near([0.2f, 0.2f, 0.2f], classic.Terrain.Ambient);
        Near([0.8399f * 0.2f, 0.8399f * 0.2f, 0.9804f * 0.2f], definitive.Terrain.Ambient);
        Assert.Equal(0.4f, definitive.Terrain.Sky, 0.0001f);
        Assert.Equal(DayLights.Default, classic.Units);
    }

    [Fact]
    public void A_light_of_the_old_layout_with_keys_reads_as_one_of_the_new()
    {
        var mdx = Mdx(800, Light(800, intensity: 1f, ambient: 0.5f, keys: true));

        Near([1f, 1f, 1f], DayLights.At(mdx, 0)!.Color);
        Near([2f, 2f, 2f], DayLights.At(mdx, 12)!.Color);
    }

    [Fact]
    public void Without_the_files_the_light_is_the_default()
    {
        var lights = DayLights.Read("L", new NoGameFiles(), GraphicsMode.De);

        Assert.Equal(DayLights.Default, lights.Terrain);
        Assert.Equal(DayLights.Default, lights.Units);
        Assert.Empty(lights.Sky);
    }

    [Fact]
    public void Reads_a_light_of_the_old_layout_and_takes_its_static_values()
    {
        var mdx = Mdx(800, light: Light(800, intensity: 2f, ambient: 0.5f));

        var light = DayLights.At(mdx, DayLights.Noon);

        Assert.NotNull(light);
        Near([0f, 0f, 1f], light.Toward);
        Near([2f, 2f, 2f], light.Color);
        Near([0.5f, 0.5f, 0.5f], light.Ambient);
    }

    [Fact]
    public void Is_null_for_a_model_with_no_directional_light()
    {
        Assert.Null(DayLights.At(Mdx(800, light: null), DayLights.Noon));
        Assert.Null(DayLights.At([1, 2, 3], DayLights.Noon));
    }

    [Fact]
    public void A_file_of_bad_sizes_reads_as_no_light_without_hanging()
    {
        // A chunk that says it is -8 long, then a light that says it is 0 long.
        byte[] negative = [.. Encoding.ASCII.GetBytes("MDLX"), .. Encoding.ASCII.GetBytes("JUNK"), .. BitConverter.GetBytes(-8)];
        byte[] lite = [.. Encoding.ASCII.GetBytes("LITE"), .. BitConverter.GetBytes(8), .. new byte[8]];
        byte[] empty = [.. Encoding.ASCII.GetBytes("MDLX"), .. lite];

        Assert.Null(Finishes(() => DayLights.At(negative, DayLights.Noon)));
        Assert.Null(Finishes(() => DayLights.At(empty, DayLights.Noon)));
    }

    // The result of a read that must end within two seconds.
    private static T Finishes<T>(Func<T> read)
    {
        var task = Task.Run(read);
        Assert.True(task.Wait(TimeSpan.FromSeconds(2)), "the read did not end");
        return task.Result;
    }

    private static string Slashes(string path) => path.Replace('/', '\\');

    private static void Near(float[] expected, float[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], actual[i], 0.002f);
        }
    }

    // A model file of a version with one sequence, 0 to 60000, and the given light chunk.
    private static byte[] Mdx(int version, byte[]? light)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Encoding.ASCII.GetBytes("MDLX"));
        writer.Write(Encoding.ASCII.GetBytes("VERS"));
        writer.Write(4);
        writer.Write(version);
        writer.Write(Encoding.ASCII.GetBytes("SEQS"));
        writer.Write(132);
        writer.Write(new byte[80]);
        writer.Write(0);
        writer.Write(60000);
        writer.Write(new byte[132 - 88]);
        if (light != null)
        {
            writer.Write(Encoding.ASCII.GetBytes("LITE"));
            writer.Write(light.Length);
            writer.Write(light);
        }

        return stream.ToArray();
    }

    // One directional light with no tracks: white at `intensity`, white ambient at `ambient`.
    private static byte[] Light(int version, float intensity, float ambient, bool keys = false)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(0); // the light's size, set below
        writer.Write(96); // the node's size: no tracks
        writer.Write(new byte[80]);
        writer.Write(0);
        writer.Write(-1);
        writer.Write(0x200);
        writer.Write(1); // directional
        if (version > 800)
        {
            writer.Write(0f);
        }

        float[] values = [80f, 200f, 1f, 1f, 1f, intensity, 1f, 1f, 1f, ambient];
        foreach (var value in values)
        {
            writer.Write(value);
        }

        if (version > 800)
        {
            writer.Write(new byte[6 * 4]);
        }

        if (keys)
        {
            // Its intensity goes from 1 at midnight to 3 at the next one.
            writer.Write(Encoding.ASCII.GetBytes("KLAI"));
            writer.Write(2);
            writer.Write(1);
            writer.Write(-1);
            writer.Write(0);
            writer.Write(1f);
            writer.Write(60000);
            writer.Write(3f);
        }

        var bytes = stream.ToArray();
        BitConverter.GetBytes(bytes.Length).CopyTo(bytes, 0);
        return bytes;
    }

    private sealed class SameLights : IEqualityComparer<SceneLights>
    {
        public bool Equals(SceneLights? x, SceneLights? y) =>
            x != null && y != null && x.Terrain.Toward.SequenceEqual(y.Terrain.Toward)
            && x.Units.Color.SequenceEqual(y.Units.Color) && x.Sky == y.Sky && x.WaterSky == y.WaterSky;

        public int GetHashCode(SceneLights obj) => 0;
    }
}
