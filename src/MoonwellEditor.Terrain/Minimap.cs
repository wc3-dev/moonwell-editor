using System.Numerics;
using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using Color = System.Drawing.Color;

namespace MoonwellEditor.Terrain;

/// <summary>A picture for the minimap.</summary>
/// <param name="Pixels">
/// Its rows from the top, <c>ToolRules.MinimapSize</c> pixels each way, four bytes a pixel: red, green, blue and one not used.
/// </param>
public sealed record SetMinimapArgs(byte[] Pixels);

/// <summary>
/// The minimap's picture (<c>war3mapMap.blp</c>) and the marks on it before the game starts (<c>war3map.mmp</c>), as World Editor
/// makes them: both show the playable area, with an empty edge when it is not square. The marks are the start locations in their
/// players' colours, the gold mines, and the neutral buildings whose type says it shows on the minimap (read from the install's
/// 273 maps, 2026-12-22). A map whose units are in its script alone keeps the marks that it has (<see cref="KeptMarks"/>).
/// </summary>
internal static class Minimap
{
    private const int White = 0xFFFFFF;

    // World Editor marks the undead's as well, and the map's own types made from either (all 471 of the game's maps, 3.0.1).
    private const string HauntedGoldMine = "ugol";

    // What a minimap is made from: without one of these, a save would lose what the map's own has of it.
    private static readonly string[] Sources = [MapUnits.FileName, MapDoodads.FileName, MapInfo.FileName];

    /// <summary>Gives the map a picture, and the marks that its placed things make now.</summary>
    public static void Set(TerrainEdit edit, SetMinimapArgs args) => edit.SetMinimap(Of(edit.State, args));

    /// <summary>Whether all that a minimap is made from could be read.</summary>
    public static bool CanMake(TerrainState state) => state.Ground != null && Sources.All(state.IsRead);

    /// <summary>The files of a picture, and of the marks that the map's placed things make now.</summary>
    /// <exception cref="RefusedException">
    /// The picture is of another size; one of the minimap's files cannot be written; or a file could not be read that the minimap is made
    /// from.
    /// </exception>
    public static MinimapFiles Of(TerrainState state, SetMinimapArgs args)
    {
        var size = ToolRules.MinimapSize;
        if (args.Pixels.Length != size * size * 4)
        {
            throw new RefusedException(MessageError.BadRequest, "The minimap's picture is of another size.");
        }

        foreach (var source in Sources)
        {
            state.NeedRead(source);
        }

        state.NeedFile(TerrainFiles.MinimapName);
        state.NeedFile(MapPreviewIcons.FileName);
        return new MinimapFiles(BlpWriter.Write(new Rgba(size, size, args.Pixels)), Bytes([.. MarksOf(state)]));
    }

    /// <summary>A minimap with the marks that the map's placed things make now; itself when it has those.</summary>
    public static MinimapFiles Marked(TerrainState state, MinimapFiles minimap)
    {
        var marks = MarksOf(state).ToList();
        return Read(minimap.Marks) is { } there && there.Select(Key).Order().SequenceEqual(marks.Select(Key).Order())
            ? minimap
            : minimap with { Marks = Bytes(marks) };
    }

    /// <summary>The marks a map's placed things make, and those that it keeps.</summary>
    public static IEnumerable<PreviewIcon> MarksOf(TerrainState state)
    {
        var bounds = BoundsOf(state);
        var marks = MarksOfUnits(state);
        return (state.MinimapKept is { } kept ? kept.Marks.Concat(marks.Where(mark => !kept.Without.Contains(mark))) : marks)
            .Select(mark => IconOf(mark, bounds));
    }

