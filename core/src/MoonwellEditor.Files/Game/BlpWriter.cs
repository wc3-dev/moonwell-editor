using System.Text;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// Writes an image as a BLP1 texture with a palette of 256 colors and no transparency, one size only: the plainest
/// kind the game reads. The palette is a median cut: the box of colors with the widest channel is split at its
/// middle color until there are enough boxes, and each box's average is its color.
/// </summary>
public static class BlpWriter
{
    private const int Colors = 256;

    /// <summary>The image as a BLP file; its transparency is left out.</summary>
    public static byte[] Write(Rgba image)
    {
        var counts = new Dictionary<int, int>();
        for (var at = 0; at < image.Pixels.Length; at += 4)
        {
            var color = (image.Pixels[at] << 16) | (image.Pixels[at + 1] << 8) | image.Pixels[at + 2];
            counts[color] = counts.GetValueOrDefault(color) + 1;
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
        var start = (int)stream.Position + (32 * sizeof(int)) + (Colors * sizeof(int));
        for (var size = 0; size < 16; size++)
        {
            writer.Write(size == 0 ? start : 0);
        }

        for (var size = 0; size < 16; size++)
        {
            writer.Write(size == 0 ? image.Width * image.Height : 0);
        }

        for (var index = 0; index < Colors; index++)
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

    // At most 256 colors, 0xRRGGBB, and the number of the one each color of the image takes.
    private static (List<int> Palette, Dictionary<int, int> Numbers) Palette(Dictionary<int, int> counts)
    {
        var boxes = new List<List<int>> { counts.Keys.ToList() };
        while (boxes.Count < Colors)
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

                var pixels = box.Sum(color => (long)counts[color]);
                foreach (var channel in (int[])[16, 8, 0])
                {
                    var width = box.Max(color => (color >> channel) & 255) - box.Min(color => (color >> channel) & 255);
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

            var split = boxes[widest].OrderBy(color => (color >> shift) & 255).ToList();
            var half = split.Sum(color => (long)counts[color]) / 2;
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
            var pixels = box.Sum(color => (long)counts[color]);
            foreach (var color in box)
            {
                numbers[color] = number;
            }

            int Average(int channel) =>
                pixels == 0 ? 0 : (int)(box.Sum(color => (long)((color >> channel) & 255) * counts[color]) / pixels);
            return (Average(16) << 16) | (Average(8) << 8) | Average(0);
        }).ToList();
        return (palette, numbers);
    }
}
