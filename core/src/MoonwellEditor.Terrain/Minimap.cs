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
    public static void Set(TerrainEdit edit, SetMinimapArgs args)
    {
        var size = ToolRules.MinimapSize;
        if (args.Pixels.Length != size * size * 4)
        {
            throw new RefusedException(MessageError.BadRequest, "The minimap's picture is of another size.");
        }

        // The marks are made from the units: without those, a save would lose the marks the map has.
        edit.State.NeedFile(MapUnits.FileName);
        var marks = new MapPreviewIcons(MapPreviewIconsFormatVersion.v0);
        marks.Icons.AddRange(MarksOf(edit.State));
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write(marks);
        }

        edit.SetMinimap(new MinimapFiles(BlpWriter.Write(new Rgba(size, size, args.Pixels)), stream.ToArray()));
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
