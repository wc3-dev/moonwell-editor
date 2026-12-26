using System.Text;

namespace MoonwellEditor.TerrainRules;

/// <summary>
/// The lights of an MDX model from before Reforged, version 800, which the reader of lights does not know: it has no number
/// before the attenuation and none of the six for shadows and falloff after the ambient intensity.
/// </summary>
internal static class OldLights
{
    private const int Old = 800;
    private const int New = 1800;

    // The attenuation, the colour, the intensity, the ambient colour and its intensity: ten numbers.
    private const int Known = 10 * sizeof(float);

    // What World Editor's own lights have for the falloff, and no light from the sky, of which the old ones know nothing.
    private static readonly float[] Rest = [0, 0, 0, 0.0005f, 0, 1e-5f];

    /// <summary>The model with its lights in Reforged's layout; as it is when it is not an old one.</summary>
    public static byte[] Renewed(byte[] mdx)
    {
        if (!mdx.AsSpan().StartsWith("MDLX"u8))
        {
            return mdx;
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("MDLX"u8);
        var old = false;
        for (var at = 4; at + 8 <= mdx.Length;)
        {
            var tag = Encoding.ASCII.GetString(mdx, at, 4);
            var data = mdx.AsSpan(at + 8, BitConverter.ToInt32(mdx, at + 4));
            at += 8 + data.Length;
            if (tag == "VERS")
            {
                old = BitConverter.ToInt32(data) == Old;
                if (!old)
                {
                    return mdx;
                }

                data = BitConverter.GetBytes(New);
            }

            var chunk = tag == "LITE" && old ? Lights(data) : data;
            writer.Write(Encoding.ASCII.GetBytes(tag));
            writer.Write(chunk.Length);
            writer.Write(chunk);
        }

        return stream.ToArray();
    }

    private static ReadOnlySpan<byte> Lights(ReadOnlySpan<byte> chunk)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        while (chunk.Length > 0)
        {
            var size = BitConverter.ToInt32(chunk);
            var light = chunk[..size];
            // Its size, its node with that one's size, and its type.
            var head = 4 + BitConverter.ToInt32(light[4..]) + 4;
            writer.Write(size + sizeof(int) + (Rest.Length * sizeof(float)));
            writer.Write(light[4..head]);
            writer.Write(0);
            writer.Write(light.Slice(head, Known));
            foreach (var number in Rest)
            {
                writer.Write(number);
            }

            writer.Write(light[(head + Known)..]);
            chunk = size > 0 ? chunk[size..] : throw new InvalidDataException("A light of no size.");
        }

        return stream.ToArray();
    }
}
