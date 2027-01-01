using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>
/// Decodes icons of the Warcraft III install on this computer, read with Moonwell's reader, and pictures made here. Moonwell's
/// own tests check the reader.
/// </summary>
public sealed class TexturesTests
{
    [InstallFact]
    public void Icons_decode_to_images()
    {
        using var files = GameFiles.Open(GameInstall.Find()!);

        var dds = Textures.Decode(files.Read(@"ReplaceableTextures\CommandButtons\BTNPeasant.blp")!)!;
        Assert.Equal((64, 64), (dds.Width, dds.Height));
        Assert.Contains(dds.Pixels.Chunk(4), pixel => pixel[0] + pixel[1] + pixel[2] > 100);

        var blp = files.List("ReplaceableTextures/CommandButtons/", "sd", ".blp");
        Assert.NotEmpty(blp);
        var image = Textures.Decode(files.Read(blp[0])!)!;
        Assert.True(image.Width > 0 && image.Pixels.Length == image.Width * image.Height * 4);

        var png = Textures.Png(dds);
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, png[..4]);
    }

    [Fact]
    public void A_damaged_dds_gives_no_image()
    {
        var header = new byte[128];
        "DDS "u8.CopyTo(header);
        Assert.Null(Textures.Decode(header));
        Assert.Null(Textures.Decode([.. "DDS "u8, .. new byte[200]]));
    }

    // The picture World Editor made of a map whose ground is all brown dirt. It is a JPEG.
    [Fact]
    public void The_minimap_of_a_map_of_dirt_is_brown()
    {
        var image = Textures.Decode(MapArchive.Open(Fixtures.PathOf("we-heavy-archive/ObjectEditorTest.w3x")).Read("war3mapMap.blp")!)!;

        double Mean(int channel) => image.Pixels.Where((_, at) => at % 4 == channel).Average(value => value);
        Assert.True(Mean(0) > Mean(2), $"red is {Mean(0):F0}, blue is {Mean(2):F0}");
    }

    // World Editor's minimap of a map that is not square, and many an icon, say that they have no alpha, and have a 0 there.
    [Theory]
    [InlineData(0, 255)]
    [InlineData(8, 0)]
    public void A_jpeg_has_blue_first_and_an_alpha_only_when_its_header_says_so(int alphaBits, byte alpha)
    {
        var image = Textures.Decode(JpegBlp(alphaBits, blue: 16, green: 64, red: 240, alpha: 0))!;

        Assert.Equal((8, 8), (image.Width, image.Height));
        Assert.All(image.Pixels.Chunk(4), pixel => Assert.Equal<byte>([240, 64, 16, alpha], pixel));
    }

    [Fact]
    public void A_jpeg_whose_frame_is_not_marked_as_one_gives_no_image()
    {
        var file = JpegBlp(8, 1, 2, 3, 4);
        file[file.AsSpan().IndexOf<byte>([0xFF, 0xC0]) + 1] = 0xFE; // a comment's mark

        Assert.Null(Textures.Decode(file));
    }

    // A small file can be a JPEG of any size, and the size in the BLP's own header says nothing of that.
    [Theory]
    [InlineData(4096, 4096, true)]
    [InlineData(8192, 2048, true)]
    [InlineData(4096, 4104, false)]
    [InlineData(65535, 264, false)]
    public void A_jpeg_of_more_pixels_than_any_picture_of_the_game_gives_no_image(int width, int height, bool isShown)
    {
        var file = Damaged(Damaged(JpegBlp(0, 16, 64, 240, 0, width, height), 12, 8), 16, 8);
        Assert.InRange(file.Length, 0, 1_000_000);

        var size = Textures.Decode(file) is { } image ? (image.Width, image.Height) : default;

        Assert.Equal(isShown ? (width, height) : default, size);
        Assert.Equal(isShown, Textures.SizeOf(file) == (width, height));
    }

    [Fact]
    public void No_kind_of_picture_is_decoded_that_is_too_large()
    {
        const int Side = 4096;
        byte[] Dds(int height) => With(
            [.. "DDS "u8, .. new byte[124 + (Side * height / 2)]],
            (4, 124), (8, 0x1007), (12, height), (16, Side), (76, 32), (80, 4), (84, 0x31545844));

        // The colours of the palette come after the header.
        byte[] Palette(int height) => With(
            [.. "BLP1"u8, .. new byte[1180 - 4 + (Side * height)]], (4, 1), (12, Side), (16, height), (28, 1180), (92, Side * height));

        byte[] InRuns(int height) =>
            [.. Tga(10, Side, height, 8, 0), .. Enumerable.Repeat<byte[]>([0xFF, 7], Side / 128 * height).SelectMany(run => run)];

        foreach (var picture in new[] { Dds, Palette, InRuns })
        {
            Assert.Equal((Side, 16), Textures.Decode(picture(16)) is { } image ? (image.Width, image.Height) : default);
            Assert.Equal((Side, Side), Textures.SizeOf(picture(Side)));
            Assert.Null(Textures.Decode(picture(Side + 4)));
        }

        static byte[] With(byte[] file, params (int At, int Number)[] numbers)
        {
            foreach (var (at, number) in numbers)
            {
                BitConverter.GetBytes(number).CopyTo(file, at);
            }

            return file;
        }
    }

    // Seen in 3.0.1: no other has as many pixels, and no other that is a JPEG.
    [InstallTheory]
    [InlineData(@"TerrainArt\LordaeronFall\Lordf_Dirt_Normal.dds", 4096, 2048)]
    [InlineData(@"UI\GoblinRace\GoblinRaceLeaderboard.blp", 2083, 916)]
    public void The_games_largest_pictures_are_shown(string path, int width, int height)
    {
        var image = Textures.Decode(TestGame.Files.File(path, GraphicsMode.De)!)!;

        Assert.Equal((width, height), (image.Width, image.Height));
    }

    // Each is a number of the header that says how much room something takes.
    [Theory]
    [InlineData(12, 0)] // the width
    [InlineData(12, int.MaxValue)]
    [InlineData(16, 0x100000)] // the height
    [InlineData(92, -1)] // the length of the first image
    [InlineData(92, 0x40000000)]
    public void A_blp_with_a_damaged_header_gives_no_image(int at, int number)
    {
        var file = BlpWriter.Write(new Rgba(8, 8, new byte[8 * 8 * 4]));
        Assert.NotNull(Textures.Decode(file));

        Assert.Null(Textures.Decode(Damaged(file, at, number)));
        Assert.Null(Textures.Decode(file[..100]));
    }

    // Pfim did not come to an end with most of these, or took gigabytes.
    [Theory]
    [InlineData(12, 0x1000040)] // the height
    [InlineData(16, 0x1000040)] // the width
    [InlineData(16, 0)]
    [InlineData(28, 0x1000040)] // how many smaller images there are
    [InlineData(28, 0x10000000)]
    public async Task A_dds_with_a_damaged_header_gives_no_image(int at, int number)
    {
        byte[] file = [.. "DDS "u8, .. new byte[124], .. new byte[8]];
        foreach (var (place, value) in new[] { (4, 124), (8, 0x1007), (12, 4), (16, 4), (76, 32), (80, 4), (84, 0x31545844) })
        {
            file = Damaged(file, place, value);
        }

        Assert.Equal((4, 4), Textures.Decode(file) is { } image ? (image.Width, image.Height) : default);

        Assert.Null(await Task.Run(() => Textures.Decode(Damaged(file, at, number))).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Theory]
    [InlineData(0x20, new byte[] { 255, 0, 0, 255, 0, 0, 255, 255, 0, 255, 0, 255, 255, 255, 255, 255 })]
    [InlineData(0, new byte[] { 0, 255, 0, 255, 255, 255, 255, 255, 255, 0, 0, 255, 0, 0, 255, 255 })]
    public void A_tga_starts_with_its_top_row_when_its_header_says_so_and_else_with_the_bottom_one(byte order, byte[] pixels)
    {
        // Blue first: red and blue, then green and white.
        byte[] rows = [0, 0, 255, 255, 0, 0, 0, 255, 0, 255, 255, 255];

        Assert.Equal(pixels, Textures.Decode([.. Tga(2, 2, 2, 24, order), .. rows])!.Pixels);
        Assert.Equal(pixels, Textures.Decode([.. Tga(10, 2, 2, 24, order), 1, .. rows[..6], 1, .. rows[6..]])!.Pixels);
    }

    // As files from before TGA 2.0 have it (such as one in the map Assault The Throne). Pfim wrote past the end of its memory then,
    // which ended the program.
    [Fact]
    public void A_run_of_a_tga_can_go_on_in_the_next_row()
    {
        var image = Textures.Decode([.. Tga(10, 16, 16, 24, 0), 255, 255, 0, 255, 255, 255, 0, 255])!;

        Assert.Equal(16 * 16, image.Pixels.Length / 4);
        Assert.All(image.Pixels.Chunk(4), pixel => Assert.Equal<byte>([255, 0, 255, 255], pixel));
    }

    // The first two ended the program too.
    [Theory]
    [InlineData(10, 4, 0, new byte[] { 0x83, 255, 0, 255 })]
    [InlineData(10, 0, 4, new byte[] { 0x83, 255, 0, 255 })]
    [InlineData(10, 65535, 65535, new byte[] { 0x83, 255, 0, 255 })]
    [InlineData(10, 4, 1, new byte[] { 0x82, 255, 0, 255 })] // no fourth pixel
    [InlineData(10, 4, 1, new byte[] { 0x83, 255, 0 })]
    [InlineData(10, 4, 1, new byte[] { 0x03, 255, 0, 255 })]
    [InlineData(2, 4, 1, new byte[] { 255, 0, 255 })]
    public void A_tga_without_all_its_pixels_gives_no_image(byte type, int width, int height, byte[] pixels) =>
        Assert.Null(Textures.Decode([.. Tga(type, width, height, 24, 0), .. pixels]));

    private static byte[] Tga(byte type, int width, int height, byte bits, byte order) =>
        [0, 0, type, 0, 0, 0, 0, 0, 0, 0, 0, 0, (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), bits, order];

    private static byte[] Damaged(byte[] file, int at, int number)
    {
        var damaged = file.ToArray();
        BitConverter.GetBytes(number).CopyTo(damaged, at);
        return damaged;
    }

    // A BLP that is all of one colour, as a JPEG with four channels.
    private static byte[] JpegBlp(int alphaBits, byte blue, byte green, byte red, byte alpha, int width = 8, int height = 8)
    {
        // For each channel, how far its mean is from 128, times 8: the length of that number in 4 bits, then the number, then a 0
        // for "nothing else".
        var bits = string.Concat(new[] { blue, green, red, alpha }.Select(value =>
        {
            var mean = (value - 128) * 8;
            var length = 32 - int.LeadingZeroCount(Math.Abs(mean));
            return $"{length:b4}{(mean < 0 ? mean + (1 << length) - 1 : mean).ToString($"b{length}")}0";
        }));

        // That was the first 8 by 8 pixels. All others are as those before them: five bits of 0 for each channel.
        var others = ((((width + 7) / 8) * ((height + 7) / 8)) - 1) * 4 * 5;
        var end = (bits.Length + 7) / 8 * 8;
        var data = bits.PadRight(end, others == 0 ? '1' : '0').Chunk(8).Select(each => Convert.ToByte(new string(each), 2))
            .SelectMany(each => each == 255 ? new byte[] { 255, 0 } : [each])
            .Concat(new byte[Math.Max(bits.Length + others - end + 7, 0) / 8]);
        byte[] jpeg =
        [
            0xFF, 0xD8,
            0xFF, 0xDB, 0, 67, 0, .. Enumerable.Repeat((byte)1, 64), // divides by 1
            0xFF, 0xC0, 0, 20, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 4, 1, 0x11, 0, 2, 0x11, 0, 3, 0x11, 0, 4, 0x11, 0,
            0xFF, 0xC4, 0, 31, 0, 0, 0, 0, 12, .. new byte[12], .. Enumerable.Range(0, 12).Select(each => (byte)each), // 12 codes of 4 bits
            0xFF, 0xC4, 0, 20, 0x10, 1, .. new byte[15], 0, // one code of 1 bit
            0xFF, 0xDA, 0, 14, 4, 1, 0, 2, 0, 3, 0, 4, 0, 0, 63, 0, .. data,
            0xFF, 0xD9,
        ];
        var header = new byte[160];
        "BLP1"u8.CopyTo(header);
        foreach (var (at, number) in new[] { (8, alphaBits), (12, width), (16, height), (28, 160), (92, jpeg.Length) })
        {
            header = Damaged(header, at, number);
        }

        return [.. header, .. jpeg];
    }
}
