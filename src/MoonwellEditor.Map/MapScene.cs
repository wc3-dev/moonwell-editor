using System.Globalization;
using MoonwellEditor.Files;
using MoonwellEditor.Model;
using War3Net.Build.Environment;
using War3Net.Build.Info;

namespace MoonwellEditor.Map;

/// <summary>How the tileset's water looks, from <c>TerrainArt\Water.slk</c>, tinted by the map when it says so.</summary>
/// <param name="Texture">The water texture's path without its frame number, <c>ReplaceableTextures\Water\Water</c>.</param>
/// <param name="Frames">How many frames the texture has (<c>Water00</c> to <c>Water44</c>).</param>
/// <param name="ShallowMin">The shallowest water's colour, 0xAARRGGBB.</param>
/// <param name="ShallowMax">The colour where shallow water ends, 0xAARRGGBB.</param>
/// <param name="DeepMin">The colour where deep water begins, 0xAARRGGBB.</param>
/// <param name="DeepMax">The deepest water's colour, 0xAARRGGBB.</param>
/// <param name="Rate">How many of its frames it plays a second (<c>texRate</c>).</param>
/// <param name="Cells">How many tiles one picture of it covers each way (<c>cells</c>).</param>
public sealed record WaterLook(
    string Texture,
    int Frames,
    int ShallowMin,
    int ShallowMax,
    int DeepMin,
    int DeepMax,
    float Rate = 15,
    int Cells = 1);

/// <summary>The map's fog, as its info has it.</summary>
/// <param name="Style">0 linear, 1 exponential, 2 exponential squared.</param>
/// <param name="Start">How far away it begins.</param>
/// <param name="End">How far away it hides everything.</param>
/// <param name="Density">How dense it is, for the exponential styles.</param>
/// <param name="Color">Its colour, 0xRRGGBB.</param>
public sealed record MapFog(int Style, float Start, float End, float Density, int Color);

/// <summary>Everything the map view draws but the terrain's corners, which go as bytes (<see cref="TerrainBytes"/>).</summary>
/// <param name="Columns">Corners a row; 0 when the map has no terrain.</param>
/// <param name="Rows">Rows of corners.</param>
/// <param name="Left">The x of the first column.</param>
/// <param name="Bottom">The y of the first row.</param>
/// <param name="Tileset">The tileset's letter, <c>L</c>.</param>
/// <param name="Textures">The ground textures, in the order the tiles' layers count them.</param>
/// <param name="CliffTextures">Each cliff type's texture, in the order the cliff pieces count them.</param>
/// <param name="Cliffs">The cliff and ramp models.</param>
/// <param name="Water">How the water looks.</param>
/// <param name="Lights">The tileset's lights at noon.</param>
/// <param name="Things">The placed things.</param>
/// <param name="Regions">The regions.</param>
/// <param name="Cameras">The cameras.</param>
/// <param name="Problems">What could not be read.</param>
/// <param name="Bounds">How much of the map is played on; null without its info.</param>
/// <param name="Fog">The map's fog; null when it has none.</param>
public sealed record MapSceneView(
    int Columns,
    int Rows,
    float Left,
    float Bottom,
    string Tileset,
    IReadOnlyList<TerrainTexture> Textures,
    IReadOnlyList<string> CliffTextures,
    IReadOnlyList<CliffPiece> Cliffs,
    WaterLook Water,
    SceneLights Lights,
    IReadOnlyList<PlacedThing> Things,
    IReadOnlyList<RegionMark> Regions,
    IReadOnlyList<CameraMark> Cameras,
    IReadOnlyList<string> Problems,
    MapBounds? Bounds = null,
    MapFog? Fog = null);

