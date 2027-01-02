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
/// players' colours, the gold mines, and the neutral buildings whose type says it shows on the minimap (all but 3 of some 9,000 marks of
/// the install's 471 maps, to the pixel, 3.0.1). A map whose units are in its script alone keeps the marks that it has
/// (<see cref="KeptMarks"/>).
/// </summary>
internal static class Minimap
{
    private const int White = 0xFFFFFF;

    // World Editor marks the undead's as well, and the map's own types made from either (all 471 of the game's maps, 3.0.1).
    private const string HauntedGoldMine = "ugol";

    // World Editor marks no neutral building of these races, as a Power Generator or a Fountain of Power, though its type asks for it; those
    // of the naga, the creeps and no race it does (all 145 and 2,732 of them in the same maps).
    private static readonly string[] Unmarked = ["human", "orc", "undead", "nightelf", "demon"];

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
        let color = kind != PreviewIconType.PlayerStartLocation || unit.OwnerId < 0 || unit.OwnerId > PlayerRules.NeutralPassive ? White
            : unit.OwnerId < PlayerRules.Colors.Count ? PlayerRules.Colors[unit.OwnerId]
            : PlayerRules.NeutralColor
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
        var (left, bottom, across, up) = LieOf(bounds);

        // One outside the playable area goes toward it, as whole numbers are cut off. The order of these steps tells which pixel it is.
        return new PreviewIcon
        {
            IconType = mark.Kind,
            X = left + (int)((mark.At.X - bounds.Left) / (bounds.Right - bounds.Left) * across),
            Y = ToolRules.MinimapSize - bottom - (int)((mark.At.Y - bounds.Bottom) / (bounds.Top - bounds.Bottom) * up),
            Color = Color.FromArgb(255, (mark.Color >> 16) & 255, (mark.Color >> 8) & 255, mark.Color & 255),
        };
    }

    /// <summary>A mark of a file, in the middle of the pixel that it has there.</summary>
    public static MinimapMark MarkOf(PreviewIcon icon, MapRect bounds)
    {
        var (left, bottom, across, up) = LieOf(bounds);
        return new MinimapMark(icon.IconType, icon.Color.ToArgb() & 0xFFFFFF, new Vector2(
            bounds.Left + (Middle(icon.X - left) / across * (bounds.Right - bounds.Left)),
            bounds.Bottom + (Middle(ToolRules.MinimapSize - bottom - icon.Y) / up * (bounds.Top - bounds.Bottom))));

        static float Middle(int pixel) => pixel < 0 ? pixel - 0.5f : pixel + 0.5f;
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

    // How many pixels wide the empty edges are left and right, and below and above, and how many are between them each way.
    private static (int Left, int Bottom, int Across, int Up) LieOf(MapRect bounds)
    {
        var (width, height) = (bounds.Right - bounds.Left, bounds.Top - bounds.Bottom);
        var scale = ToolRules.MinimapSize / Math.Max(width, height);
        var (left, bottom) = (Edge(width), Edge(height));
        return (left, bottom, ToolRules.MinimapSize - (2 * left), ToolRules.MinimapSize - (2 * bottom));

        int Edge(float side) => (int)MathF.Round((ToolRules.MinimapSize - (side * scale)) / 2f);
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
                && state.LooksIn(GraphicsMode.Sd).Find(ObjectKind.Unit, id) is { } look
                && look.Text("unbm") == "1" && !Unmarked.Contains(look.Text("urac")) ? PreviewIconType.NeutralBuilding
            : null;
    }
}