    /// <summary>The marks a map's placed things make.</summary>
    public static IEnumerable<MinimapMark> MarksOfUnits(TerrainState state) =>
        from unit in state.Things.All.Values.OfType<UnitData>()
        let kind = KindOf(state, unit)
        where kind != null
        let color = kind == PreviewIconType.PlayerStartLocation && unit.OwnerId < PlayerRules.Colors.Count
            ? PlayerRules.Colors[unit.OwnerId]
            : White
        select new MinimapMark(kind.Value, color, new Vector2(unit.Position.X, unit.Position.Y));

    /// <summary>What of a map its minimap shows.</summary>
    public static MapRect BoundsOf(TerrainState state)
    {
        var terrain = state.NeedGround().Terrain;
        return MapBounds.Of(terrain, state.Info)?.Playable ?? new MapRect(terrain.Left, terrain.Bottom, terrain.Right, terrain.Top);
    }

    /// <summary>A mark as the file has it.</summary>
    public static PreviewIcon IconOf(MinimapMark mark, MapRect bounds)
    {
        var (scale, across, up) = LieOf(bounds);
        return new PreviewIcon
        {
            IconType = mark.Kind,
            X = (int)MathF.Floor(((mark.At.X - bounds.Left) * scale) + across),
            Y = (int)MathF.Ceiling(ToolRules.MinimapSize - ((mark.At.Y - bounds.Bottom) * scale) - up),
            Color = Color.FromArgb(255, (mark.Color >> 16) & 255, (mark.Color >> 8) & 255, mark.Color & 255),
        };
    }

    /// <summary>A mark of a file, in the middle of the pixel that it has there.</summary>
    public static MinimapMark MarkOf(PreviewIcon icon, MapRect bounds)
    {
        var (scale, across, up) = LieOf(bounds);
        return new MinimapMark(icon.IconType, icon.Color.ToArgb() & 0xFFFFFF, new Vector2(
            bounds.Left + ((icon.X + 0.5f - across) / scale), bounds.Bottom + ((ToolRules.MinimapSize - icon.Y + 0.5f - up) / scale)));
    }

    /// <summary>What tells two marks of a file apart.</summary>
    public static (PreviewIconType Kind, int X, int Y, int Color) Key(PreviewIcon mark) => (mark.IconType, mark.X, mark.Y, mark.Color.ToArgb());

    /// <summary>The marks of a file; null when there is none, or it cannot be read.</summary>
    public static List<PreviewIcon>? Read(byte[]? file)
    {
        if (file == null)
        {
            return null;
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(file));
            return reader.ReadMapPreviewIcons().Icons;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            return null;
        }
    }

    // How many pixels there are to a unit of length, and how wide the empty edges are left and right, and below and above.
    private static (float Scale, float Across, float Up) LieOf(MapRect bounds)
    {
        var (width, height) = (bounds.Right - bounds.Left, bounds.Top - bounds.Bottom);
        var scale = ToolRules.MinimapSize / Math.Max(width, height);
        return (scale, (ToolRules.MinimapSize - (width * scale)) / 2f, (ToolRules.MinimapSize - (height * scale)) / 2f);
    }

    private static byte[] Bytes(List<PreviewIcon> marks)
    {
        var file = new MapPreviewIcons(MapPreviewIconsFormatVersion.v0);
        file.Icons.AddRange(marks);
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write(file);
        }

        return stream.ToArray();
    }

    /// <summary>What mark a unit, an item or a start location has there; null for none.</summary>
    public static PreviewIconType? KindOf(TerrainState state, UnitData unit)
    {
        var id = unit.TypeId.ToRawcode();
        return unit.IsStart() ? PreviewIconType.PlayerStartLocation
            : state.BaseOf(id) is var type && (type == ThingRules.GoldMine || type == HauntedGoldMine) ? PreviewIconType.GoldMine
            : UnitOwner.Of(unit) >= PlayerRules.NeutralHostile && !unit.IsItem()
                && state.LooksIn(GraphicsMode.Sd).Find(ObjectKind.Unit, id)?.Text("unbm") == "1" ? PreviewIconType.NeutralBuilding
            : null;
    }
}
