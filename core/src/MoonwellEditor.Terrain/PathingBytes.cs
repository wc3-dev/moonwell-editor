using War3Net.Build.Environment;

namespace MoonwellEditor.Terrain;

/// <summary>
/// Where units can walk, fly and build, as <c>war3map.wpm</c> has it: int32 columns and int32 rows of cells, little-endian,
/// then a byte a cell, row by row from the bottom left. A cell is 32 by 32; its bits are <see cref="PathingRules"/>.
/// </summary>
internal static class PathingBytes
{
    /// <summary>The bytes of a map's pathing; no cells for a map without the file.</summary>
    public static byte[] Write(MapPathingMap? pathing)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var whole = pathing != null && pathing.Cells.Count == pathing.Width * pathing.Height;
        writer.Write(whole ? (int)pathing!.Width : 0);
        writer.Write(whole ? (int)pathing!.Height : 0);
        foreach (var cell in whole ? pathing!.Cells : [])
        {
            writer.Write((byte)cell);
        }

        writer.Flush();
        return stream.ToArray();
    }
}

/// <summary>What the bits of a cell in <c>/terrain/pathing</c> say, for both sides.</summary>
public static class PathingRules
{
    /// <summary>A cell's side.</summary>
    public static int CellSize => 32;

    /// <summary>Units cannot walk here.</summary>
    public static int NotWalkable => 0x02;

    /// <summary>Units cannot fly here.</summary>
    public static int NotFlyable => 0x04;

    /// <summary>Buildings cannot stand here.</summary>
    public static int NotBuildable => 0x08;

    /// <summary>Ships cannot float here.</summary>
    public static int NotFloatable => 0x40;
}