/// <summary>The map view's scene, built from the map's files and the session's object data when the view asks.</summary>
public static class MapScene
{
    /// <summary>
    /// The scene of the map in <paramref name="store"/>, in a graphics mode, and its terrain's bytes: the terrain and
    /// placed things as <paramref name="edited"/> has them when the Terrain Editor is open, else as the map's files have
    /// them.
    /// </summary>
    public static (MapSceneView View, byte[] Terrain) Build(
        IMapStore store, Session session, IMapGameFiles files, string mode, TerrainEditor? edited = null)
    {
        var read = MapReader.Read(store);
        if (edited != null)
        {
            read = read with
            {
                Terrain = edited.Terrain,
                Doodads = edited.Doodads ?? read.Doodads,
                Units = edited.Units ?? read.Units,
                Regions = edited.Regions ?? read.Regions,
                Cameras = edited.Cameras ?? read.Cameras,
                Info = edited.Info ?? read.Info,
                Shadows = edited.Shadows ?? read.Shadows,
            };
        }

        var problems = read.Problems.ToList();
        var regions = Placed.Regions(read.Regions);
        var cameras = Placed.Cameras(read.Cameras);
        var terrain = read.Terrain;
        if (terrain == null)
        {
            if (!problems.Any(problem => problem.Contains("war3map.w3e", StringComparison.Ordinal)))
            {
                problems.Add(Texts.Get("app.mapView.noTerrain"));
            }

            var things = Placed.Things(read, null, session, files, mode);
            return (new MapSceneView(0, 0, 0, 0, "", [], [], [], new WaterLook("", 0, 0, 0, 0, 0),
                new SceneLights(DayLights.Default, DayLights.Default, []), things, regions,
                cameras, problems), []);
        }

        var tileset = ((char)terrain.Tileset).ToString();
        var water = WaterRow(terrain, files);
        var grid = TerrainGrid.From(terrain, WaterLevel(terrain, files));
        var (pieces, tiles) = Cliffs.Of(terrain, files, mode);
        var textures = TerrainTextures.Read(terrain, files, mode);
        var layers = TileLayers.From(terrain, textures, tiles);
        var view = new MapSceneView(
            grid.Columns,
            grid.Rows,
            grid.Left,
            grid.Bottom,
            tileset,
            textures.All,
            Cliffs.Textures(terrain, files, mode),
            pieces,
            Look(water, read.Info),
            DayLights.Read(tileset, files, mode),
            Placed.Things(read, grid, session, files, mode),
            regions,
            cameras,
            problems,
            MapBounds.Of(terrain, read.Info),
            FogOf(read.Info));
        return (view, TerrainBytes.Write(grid, layers, tiles, read.Shadows));
    }

    /// <summary>The tileset's water level: its shallow water's <c>TerrainArt\Water.slk</c> <c>height</c> × 128.</summary>
    internal static float WaterLevel(MapEnvironment terrain, IMapGameFiles files) =>
        Number(WaterRow(terrain, files), "height", -0.7f) * 128f;

    // A map whose flag does not turn its own fog on has none here: the tileset's is the game's.
    private static MapFog? FogOf(MapInfo? info) => info == null || !info.MapFlags.HasFlag(MapFlags.HasTerrainFog)
        ? null
        : new MapFog((int)info.FogStyle, info.FogStartZ, info.FogEndZ, info.FogDensity, info.FogColor.ToArgb() & 0xFFFFFF);

    private static IReadOnlyDictionary<string, string> WaterRow(MapEnvironment terrain, IMapGameFiles files) =>
        (files.Table("TerrainArt/Water.slk") ?? [])
            .FirstOrDefault(row => row.Id == ((char)terrain.Tileset).ToString() + "Sha")?.Columns
        ?? new Dictionary<string, string>();

    // The water's texture, frames and four colours; tinted by the map's water colour when its flag says so.
    private static WaterLook Look(IReadOnlyDictionary<string, string> water, MapInfo? info)
    {
        var tint = info != null && info.MapFlags.HasFlag(MapFlags.HasWaterTintingColor) ? info.WaterTintingColor : default;
        int Colour(string prefix)
        {
            int Part(string channel, int tinted) => Math.Clamp(
                (int)(Number(water, prefix + channel, 255f) * tinted / 255f), 0, 255);
            var tinting = info != null && info.MapFlags.HasFlag(MapFlags.HasWaterTintingColor);
            return (Part("_A", tinting ? tint.A : 255) << 24) | (Part("_R", tinting ? tint.R : 255) << 16)
                | (Part("_G", tinting ? tint.G : 255) << 8) | Part("_B", tinting ? tint.B : 255);
        }

        return new WaterLook(
            water.GetValueOrDefault("texFile", ""),
            (int)Number(water, "numTex", 1f),
            Colour("Smin"),
            Colour("Smax"),
            Colour("Dmin"),
            Colour("Dmax"),
            Number(water, "texRate", 15f),
            Math.Max((int)Number(water, "cells", 1f), 1));
    }

    private static float Number(IReadOnlyDictionary<string, string> row, string column, float fallback) =>
        float.TryParse(row.GetValueOrDefault(column), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
}
