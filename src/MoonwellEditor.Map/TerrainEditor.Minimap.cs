using System.Drawing;
using MoonwellEditor.Assets;
using MoonwellEditor.Files;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map;

/// <summary>
/// The minimap's picture (<c>war3mapMap.blp</c>, 256 by 256) and the marks on it before the game starts
/// (<c>war3map.mmp</c>), as World Editor makes them: both show the playable area, letterboxed when it is not square. The
/// marks are the start locations in their players' colours, the gold mines, and the neutral buildings whose type says it
/// shows on the minimap (read from the install's 273 maps, 2026-12-22).
/// </summary>
public sealed partial class TerrainEditor
{
    /// <summary>How many pixels the minimap's picture is each way.</summary>
    public const int MinimapSize = 256;

    private const string MinimapFile = "war3mapMap.blp";
    private const string MarksFile = "war3map.mmp";
    private const string GoldMine = "ngol";

    // The game's colours of players 1 to 24, 0xRRGGBB; the marks of the install's maps hold the first twelve.
    private static readonly int[] PlayerColors =
    [
        0xFF0303, 0x0042FF, 0x1BE7BA, 0x550081, 0xFFFC00, 0xFF8A0D, 0x21C000, 0xE45CB0, 0x949697, 0x7EC0F2, 0x106247, 0x4F2B05,
        0x9C0000, 0x0000C3, 0x00EBFF, 0xBD00FF, 0xECCD87, 0xF7A58B, 0xBFFF81, 0xDBB8EB, 0x4F5055, 0xECF0FF, 0x00781E, 0xA56F34,
    ];

    private (byte[] Picture, byte[] Marks)? _minimap;

    /// <summary>
    /// Gives the map a new minimap picture, 256 by 256 pixels, and the marks its placed things make now, as one undo step.
    /// </summary>
    /// <param name="pixels">The picture's rows from the top, four bytes a pixel: red, green, blue and one not used.</param>
    /// <exception cref="ArgumentException">The picture is of another size.</exception>
    public void SetMinimap(byte[] pixels)
    {
        EndStroke();
        if (pixels.Length != MinimapSize * MinimapSize * 4)
        {
            throw new ArgumentException($"The minimap's picture is {MinimapSize} by {MinimapSize} pixels.");
        }

        var before = _minimap ?? (_store.Read(MinimapFile) is { } picture && _store.Read(MarksFile) is { } marks ? (picture, marks) : null);
        var file = new MapPreviewIcons(MapPreviewIconsFormatVersion.v0);
        file.Icons.AddRange(MinimapMarks());
        var after = (BlpWriter.Write(new Rgba(MinimapSize, MinimapSize, pixels)), Write(writer => writer.Write(file)));
        _session.Track(MinimapFile);
        _session.Track(MarksFile);
        void Put((byte[], byte[])? minimap)
        {
            _minimap = minimap;
            Version++;
        }

        Put(after);
        _session.Record(() => Put(before), () => Put(after));
    }

    /// <summary>The marks the placed things make on the minimap.</summary>
    internal IReadOnlyList<PreviewIcon> MinimapMarks()
    {
        var bounds = Bounds?.Playable ?? new MapRect(_terrain.Left, _terrain.Bottom, _terrain.Right, _terrain.Top);
        var (width, height) = (bounds.Right - bounds.Left, bounds.Top - bounds.Bottom);
        var scale = MinimapSize / Math.Max(width, height);
        var (across, up) = ((MinimapSize - (width * scale)) / 2f, (MinimapSize - (height * scale)) / 2f);
        var marks = new List<PreviewIcon>();
        foreach (var unit in _units?.Units ?? [])
        {
            var id = unit.TypeId.ToRawcode();
            PreviewIconType? type = IsStart(unit) ? PreviewIconType.PlayerStartLocation
                : id == GoldMine ? PreviewIconType.GoldMine
                : unit.OwnerId >= NeutralHostile && ViewOf(PlaceKind.Unit, id) is { } view && Placed.Text(view, "unbm", "sd", 0) == "1"
                    ? PreviewIconType.NeutralBuilding
                    : null;
            if (type is { } kind)
            {
                var colour = kind == PreviewIconType.PlayerStartLocation && unit.OwnerId < PlayerColors.Length
                    ? PlayerColors[unit.OwnerId]
                    : 0xFFFFFF;
                marks.Add(new PreviewIcon
                {
                    IconType = kind,
                    X = (int)MathF.Floor(((unit.Position.X - bounds.Left) * scale) + across),
                    Y = (int)MathF.Ceiling(MinimapSize - ((unit.Position.Y - bounds.Bottom) * scale) - up),
                    Color = Color.FromArgb(255, (colour >> 16) & 255, (colour >> 8) & 255, colour & 255),
                });
            }
        }

        return marks;
    }
}
