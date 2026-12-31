using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// What the map view draws in a graphics mode, but for the placed things and the ground's corners and tiles, which are files of
/// their own.
/// </summary>
/// <param name="Mode">The mode it is drawn in: the one asked for, or another when the map does not have that.</param>
/// <param name="Number">The number of the last change it has: <c>terrain.changes</c> gives those since then.</param>
/// <param name="Ground">
/// The number <c>/terrain/ground</c> gives this scene's ground by, and <c>/terrain/things</c> what is placed on it.
/// </param>
/// <param name="Columns">Corners a row; 0 when the map has no terrain.</param>
/// <param name="Rows">Rows of corners.</param>
/// <param name="Left">The x of the first column.</param>
/// <param name="Bottom">The y of the first row.</param>
/// <param name="Tileset">The tileset's letter, <c>L</c>.</param>
/// <param name="Textures">The ground textures, in the order the tiles' layers count them.</param>
/// <param name="CliffTextures">Each cliff type's texture, in the order the cliff pieces count them.</param>
/// <param name="Cliffs">The cliff and ramp models.</param>
/// <param name="Water">How the water looks.</param>
/// <param name="Lights">The lights at noon, the map's own where it has some; <c>terrain.lights</c> gives another hour's.</param>
/// <param name="Regions">The regions.</param>
/// <param name="Cameras">The cameras.</param>
/// <param name="Problems">What of the map's files could not be read.</param>
/// <param name="Bounds">How much of the map is played on; null without its info.</param>
/// <param name="Fog">The map's fog; null when it has none.</param>
/// <param name="FaintOutside">
/// Whether what lies outside the playable area shows faintly in Reforged and Definitive Edition, as where the map's options
/// have masked areas partially visible; else it is black there.
/// </param>
/// <param name="Tilts">Whether the map's file has room for a doodad's or a destructable's tilt.</param>
/// <param name="TilesetName">The tileset's name, <c>Lordaeron Summer</c>.</param>
public sealed record Scene(
    GraphicsMode Mode,
    int Number,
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
    bool FaintOutside = false,
    bool Tilts = false,
    string TilesetName = "")
{
    /// <summary>The scene of a map in a graphics mode, its <see cref="Ground"/> still 0, and the bytes of its ground.</summary>
    /// <param name="state">The map's terrain.</param>
    /// <param name="problems">What of its files could not be read.</param>
    /// <param name="game">The game's files.</param>
    /// <param name="mode">The graphics mode.</param>
    /// <param name="number">The number of the terrain's last change.</param>
    /// <param name="own">The lights the map has of its own.</param>
    /// <param name="cast">Waits for the shadows that all its things cast in Classic, which are made meanwhile.</param>
    internal static (Scene Scene, byte[] Ground) Of(
        TerrainState state,
        IReadOnlyList<string> problems,
        IGameFiles game,
        GraphicsMode mode,
        int number,
        OwnLights own,
        Func<IReadOnlyList<CastShadow>> cast)
    {
        var (regions, cameras) = (RegionMark.Of(state.Regions), CameraMark.Of(state.Cameras));
        if (state.Ground is not { Terrain: var terrain } ground)
        {
            var none = new Scene(
                mode, number, 0, 0, 0, 0, 0, "", [], [], [], new WaterLook("", 0, 0, 0, 0, 0),
                new SceneLights(DayLights.Default, DayLights.Default), regions, cameras, problems);
            return (none, []);
        }

        var scene = new Scene(
            mode,
            number,
            0,
            ground.Columns,
            ground.Rows,
            terrain.Left,
            terrain.Bottom,
            ((char)terrain.Tileset).ToString(),
            state.TexturesIn(mode).All,
            TerrainRules.Cliffs.Textures(terrain, game, mode),
            state.CliffsIn(mode).Pieces,
            TerrainRules.Water.Of(terrain, state.Info, game, mode),
            DayLights.Of(terrain, state.Info, game, mode, own: own),
            regions,
            cameras,
            problems,
            MapBounds.Of(terrain, state.Info),
            MapFog.Of(state.Info),
            state.Info?.MapFlags.HasFlag(MapFlags.MaskedAreasArePartiallyVisible) ?? false,
            state.Tilts,
            Tilesets.NameOf(terrain.Tileset));
        return (scene, GroundOf(state, mode, null, cast));
    }

    /// <summary>The bytes of some of a map's corners in a graphics mode.</summary>
    internal static byte[] GroundOf(TerrainState state, GraphicsMode mode, TileRect corners) =>
        GroundOf(state, mode, corners, () => CastOn(state, corners));

    private static byte[] GroundOf(TerrainState state, GraphicsMode mode, TileRect? corners, Func<IReadOnlyList<CastShadow>> cast)
    {
        var (terrain, cliffs) = (state.NeedGround().Terrain, state.CliffsIn(mode).Tiles);
        var shadows = mode == GraphicsMode.Sd
            ? BakedShadows.With(state.Ground!.Shadows, state.Grid!, cast(), state.LooksIn(mode))
            : state.Ground!.Shadows;
        return GroundBytes.Write(state.Grid!, TileLayers.From(terrain, state.TexturesIn(mode), cliffs), cliffs, shadows, corners);
    }

    // The shadows cast on some corners by what stands on them or near them.
    private static IReadOnlyList<CastShadow> CastOn(TerrainState state, TileRect corners)
    {
        var looks = state.LooksIn(GraphicsMode.Sd);
        var things = Placed();
        var reaches = new Dictionary<(bool Doodad, int Type, int Skin), int?>();
        foreach (var (number, thing) in state.Things.All)
        {
            var type = (thing is DoodadData, thing.TypeId, thing.SkinId);
            if (!reaches.TryGetValue(type, out var reach))
            {
                // A dead one casts none, but another of its type can.
                var one = Placed();
                one.Of(number, thing);
                reach = one.Cast is [var cast] ? BakedShadows.ReachOf(cast, looks) : null;
                if (reach != null || thing is not DoodadData { Life: 0 })
                {
                    reaches[type] = reach;
                }
            }

            // What the game puts on its grid can stand on the tile beside the one that the file has it on.
            if (reach is { } tiles && state.Ground!.TileAt(thing.Position.X, thing.Position.Y) is var (column, row)
                && corners.Wider(tiles + 1).Holds(column, row))
            {
                things.Of(number, thing);
            }
        }

        return things.Cast;

        PlacedThings Placed() => new(looks, state.Grid, state.Ground?.Cells);
    }
}
