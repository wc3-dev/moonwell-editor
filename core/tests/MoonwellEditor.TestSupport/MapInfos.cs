using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.TestSupport;

/// <summary>Files with a map's info (<c>war3map.w3i</c>) as the World Editors of different times wrote them.</summary>
public static class MapInfos
{
    /// <summary>One of a Reign of Chaos map, which does not say that it is one.</summary>
    public static byte[] ReignOfChaos => Of(MapInfoFormatVersion.v18);

    /// <summary>
    /// The info file of the fixtures in a format. It says Forsaken Kingdom for its data version, where the format has room for one.
    /// </summary>
    /// <param name="format">The format.</param>
    public static byte[] Of(MapInfoFormatVersion format)
    {
        using var reader = new BinaryReader(new MemoryStream(Fixtures.Bytes("map-info/war3map.w3i")));
        var info = reader.ReadMapInfo();
        info.FormatVersion = format;
        info.GameDataVersion = GameDataVersion.ForsakenKingdom;
        var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes))
        {
            writer.Write(info);
        }

        return bytes.ToArray();
    }
}
