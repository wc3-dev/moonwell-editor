using System.Diagnostics;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using Xunit.Abstractions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

public sealed class SceneTests(ITestOutputHelper output)
{
    [Fact]
    public void A_map_without_terrain_says_so()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };

        var (scene, ground, _) = made.Terrain.Drawn(GraphicsMode.Sd);

        Assert.Equal(0, scene.Columns);
        Assert.Empty(ground);
        Assert.Contains("war3map.w3e", Assert.Single(scene.Problems));
    }

    [Fact]
    public void A_broken_terrain_file_is_told_once()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(MapEnvironment.FileName, [1, 2, 3]);

        var scene = made.Terrain.Drawn(GraphicsMode.Sd).Scene;

        Assert.Contains("war3map.w3e", Assert.Single(scene.Problems));
    }

    [Fact]
    public void The_maps_info_gives_the_bounds_the_fog_and_what_shows_outside()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 65));
        var info = new MapInfo(MapInfoFormatVersion.v31)
        {
            GameVersion = new Version(1, 32, 0, 0),
            CameraBounds = new Quadrilateral(1, 2, 3, 4, 5, 6, 7, 8),
            CameraBoundsComplements = new RectangleMargins(6, 5, 4, 8),
            MapFlags = MapFlags.HasTerrainFog | MapFlags.MaskedAreasArePartiallyVisible,
            FogStyle = FogStyle.Exponential1,
            FogStartZ = 100,
            FogEndZ = 2000,
            FogDensity = 0.5f,
            FogColor = System.Drawing.Color.FromArgb(255, 1, 2, 3),
        };
        made.Put(info);

        var scene = made.Terrain.Drawn(GraphicsMode.Sd).Scene;

        Assert.Empty(scene.Problems);
        var margins = info.CameraBoundsComplements;
        Assert.Equal(
            new MapRect(margins.Left * 128, margins.Bottom * 128, (32 - margins.Right) * 128, (64 - margins.Top) * 128),
            scene.Bounds!.Playable);
        Assert.Equal(info.CameraBounds.BottomLeft.X, scene.Bounds.Camera.Left);
        Assert.Equal(info.CameraBounds.TopRight.Y, scene.Bounds.Camera.Top);
        Assert.Equal(new MapFog(1, 100, 2000, 0.5f, 0x010203), scene.Fog);
        Assert.True(scene.FaintOutside);
    }

    [Theory]
    [InlineData(MapInfoFormatVersion.v31)]
    [InlineData(MapInfoFormatVersion.v39)]
    public void The_fog_by_height_and_its_limit_come_with_the_format_of_3_0(MapInfoFormatVersion format)
    {
        var fog = MapFog.Of(new MapInfo(format)
        {
            MapFlags = MapFlags.HasTerrainFog,
            FogStyle = FogStyle.Height,
            FogStartZ = 100,
            FogEndZ = 2000,
            FogHeightStart = 700,
            FogHeightEnd = 200,
            FogLinearStart = 1000,
            FogLinearEnd = 6000,
            FogMaxOpacity = 0.5f,
        });

        var before = new MapFog(3, 100, 2000, 0, 0);
        var since = before with { HeightStart = 700, HeightEnd = 200, LinearStart = 1000, LinearEnd = 6000, Most = 0.5f };
        Assert.Equal(format < MapInfoFormatVersion.v39 ? before : since, fog);
    }

    [InstallFact]
    public void Lost_Temples_scene_is_whole()
    {
        var map = MadeMap.OfInstall(InstallMaps.LostTemple);

        var (scene, ground, _) = map.Part<TerrainPart>().Drawn(GraphicsMode.Hd);

        Assert.Equal(161, scene.Columns);
        Assert.Equal("I", scene.Tileset);
        Assert.Equal(16 + (161 * 161 * 12) + (160 * 160 * 9) + (160 * 160 * 16), ground.Length);
        Assert.NotEmpty(scene.Cliffs);
        Assert.Equal(@"_Tilesets/I.w3mod:ReplaceableTextures\Water\Water", scene.Water.Texture); // Icecrown's own
        Assert.Equal(15f, scene.Water.Rate); // Icecrown's texRate: frames a second
        Assert.Equal(DayLights.Read("I", TestGame.Files, GraphicsMode.Hd).Terrain.Toward, scene.Lights.Terrain.Toward);
        Assert.NotEqual(DayLights.Default, scene.Lights.Units);
        Assert.NotEmpty(scene.Lights.Sky);
        Assert.Empty(scene.Problems);
    }

    [InstallTheory]
    [InlineData(InstallMaps.LostTemple)]
    [InlineData(InstallMaps.EkrezemsMaze)]
    public void A_scene_is_made_in_time(string map)
    {
        var terrain = MadeMap.OfInstall(map).Part<TerrainPart>();
        terrain.Drawn(GraphicsMode.Sd); // the files' first read is not the scene's cost
        var clock = Stopwatch.StartNew();
        var (scene, ground, _) = terrain.Drawn(GraphicsMode.Hd);
        var made = clock.ElapsedMilliseconds;
        var things = terrain.Things(GraphicsMode.Hd);

        output.WriteLine(
            $"{Path.GetFileName(map)}: scene {made} ms, things {clock.ElapsedMilliseconds - made} ms; {scene.Columns} by {scene.Rows} "
            + $"corners, {things.Count} things, {scene.Cliffs.Count} cliff pieces, {ground.Length / 1024} KB of ground");
        Assert.InRange(clock.ElapsedMilliseconds, 0, 20000);
    }

    [InstallFact]
    public void The_largest_maps_scene_is_made_in_time()
    {
        // 480 by 480 tiles, World Editor's largest: hills, and a cliff level every 16 corners.
        var terrain = Grids.Flat(481, 481);
        terrain.TerrainTypes.Add(TerrainType.L_Dirt);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        for (var i = 0; i < terrain.TerrainTiles.Count; i++)
        {
            terrain.TerrainTiles[i].Height = MathF.Sin(i * 0.01f);
            terrain.TerrainTiles[i].CliffLevel = 2 + (i / 481 / 16 % 2);
        }

        using var made = new MadeMap();
        made.Put(terrain);
        var clock = Stopwatch.StartNew();
        var (scene, ground, _) = made.Terrain.Drawn(GraphicsMode.Hd);

        output.WriteLine($"481 by 481: {clock.ElapsedMilliseconds} ms, {scene.Cliffs.Count} cliff pieces, {ground.Length / 1024} KB");
        Assert.Equal(16 + (481 * 481 * 12) + (480 * 480 * 9) + (480 * 480 * 16), ground.Length);
        Assert.InRange(clock.ElapsedMilliseconds, 0, 30000);
    }
}
