using System.Text;

namespace MoonwellEditor.Assets;

/// <summary>
/// Writes an image as a BLP1 texture with a palette of 256 colours and no transparency, one size only: the plainest
/// kind the game reads. The palette is a median cut: the box of colours with the widest channel is split at its
/// middle colour until there are enough boxes, and each box's average is its colour.
/// </summary>
public static class BlpWriter
{
    private const int Colours = 256;

    /// <summary>The image as a BLP file; its transparency is left out.</summary>
    public static byte[] Write(Rgba image)
    {
        var counts = new Dictionary<int, int>();
        for (var at = 0; at < image.Pixels.Length; at += 4)
        {
            var colour = (image.Pixels[at] << 16) | (image.Pixels[at + 1] << 8) | image.Pixels[at + 2];
            counts[colour] = counts.GetValueOrDefault(colour) + 1;
        }

        var (palette, numbers) = Palette(counts);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Encoding.ASCII.GetBytes("BLP1"));
        writer.Write(1); // a palette
        writer.Write(0); // bits of transparency
        writer.Write(image.Width);
        writer.Write(image.Height);
        writer.Write(5);
        writer.Write(0); // no smaller sizes
        var start = (int)stream.Position + (32 * sizeof(int)) + (Colours * sizeof(int));
        for (var size = 0; size < 16; size++)
        {
            writer.Write(size == 0 ? start : 0);
        }

        for (var size = 0; size < 16; size++)
        {
            writer.Write(size == 0 ? image.Width * image.Height : 0);
        }

        for (var index = 0; index < Colours; index++)
        {
            writer.Write(index < palette.Count ? palette[index] : 0); // blue in the lowest byte, then green, red and 0
        }

        for (var at = 0; at < image.Pixels.Length; at += 4)
        {
            writer.Write((byte)numbers[(image.Pixels[at] << 16) | (image.Pixels[at + 1] << 8) | image.Pixels[at + 2]]);
        }

        writer.Flush();
        return stream.ToArray();
    }

    // At most 256 colours, 0xRRGGBB, and the number of the one each colour of the image takes.
    private static (List<int> Palette, Dictionary<int, int> Numbers) Palette(Dictionary<int, int> counts)
    {
        var boxes = new List<List<int>> { counts.Keys.ToList() };
        while (boxes.Count < Colours)
        {
            // The box with the widest channel, weighed by how much of the image it is.
            var (widest, shift, score) = (-1, 0, 0L);
            for (var index = 0; index < boxes.Count; index++)
            {
                var box = boxes[index];
                if (box.Count < 2)
                {
                    continue;
                }

                var pixels = box.Sum(colour => (long)counts[colour]);
                foreach (var channel in (int[])[16, 8, 0])
                {
                    var width = box.Max(colour => (colour >> channel) & 255) - box.Min(colour => (colour >> channel) & 255);
                    if (width * pixels > score)
                    {
                        (widest, shift, score) = (index, channel, width * pixels);
                    }
                }
            }

            if (widest < 0)
            {
                break;
            }

            var split = boxes[widest].OrderBy(colour => (colour >> shift) & 255).ToList();
            var half = split.Sum(colour => (long)counts[colour]) / 2;
            var (at, seen) = (0, 0L);
            while (at < split.Count - 1 && (at == 0 || seen + counts[split[at]] <= half))
            {
                seen += counts[split[at++]];
            }

            boxes[widest] = split[..at];
            boxes.Add(split[at..]);
        }

        var numbers = new Dictionary<int, int>();
        var palette = boxes.Select((box, number) =>
        {
            var pixels = box.Sum(colour => (long)counts[colour]);
            foreach (var colour in box)
            {
                numbers[colour] = number;
            }

            int Average(int channel) =>
                pixels == 0 ? 0 : (int)(box.Sum(colour => (long)((colour >> channel) & 255) * counts[colour]) / pixels);
            return (Average(16) << 16) | (Average(8) << 8) | Average(0);
        }).ToList();
        return (palette, numbers);
    }
}
