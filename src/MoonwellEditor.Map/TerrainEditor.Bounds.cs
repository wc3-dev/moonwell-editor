using System.Globalization;
using System.Numerics;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Map;

/// <summary>A rectangle in the game's coordinates.</summary>
/// <param name="Left">Its left edge.</param>
/// <param name="Bottom">Its bottom edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Top">Its top edge.</param>
public sealed record MapRect(float Left, float Bottom, float Right, float Top);

/// <summary>How large the map is and how much of it is played on, as <c>war3map.w3i</c> has it.</summary>
/// <param name="Playable">The playable area.</param>
/// <param name="Camera">Where the camera's target keeps to.</param>
/// <param name="Left">The tiles left of the playable area.</param>
/// <param name="Bottom">The tiles below the playable area.</param>
/// <param name="Right">The tiles right of the playable area.</param>
/// <param name="Top">The tiles above the playable area.</param>
public sealed record MapBounds(MapRect Playable, MapRect Camera, int Left, int Bottom, int Right, int Top)
{
    /// <summary>The bounds of a map; null without its info.</summary>
    public static MapBounds? Of(MapEnvironment terrain, MapInfo? info)
    {
        if (info?.CameraBoundsComplements is not { } margins)
        {
            return null;
        }

        var camera = info.CameraBounds;
        return new MapBounds(
            new MapRect(
                terrain.Left + (margins.Left * 128f),
                terrain.Bottom + (margins.Bottom * 128f),
                terrain.Right - (margins.Right * 128f),
                terrain.Top - (margins.Top * 128f)),
            new MapRect(camera.BottomLeft.X, camera.BottomLeft.Y, camera.TopRight.X, camera.TopRight.Y),
            margins.Left,
            margins.Bottom,
            margins.Right,
            margins.Top);
    }
}

/// <summary>A new size and playable area for the map.</summary>
/// <param name="AddLeft">Tiles added to its left side; taken off when negative.</param>
/// <param name="AddBottom">Tiles added to its bottom side.</param>
/// <param name="AddRight">Tiles added to its right side.</param>
/// <param name="AddTop">Tiles added to its top side.</param>
/// <param name="Left">The tiles left of the playable area.</param>
/// <param name="Bottom">The tiles below the playable area.</param>
/// <param name="Right">The tiles right of the playable area.</param>
/// <param name="Top">The tiles above the playable area.</param>
public sealed record BoundsEdit(int AddLeft, int AddBottom, int AddRight, int AddTop, int Left, int Bottom, int Right, int Top);

/// <summary>
/// The map's size and camera bounds, as World Editor's dialog of that name sets them. What stays on the map keeps its
/// coordinates; a new corner is like the nearest old one; a thing or region that ends up outside is removed, but a start
/// location moves inside. The terrain, its pathing and shadows, the info and the placed things change as one undo step.
/// </summary>
public sealed partial class TerrainEditor
{
    /// <summary>The least tiles across a map is each way.</summary>
    public const int LeastSize = 32;

    /// <summary>The most tiles across a map is each way.</summary>
    public const int MostSize = 480;

    /// <summary>A map's size goes in steps of so many tiles.</summary>
    public const int SizeStep = 32;

    // The least tiles across a playable area: the camera's bounds, 8 fewer, still span some.
    private const int LeastPlayable = 16;

    // The camera's target keeps so many tiles inside the playable area, as in every map of the install.
    private const int CameraInX = 4;
    private const int CameraInY = 2;

    /// <summary>The map's size and playable area; null when it has no info file.</summary>
    public MapBounds? Bounds => MapBounds.Of(_terrain, _info);

    /// <summary>The map's info, with what the Terrain Editor changed of it.</summary>
    public MapInfo? Info => _info;

    /// <summary>The shadows baked for Classic, cut to the map's size; null when it has none.</summary>
    public byte[]? Shadows => _shadows;

