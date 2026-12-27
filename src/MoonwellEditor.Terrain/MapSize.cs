using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>Another size for the map, or another part of it to play on.</summary>
/// <param name="AddLeft">The tiles added to its left side; taken off when negative.</param>
/// <param name="AddBottom">The tiles added to its bottom side.</param>
/// <param name="AddRight">The tiles added to its right side.</param>
/// <param name="AddTop">The tiles added to its top side.</param>
/// <param name="Left">The tiles left of the playable area.</param>
/// <param name="Bottom">The tiles below the playable area.</param>
/// <param name="Right">The tiles right of the playable area.</param>
/// <param name="Top">The tiles above the playable area.</param>
public sealed record SetBoundsArgs(int AddLeft, int AddBottom, int AddRight, int AddTop, int Left, int Bottom, int Right, int Top);

/// <summary>
/// The map's size and its playable area, as World Editor's dialog sets them. What stays on the map keeps its coordinates. A new
/// corner is like the nearest old one. A thing or a region that ends up outside is taken off, but a start location moves inside.
/// </summary>
internal static class MapSize
{
    // The camera's target keeps so many tiles inside the playable area, as in every map of the install.
    private const int CameraInX = 4;
    private const int CameraInY = 2;

    /// <summary>Gives the map another size or playable area.</summary>
    public static void Set(TerrainEdit edit, SetBoundsArgs args)
    {
        var (old, info) = (edit.State.NeedGround(), edit.State.NeedInfo());
        var (oldWidth, oldHeight) = (old.Columns - 1, old.Rows - 1);
        var (width, height) = (oldWidth + args.AddLeft + args.AddRight, oldHeight + args.AddBottom + args.AddTop);
        Check(args, (oldWidth, oldHeight), (width, height));
        if (Math.Min(Math.Min(args.AddLeft, args.AddRight), Math.Min(args.AddBottom, args.AddTop)) < 0)
        {
            // What could not be read cannot be taken off either: it would stay outside the map.
            foreach (var name in new[] { MapDoodads.FileName, MapUnits.FileName, MapRegions.FileName })
            {
                edit.State.NeedFile(name);
            }
        }

        var before = info.CameraBoundsComplements ?? new RectangleMargins(0, 0, 0, 0);
        var after = new RectangleMargins(args.Left, args.Right, args.Bottom, args.Top);
        var ground = Resized(old, args, after, width, height);
        edit.SetGround(ground);
        var terrain = ground.Terrain;
        SetPlayable(edit, terrain, after);
        KeepInside(edit, terrain, after);

        // The tiles that are new, or that are played on now and were not, or the other way round.
        edit.Repath(
            from row in Enumerable.Range(0, height)
            from column in Enumerable.Range(0, width)
            let was = (Column: column - args.AddLeft, Row: row - args.AddBottom)
            where was.Column < 0 || was.Row < 0 || was.Column >= oldWidth || was.Row >= oldHeight
                || Outside(before, was.Column, was.Row, oldWidth, oldHeight) != Outside(after, column, row, width, height)
            select (column, row));
    }

    /// <summary>Has the map's info say what of a terrain is played on, and where its camera goes.</summary>
    public static void SetPlayable(TerrainEdit edit, MapEnvironment terrain, RectangleMargins margins) => edit.SetInfo(changed =>
    {
        changed.CameraBoundsComplements = margins;
        changed.CameraBounds = new Quadrilateral(
            terrain.Left + ((margins.Left + CameraInX) * GroundRules.TileSize),
            terrain.Right - ((margins.Right + CameraInX) * GroundRules.TileSize),
            terrain.Top - ((margins.Top + CameraInY) * GroundRules.TileSize),
            terrain.Bottom + ((margins.Bottom + CameraInY) * GroundRules.TileSize));
        changed.PlayableMapAreaWidth = (int)terrain.Width - margins.Left - margins.Right;
        changed.PlayableMapAreaHeight = (int)terrain.Height - margins.Bottom - margins.Top;
    });

    /// <summary>Refuses a number of tiles that no map has across.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.BadSize"/>.</exception>
    public static void CheckSize(int tiles)
    {
        if (tiles < ToolRules.LeastSize || tiles > ToolRules.MostSize || tiles % ToolRules.SizeStep != 0)
        {
            throw NoSize();
        }
    }

    /// <summary>Whether a tile lies outside the playable area.</summary>
    public static bool Outside(RectangleMargins margins, int column, int row, int width, int height) =>
        column < margins.Left || row < margins.Bottom || column >= width - margins.Right || row >= height - margins.Top;

