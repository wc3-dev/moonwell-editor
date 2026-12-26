using System.Numerics;
using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using Color = System.Drawing.Color;

namespace MoonwellEditor.Terrain;

/// <summary>The water a new map is covered with.</summary>
public enum NewWater
{
    /// <summary>None: dry ground.</summary>
    None,

    /// <summary>Water to wade in.</summary>
    Shallow,

    /// <summary>Water too deep to walk in.</summary>
    Deep,
}

/// <summary>A new map, as World Editor's dialog makes one.</summary>
/// <param name="Width">How many tiles it is across.</param>
/// <param name="Height">How many tiles it is from the bottom to the top.</param>
/// <param name="Tileset">The letter of its tileset, whose own tiles and cliff types it lists.</param>
/// <param name="Tile">The id of the tile that covers it, one of the tileset's own.</param>
/// <param name="CliffLevel">The cliff level of its ground.</param>
/// <param name="Water">The water on it.</param>
/// <param name="RandomHeights">Whether its ground is uneven.</param>
/// <param name="Lua">Whether its script is Lua, else JASS.</param>
/// <param name="Path">
/// Where its archive goes, with or without <c>.w3x</c>; null to ask the user in a dialog of the system's.
/// </param>
public sealed record NewMapArgs(
    int Width,
    int Height,
    string Tileset,
    string Tile,
    int CliffLevel,
    NewWater Water = NewWater.None,
    bool RandomHeights = false,
    bool Lua = false,
    string? Path = null);

/// <summary>
/// What both sides know of a new map: what World Editor's dialog starts with, and the edge round its playable area, which is the
/// same for every size (3.0.1).
/// </summary>
public static class NewMapRules
{
    /// <summary>The tiles a new map has each way, until another size is picked.</summary>
    public static int Size => 64;

    /// <summary>The letter of its tileset, until another is picked.</summary>
    public static string Tileset => "L";

    /// <summary>Its cliff level, until another is picked.</summary>
    public static int CliffLevel => 2;

    /// <summary>The highest cliff level it can have; the lowest is 0.</summary>
    public static int HighestCliffLevel => 14;

    /// <summary>The tiles left of its playable area.</summary>
    public static int MarginLeft => 6;

    /// <summary>The tiles right of its playable area.</summary>
    public static int MarginRight => 6;

    /// <summary>The tiles below its playable area.</summary>
    public static int MarginBottom => 4;

    /// <summary>The tiles above its playable area.</summary>
    public static int MarginTop => 8;
}

/// <summary>
/// Turns the blank map that World Editor made (<c>NewMaps/</c>) into the one the user asks for. All that depends on neither its
/// ground nor its size stays as World Editor wrote it: the one player, the trigger that starts a melee game, and the script, whose
/// parts for the map's size and tileset a save writes again.
/// </summary>
internal static class NewMap
{
    // How uneven the ground is: as much as World Editor makes it, whose heights lie 18 units about their middle and have 0.37 to do
    // with the ones beside them (one map, 2026-12-25). The noise of a corner counts six times what each around it counts.
    private const float Noise = 64f;
    private const int OwnNoise = 6;

    // What World Editor called the blank map before it had a name.
    private static ReadOnlySpan<byte> BlankTop => "Untitled 393221"u8;

    // How much of the ground shows through the water on the minimap.
    private const float Clear = 0.3f;