    /// <summary>Gives the map another size or playable area.</summary>
    /// <exception cref="ArgumentException">It would be too small, too large or not in steps, or the map has no info file.</exception>
    public void SetBounds(BoundsEdit edit)
    {
        EndStroke();
        var info = _info ?? throw new ArgumentException(Texts.Get("app.terrain.noFile", ("name", InfoFile)));
        var (width, height) = ((int)_terrain.Width + edit.AddLeft + edit.AddRight, (int)_terrain.Height + edit.AddBottom + edit.AddTop);
        bool Fits(int size, int old) => size == old || (size is >= LeastSize and <= MostSize && size % SizeStep == 0);
        if (!Fits(width, (int)_terrain.Width) || !Fits(height, (int)_terrain.Height))
        {
            throw new ArgumentException(Texts.Get(
                "app.terrain.boundsSize", ("least", Digits(LeastSize)), ("most", Digits(MostSize)), ("step", Digits(SizeStep))));
        }

        if (Math.Min(Math.Min(edit.Left, edit.Right), Math.Min(edit.Bottom, edit.Top)) < 0
            || width - edit.Left - edit.Right < LeastPlayable || height - edit.Bottom - edit.Top < LeastPlayable)
        {
            throw new ArgumentException(Texts.Get("app.terrain.boundsPlayable", ("least", Digits(LeastPlayable))));
        }

        var before = Extent.Of(this);
        var after = Resized(before, info, edit, width, height);
        Take(after);

        // The cells of the tiles that are new, or that the playable area took in or left out.
        if (_pathingFile != null)
        {
            var (old, wide) = (before.Margins, (int)before.Width);
            bool Outside(RectangleMargins margins, int column, int row, int w, int h) =>
                column < margins.Left || row < margins.Bottom || column >= w - margins.Right || row >= h - margins.Top;
            _pathing.Rebuild(_cells, 0, 0, width - 1, height - 1, (column, row) =>
            {
                var (i, j) = (column - edit.AddLeft, row - edit.AddBottom);
                return i < 0 || j < 0 || i >= wide || j >= before.Height
                    || Outside(old, i, j, wide, (int)before.Height) != Outside(after.Margins, column, row, width, height);
            });
        }

        _infoEdited = true;
        Version++;
        _session.Record(() => Restore(before), () => Restore(after));
    }

    private void Restore(Extent extent)
    {
        Take(extent);
        Version++;
    }

    // Makes the map as large as `extent` has it, and has the page read the scene again.
    private void Take(Extent extent)
    {
        extent.Put(this);
        SyncStarts();
        _stamps = StampsOf();
        TilesChanged();
        CliffsChanged();
        _unseen.Tiles = _unseen.Cliffs = _unseen.Things = _unseen.Marks = true;
    }