    private static void Check(SetBoundsArgs args, (int Width, int Height) old, (int Width, int Height) now)
    {
        if (new[] { args.AddLeft, args.AddBottom, args.AddRight, args.AddTop }.Any(add => Math.Abs((long)add) > ToolRules.MostSize))
        {
            throw NoSize();
        }

        // A map of an odd size keeps it: another program made it so.
        if (now.Width != old.Width)
        {
            CheckSize(now.Width);
        }

        if (now.Height != old.Height)
        {
            CheckSize(now.Height);
        }

        if (Math.Min(Math.Min(args.Left, args.Right), Math.Min(args.Bottom, args.Top)) < 0
            || (long)now.Width - args.Left - args.Right < ToolRules.LeastPlayable
            || (long)now.Height - args.Bottom - args.Top < ToolRules.LeastPlayable)
        {
            throw new RefusedException(
                TerrainError.BadSize, Texts.Get("terrain.playableSize", ("least", ToolRules.LeastPlayable)));
        }
    }

    private static RefusedException NoSize() => new(TerrainError.BadSize, Texts.Get(
        "terrain.mapSize", ("least", ToolRules.LeastSize), ("most", ToolRules.MostSize), ("step", ToolRules.SizeStep)));

    private static Ground Resized(Ground old, SetBoundsArgs args, RectangleMargins margins, int width, int height)
    {
        var (oldWidth, oldHeight) = (old.Columns - 1, old.Rows - 1);
        var terrain = Copies.Of(old.Terrain);
        (terrain.Width, terrain.Height) = ((uint)width, (uint)height);
        terrain.Left = old.Terrain.Left - (args.AddLeft * GroundRules.TileSize);
        terrain.Bottom = old.Terrain.Bottom - (args.AddBottom * GroundRules.TileSize);
        terrain.TerrainTiles.Clear();
        for (var row = 0; row <= height; row++)
        {
            for (var column = 0; column <= width; column++)
            {
                var (i, j) = (column - args.AddLeft, row - args.AddBottom);
                var inside = i >= 0 && j >= 0 && i <= oldWidth && j <= oldHeight;
                var like = (Math.Clamp(j, 0, oldHeight) * old.Columns) + Math.Clamp(i, 0, oldWidth);
                var corner = Copies.Of(old.Terrain.TerrainTiles[like]);
                corner.IsRamp &= inside;
                corner.IsBoundary &= inside;
                corner.IsEdgeTile = column < width && row < height && Outside(margins, column, row, width, height);
                if (!inside)
                {
                    GroundTools.Vary(corner, GroundTools.AnyVariation());
                }

                terrain.TerrainTiles.Add(corner);
            }
        }

        return new Ground(
            terrain,
            old.Cells == null ? null : Moved(old.Cells),
            old.Shadows?.Length == Quarters(oldWidth, oldHeight) ? Moved(old.Shadows) : old.Shadows);

        // What there is a byte of for each quarter tile, as much of it as is still on the map, in its new place.
        byte[] Moved(byte[] quarters)
        {
            const int Across = Pathing.CellsAcross;
            var moved = new byte[Quarters(width, height)];
            var (left, right) = (Math.Max(args.AddLeft, 0), Math.Min(width, oldWidth + args.AddLeft));
            if (right <= left)
            {
                // What is left is all new.
                return moved;
            }

            for (var y = Math.Max(args.AddBottom, 0) * Across; y < Math.Min(height, oldHeight + args.AddBottom) * Across; y++)
            {
                Array.Copy(
                    quarters, ((y - (args.AddBottom * Across)) * oldWidth * Across) + ((left - args.AddLeft) * Across),
                    moved, (y * width * Across) + (left * Across),
                    (right - left) * Across);
            }

            return moved;
        }

        static int Quarters(int width, int height) => width * height * Pathing.CellsAcross * Pathing.CellsAcross;
    }

    private static void KeepInside(TerrainEdit edit, MapEnvironment terrain, RectangleMargins margins)
    {
        var least = new Vector2(terrain.Left, terrain.Bottom)
            + (new Vector2(margins.Left + CameraInX, margins.Bottom + CameraInY) * GroundRules.TileSize);
        var most = new Vector2(terrain.Right, terrain.Top)
            - (new Vector2(margins.Right + CameraInX, margins.Top + CameraInY) * GroundRules.TileSize);
        foreach (var (number, thing) in edit.State.Things.All.ToList())
        {
            var at = new Vector2(thing.Position.X, thing.Position.Y);
            if (at.X >= terrain.Left && at.Y >= terrain.Bottom && at.X <= terrain.Right && at.Y <= terrain.Top)
            {
                continue;
            }

            if (thing.IsStart())
            {
                var inside = Vector2.Clamp(at, least, most);
                ThingEdits.Each(edit, [number], start => start.Position = new Vector3(inside, edit.GroundAt(inside.X, inside.Y)));
            }
            else
            {
                edit.Set(number, (WidgetData?)null);
            }
        }

        foreach (var (number, region) in edit.State.Regions.All.ToList())
        {
            var beside = region.Right <= terrain.Left || region.Left >= terrain.Right;
            if (beside || region.Top <= terrain.Bottom || region.Bottom >= terrain.Top)
            {
                MarkEdits.RemoveRegion(edit, number);
            }
        }
    }
}
