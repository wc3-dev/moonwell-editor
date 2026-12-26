using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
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
/// 273 maps, 2026-12-22).
/// </summary>
internal static class Minimap
{
    private const int White = 0xFFFFFF;

    /// <summary>Gives the map a picture, and the marks that its placed things make now.</summary>
    public static void Set(TerrainEdit edit, SetMinimapArgs args) => edit.SetMinimap(Of(edit.State, args));

    /// <summary>The files of a picture, and of the marks that the map's placed things make now.</summary>
    /// <exception cref="RefusedException">The picture is of another size, or the map's units could not be read.</exception>
    public static MinimapFiles Of(TerrainState state, SetMinimapArgs args)
    {
        var size = ToolRules.MinimapSize;
        if (args.Pixels.Length != size * size * 4)
        {
            throw new RefusedException(MessageError.BadRequest, "The minimap's picture is of another size.");
        }

        // The marks are made from the units: without those, a save would lose the marks the map has.
        state.NeedFile(MapUnits.FileName);
        return new MinimapFiles(BlpWriter.Write(new Rgba(size, size, args.Pixels)), Bytes([.. MarksOf(state)]));
    }

    /// <summary>A minimap with the marks that the map's placed things make now; itself when it has those.</summary>
    public static MinimapFiles Marked(TerrainState state, MinimapFiles minimap)
    {
        var marks = MarksOf(state).ToList();
        return Read(minimap.Marks) is { } there && there.Select(Key).Order().SequenceEqual(marks.Select(Key).Order())
            ? minimap
            : minimap with { Marks = Bytes(marks) };

        static (PreviewIconType, int, int, int) Key(PreviewIcon mark) => (mark.IconType, mark.X, mark.Y, mark.Color.ToArgb());
    }

    /// <summary>The marks a map's placed things make.</summary>
    public static IEnumerable<PreviewIcon> MarksOf(TerrainState state)
    {
        var terrain = state.NeedGround().Terrain;
        var bounds = MapBounds.Of(terrain, state.Info)?.Playable ?? new MapRect(terrain.Left, terrain.Bottom, terrain.Right, terrain.Top);
        var (width, height) = (bounds.Right - bounds.Left, bounds.Top - bounds.Bottom);
        var size = (float)ToolRules.MinimapSize;
        var scale = size / Math.Max(width, height);
        var (across, up) = ((size - (width * scale)) / 2f, (size - (height * scale)) / 2f);
        foreach (var unit in state.Things.All.Values.OfType<UnitData>())
        {
            if (KindOf(state, unit) is not { } kind)
            {
                continue;
            }

            var color = kind == PreviewIconType.PlayerStartLocation && unit.OwnerId < PlayerRules.Colors.Count
                ? PlayerRules.Colors[unit.OwnerId]
                : White;
            yield return new PreviewIcon
            {
                IconType = kind,
                X = (int)MathF.Floor(((unit.Position.X - bounds.Left) * scale) + across),
                Y = (int)MathF.Ceiling(size - ((unit.Position.Y - bounds.Bottom) * scale) - up),
                Color = Color.FromArgb(255, (color >> 16) & 255, (color >> 8) & 255, color & 255),
            };
        }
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

    // The marks of a file; null when it cannot be read.
    private static List<PreviewIcon>? Read(byte[] file)
    {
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

    private static PreviewIconType? KindOf(TerrainState state, UnitData unit)
    {
        var id = unit.TypeId.ToRawcode();
        return unit.IsStart() ? PreviewIconType.PlayerStartLocation
            : id == ThingRules.GoldMine ? PreviewIconType.GoldMine
            : UnitOwner.Of(unit) >= PlayerRules.NeutralHostile && !unit.IsItem()
                && state.LooksIn(GraphicsMode.Sd).Find(ObjectKind.Unit, id)?.Text("unbm") == "1" ? PreviewIconType.NeutralBuilding
            : null;
    }
}