    // The map `before` with tiles added to its sides and other margins round its playable area.
    private Extent Resized(Extent before, MapInfo info, BoundsEdit edit, int width, int height)
    {
        var (oldWidth, oldHeight) = ((int)before.Width, (int)before.Height);
        var margins = new RectangleMargins(edit.Left, edit.Right, edit.Bottom, edit.Top);
        var (left, bottom) = (before.Left - (edit.AddLeft * 128f), before.Bottom - (edit.AddBottom * 128f));
        var (right, top) = (left + (width * 128f), bottom + (height * 128f));

        var corners = new List<TerrainTile>((width + 1) * (height + 1));
        for (var row = 0; row <= height; row++)
        {
            for (var column = 0; column <= width; column++)
            {
                var (i, j) = (column - edit.AddLeft, row - edit.AddBottom);
                var inside = i >= 0 && j >= 0 && i <= oldWidth && j <= oldHeight;
                var like = before.Corners[(Math.Clamp(j, 0, oldHeight) * (oldWidth + 1)) + Math.Clamp(i, 0, oldWidth)];
                var corner = new TerrainTile();
                CornerState.Of(like).Put(corner);
                corner.IsRamp = inside && like.IsRamp;
                corner.IsBoundary = inside && like.IsBoundary;
                corner.IsEdgeTile = column < width && row < height
                    && (column < margins.Left || row < margins.Bottom || column >= width - margins.Right || row >= height - margins.Top);
                if (!inside)
                {
                    GroundTools.Vary(corner, GroundTools.AnyVariation());
                }

                corners.Add(corner);
            }
        }

        // A quarter tile's byte each: what is still on the map, moved to its place.
        byte[] Moved(byte[] cells)
        {
            var moved = new byte[width * height * 16];
            for (var y = 0; y < height * 4; y++)
            {
                for (var x = 0; x < width * 4; x++)
                {
                    var (i, j) = (x - (edit.AddLeft * 4), y - (edit.AddBottom * 4));
                    if (i >= 0 && j >= 0 && i < oldWidth * 4 && j < oldHeight * 4)
                    {
                        moved[(y * width * 4) + x] = cells[(j * oldWidth * 4) + i];
                    }
                }
            }

            return moved;
        }

        bool Inside(Vector3 at) => at.X >= left && at.Y >= bottom && at.X <= right && at.Y <= top;
        var units = new List<UnitData>();
        foreach (var unit in before.Units ?? [])
        {
            if (Inside(unit.Position))
            {
                units.Add(unit);
            }
            else if (IsStart(unit))
            {
                var moved = (UnitData)Copy(unit);
                moved.Position = new Vector3(
                    Math.Clamp(unit.Position.X, left + ((margins.Left + CameraInX) * 128f), right - ((margins.Right + CameraInX) * 128f)),
                    Math.Clamp(unit.Position.Y, bottom + ((margins.Bottom + CameraInX) * 128f), top - ((margins.Top + CameraInX) * 128f)),
                    unit.Position.Z);
                units.Add(moved);
            }
        }

        return new Extent(
            (uint)width,
            (uint)height,
            left,
            bottom,
            corners,
            _pathingFile == null ? before.Cells : Moved(before.Cells),
            before.Shadows == null ? null : before.Shadows.Length == oldWidth * oldHeight * 16 ? Moved(before.Shadows) : before.Shadows,
            margins,
            new Quadrilateral(
                left + ((margins.Left + CameraInX) * 128f),
                right - ((margins.Right + CameraInX) * 128f),
                top - ((margins.Top + CameraInY) * 128f),
                bottom + ((margins.Bottom + CameraInY) * 128f)),
            width - margins.Left - margins.Right,
            height - margins.Bottom - margins.Top,
            before.Doodads?.Where(doodad => Inside(doodad.Position)).ToList(),
            before.Units == null ? null : units,
            before.Regions?.Where(region => region.Right > left && region.Left < right && region.Top > bottom && region.Bottom < top).ToList());
    }

    private static string Digits(int number) => number.ToString(CultureInfo.InvariantCulture);

    // Everything that a change of size changes.
    private sealed record Extent(
        uint Width,
        uint Height,
        float Left,
        float Bottom,
        List<TerrainTile> Corners,
        byte[] Cells,
        byte[]? Shadows,
        RectangleMargins Margins,
        Quadrilateral Camera,
        int PlayableWidth,
        int PlayableHeight,
        List<DoodadData>? Doodads,
        List<UnitData>? Units,
        List<Region>? Regions)
    {
        public static Extent Of(TerrainEditor editor) => new(
            editor._terrain.Width,
            editor._terrain.Height,
            editor._terrain.Left,
            editor._terrain.Bottom,
            [.. editor._terrain.TerrainTiles],
            editor._cells,
            editor._shadows,
            editor._info!.CameraBoundsComplements ?? new RectangleMargins(0, 0, 0, 0),
            editor._info.CameraBounds,
            editor._info.PlayableMapAreaWidth,
            editor._info.PlayableMapAreaHeight,
            editor._doodads?.Doodads.ToList(),
            editor._units?.Units.ToList(),
            editor._regions?.Regions.ToList());

        public void Put(TerrainEditor editor)
        {
            var (terrain, info) = (editor._terrain, editor._info!);
            (terrain.Width, terrain.Height, terrain.Left, terrain.Bottom) = (Width, Height, Left, Bottom);
            Refill(terrain.TerrainTiles, Corners);
            (editor._cells, editor._shadows) = (Cells, Shadows);
            (info.CameraBoundsComplements, info.CameraBounds) = (Margins, Camera);
            (info.PlayableMapAreaWidth, info.PlayableMapAreaHeight) = (PlayableWidth, PlayableHeight);
            if (Doodads != null)
            {
                Refill(editor._doodads!.Doodads, Doodads);
            }

            if (Units != null)
            {
                Refill(editor._units!.Units, Units);
            }

            if (Regions != null)
            {
                Refill(editor._regions!.Regions, Regions);
            }
        }
    }
}
