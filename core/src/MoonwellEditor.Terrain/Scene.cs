using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Info;

namespace MoonwellEditor.Terrain;

/// <summary>
/// What the map view draws in a graphics mode, but for the placed things (<c>terrain.things</c>) and the ground's corners and
/// tiles, which go as bytes.
/// </summary>
/// <param name="Mode">The mode it is drawn in: the one asked for, or another when the map does not have that.</param>
/// <param name="Ground">The number <c>/terrain/ground</c> gives this scene's ground by.</param>
/// <param name="Columns">Corners a row; 0 when the map has no terrain.</param>
/// <param name="Rows">Rows of corners.</param>
/// <param name="Left">The x of the first column.</param>
/// <param name="Bottom">The y of the first row.</param>
/// <param name="Tileset">The tileset's letter, <c>L</c>.</param>
/// <param name="Textures">The ground textures, in the order the tiles' layers count them.</param>
/// <param name="CliffTextures">Each cliff type's texture, in the order the cliff pieces count them.</param>
/// <param name="Cliffs">The cliff and ramp models.</param>
/// <param name="Water">How the water looks.</param>
/// <param name="Lights">The lights at noon.</param>
/// <param name="Regions">The regions.</param>
/// <param name="Cameras">The cameras.</param>
/// <param name="Problems">What of the map's files could not be read.</param>
/// <param name="Bounds">How much of the map is played on; null without its info.</param>
/// <param name="Fog">The map's fog; null when it has none.</param>
/// <param name="FaintOutside">
/// Whether what lies outside the playable area shows faintly in Reforged and Definitive Edition, as where the map's options
/// have masked areas partially visible; else it is black there.
/// </param>
public sealed record Scene(
    GraphicsMode Mode,
    int Ground,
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
    IReadOnlyList<RegionMark> Regions,
    IReadOnlyList<CameraMark> Cameras,
    IReadOnlyList<string> Problems,
    MapBounds? Bounds = null,
    MapFog? Fog = null,
    bool FaintOutside = false)
{
    /// <summary>
    /// The scene of a map's files, its <see cref="Ground"/> still 0, and the bytes of its ground, on which
    /// <paramref name="cast"/> are the shadows of what stands there.
    /// </summary>
    internal static (Scene Scene, byte[] Ground) Of(
        TerrainFiles files, IGameFiles game, GraphicsMode mode, IReadOnlyList<CastShadow> cast)
    {
        var regions = RegionMark.Of(files.Regions);
        var cameras = CameraMark.Of(files.Cameras);
        if (files.Terrain is not { } terrain)
        {
            // Of a file that is there but cannot be read, the problems say so already.
            var unreadable = files.Problems.Any(problem => problem.Contains("war3map.w3e", StringComparison.Ordinal));
            var none = new Scene(
                mode, 0, 0, 0, 0, 0, "", [], [], [], new WaterLook("", 0, 0, 0, 0, 0),
                new SceneLights(DayLights.Default, DayLights.Default), regions, cameras,
                [.. files.Problems, .. unreadable ? Array.Empty<string>() : [Texts.Get("terrain.none")]]);
            return (none, []);
        }

        var grid = TerrainGrid.From(terrain, TerrainRules.Water.Level(terrain, game), files.Info);
        var (pieces, tiles) = TerrainRules.Cliffs.Of(terrain, game, mode);
        var textures = TerrainTextures.Read(terrain, game, mode);
        var scene = new Scene(
            mode,
            0,
            grid.Columns,
            grid.Rows,
            grid.Left,
            grid.Bottom,
            ((char)terrain.Tileset).ToString(),
            textures.All,
            TerrainRules.Cliffs.Textures(terrain, game),
            pieces,
            TerrainRules.Water.Of(terrain, files.Info, game, mode),
            DayLights.Of(terrain, files.Info, game, mode),
            regions,
            cameras,
            files.Problems,
            MapBounds.Of(terrain, files.Info),
            MapFog.Of(files.Info),
            files.Info?.MapFlags.HasFlag(MapFlags.MaskedAreasArePartiallyVisible) ?? false);
        var shadows = BakedShadows.With(files.Shadows, grid, cast, game);
        return (scene, GroundBytes.Write(grid, TileLayers.From(terrain, textures, tiles), tiles, shadows));
    }
}