    /// <summary>The blank map: an archive that World Editor 3.0.1 saved.</summary>
    public static byte[] Blank(bool lua)
    {
        using var stream = typeof(NewMap).Assembly.GetManifestResourceStream(lua ? "blank-lua.w3x" : "blank-jass.w3x")!;
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    /// <summary>
    /// The blank map's triggers for a map of another file name, which the top of their tree has: World Editor puts it there when it
    /// saves a map it has opened from a file (3.0.1).
    /// </summary>
    public static byte[] Triggers(byte[] blank, string name)
    {
        var at = blank.AsSpan().IndexOf(BlankTop);
        return at < 0 ? blank : [.. blank[..at], .. Encoding.UTF8.GetBytes(name), .. blank[(at + BlankTop.Length)..]];
    }

    /// <summary>Refuses what no map can be.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.BadSize"/> or <see cref="TerrainError.NoType"/>.</exception>
    public static void Check(NewMapArgs args)
    {
        MapSize.CheckSize(args.Width);
        MapSize.CheckSize(args.Height);
        if (args.CliffLevel < 0 || args.CliffLevel > NewMapRules.HighestCliffLevel)
        {
            throw new RefusedException(
                TerrainError.BadSize, Texts.Get("newMap.cliffLevel", ("most", NewMapRules.HighestCliffLevel)));
        }

        if (!Tilesets.Tiles(WholeGround.TilesetOf(args.Tileset)).Contains(args.Tile))
        {
            throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noTile", ("tile", args.Tile)));
        }
    }

    /// <summary>Gives the blank map its ground, and all that follows from it.</summary>
    public static void Make(TerrainEdit edit, NewMapArgs args, IGameFiles game)
    {
        var margins = new RectangleMargins(
            NewMapRules.MarginLeft, NewMapRules.MarginRight, NewMapRules.MarginBottom, NewMapRules.MarginTop);
        var terrain = Terrain(edit.State, args, margins);
        var cells = new byte[args.Width * args.Height * Pathing.CellsAcross * Pathing.CellsAcross];
        var ground = new Ground(terrain, cells, new byte[cells.Length]);
        edit.SetGround(ground);
        MapSize.SetPlayable(edit, terrain, margins);
        edit.SetInfo(info =>
        {
            info.Tileset = terrain.Tileset;

            // World Editor writes what its memory held into these of a new player's fields, for no HUD of a race and no flag.
            info.Players[0] = Copies.Of(info.Players[0]);
            (info.Players[0].RaceHud, info.Players[0].Flags) = (default, default);
        });

        // All of it is worked out here, so nothing is left to do for the corners that differ from the blank map's.
        edit.KeepsPathing = true;
        edit.State.PathingWith([]).All().CopyTo(cells, 0);

        // The start location stands in the middle. Where no town can be, World Editor does not take the map for a melee one.
        var x = terrain.Left + ((margins.Left + args.Width - margins.Right) * GroundRules.TileSize / 2f);
        var y = terrain.Bottom + ((margins.Bottom + args.Height - margins.Top) * GroundRules.TileSize / 2f);
        ThingEdits.Each(edit, edit.State.Things.All.Keys, start => start.Position = new Vector3(x, y, edit.GroundAt(x, y)));
        var (column, row) = ground.TileAt(x, y);
        if (cells[((row * ground.CellsAcross) + column) * Pathing.CellsAcross] != Pathing.GroundOf(_ => ""))
        {
            edit.SetInfo(info => info.MapFlags &= ~MapFlags.MeleeMap);
        }

        Minimap.Set(edit, new SetMinimapArgs(Picture(edit.State, args, margins, game)));
    }

    private static MapEnvironment Terrain(TerrainState state, NewMapArgs args, RectangleMargins margins)
    {
        var tileset = WholeGround.TilesetOf(args.Tileset);
        var tiles = Tilesets.Tiles(tileset).ToList();
        var terrain = new MapEnvironment(state.NeedGround().Terrain.FormatVersion)
        {
            Tileset = tileset,
            Width = (uint)args.Width,
            Height = (uint)args.Height,
            Left = args.Width * GroundRules.TileSize / -2f,
            Bottom = args.Height * GroundRules.TileSize / -2f,
        };
        terrain.TerrainTypes.AddRange(tiles.Select(state.Types.Tile));
        terrain.CliffTypes.AddRange(Tilesets.Cliffs(tileset).Select(state.Types.Cliff));
        var tile = tiles.IndexOf(args.Tile);
        var heights = args.RandomHeights ? Uneven(args.Width + 1, args.Height + 1) : null;

        // Level 2 is at height 0. The water's own height is a little lower than the level it is given.
        var water = args.Water == NewWater.None ? 0 : args.CliffLevel - (args.Water == NewWater.Shallow ? 1 : 0);
        for (var row = 0; row <= args.Height; row++)
        {
            for (var column = 0; column <= args.Width; column++)
            {
                var corner = new TerrainTile
                {
                    Height = heights?[terrain.TerrainTiles.Count] ?? 0,
                    WaterHeight = water,
                    IsWater = args.Water != NewWater.None,
                    IsEdgeTile = column < args.Width && row < args.Height && MapSize.Outside(margins, column, row, args.Width, args.Height),
                    Texture = tile,
                    CliffTexture = ToolRules.MostCliffTypes,
                    CliffLevel = args.CliffLevel,
                };
                GroundTools.Vary(corner, GroundTools.AnyVariation());
                terrain.TerrainTiles.Add(corner);
            }
        }

        return terrain;
    }

    // A height by chance for each corner, in the corners' own measure, each softened by the ones around it.
    private static float[] Uneven(int columns, int rows)
    {
        var noise = new float[columns * rows];
        for (var index = 0; index < noise.Length; index++)
        {
            noise[index] = ((Random.Shared.NextSingle() * 2f) - 1f) * Noise / GroundRules.TileSize;
        }

        var heights = new float[noise.Length];
        for (var index = 0; index < noise.Length; index++)
        {
            var (sum, all) = (noise[index] * (OwnNoise - 1), OwnNoise - 1);
            for (var row = Math.Max((index / columns) - 1, 0); row <= Math.Min((index / columns) + 1, rows - 1); row++)
            {
                for (var column = Math.Max((index % columns) - 1, 0); column <= Math.Min((index % columns) + 1, columns - 1); column++)
                {
                    sum += noise[(row * columns) + column];
                    all++;
                }
            }

            heights[index] = sum / all;
        }

        return heights;
    }

    // The minimap's picture: the playable area in the colour of the ground, or of the water on it, on black.
    private static byte[] Picture(TerrainState state, NewMapArgs args, RectangleMargins margins, IGameFiles game)
    {
        var color = Average(state.Types.AnyTexture(args.Tile));
        if (args.Water != NewWater.None)
        {
            var look = Water.Of(state.NeedGround().Terrain, state.Info, game, GraphicsMode.Sd);
            var over = Color.FromArgb(args.Water == NewWater.Deep ? look.DeepMax : look.ShallowMax);
            color = Color.FromArgb(Mix(color.R, over.R), Mix(color.G, over.G), Mix(color.B, over.B));
        }

        var size = ToolRules.MinimapSize;
        var (width, height) = (args.Width - margins.Left - margins.Right, args.Height - margins.Bottom - margins.Top);
        var most = Math.Max(width, height);
        var (across, up) = (size * (most - width) / most / 2, size * (most - height) / most / 2);
        var pixels = new byte[size * size * 4];
        for (var y = up; y < size - up; y++)
        {
            for (var x = across; x < size - across; x++)
            {
                byte[] pixel = [color.R, color.G, color.B, 255];
                pixel.CopyTo(pixels, ((y * size) + x) * 4);
            }
        }

        return pixels;

        static int Mix(byte ground, byte water) => (int)MathF.Round((ground * Clear) + (water * (1 - Clear)));
    }

    // A texture's colour as a whole; black without one.
    private static Color Average(byte[]? texture)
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
}
