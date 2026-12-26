using System.Buffers.Binary;
using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>Files unpacked by the editor itself, against the same ones as Moonwell's reader gives them.</summary>
public sealed class PackedFilesTests
{
    // Of each kind some, from the start of the game's list and from its middle: textures in several modes, models, tables, text.
    [InstallTheory]
    [InlineData("ReplaceableTextures/", ".dds")]
    [InlineData("ReplaceableTextures/", ".blp")]
    [InlineData("Units/", ".dds")]
    [InlineData("Units/", ".mdx")]
    [InlineData("Units/", ".slk")]
    [InlineData("Doodads/", ".mdx")]
    [InlineData("UI/", ".txt")]
    public void A_file_is_the_one_Moonwell_reads_whole_or_short(string folder, string extension)
    {
        const int Of = 25;
        const int Side = 256;
        using var files = GameFiles.Open(GameInstall.Find()!);
        using var packed = new PackedFiles(files.Storage);
        var all = new[] { "sd", "hd" }.SelectMany(mode => files.List(folder, mode, extension)).Distinct().ToList();
        Assert.NotEmpty(all);

        var different = all.Take(Of).Concat(all.Skip(all.Count / 2).Take(Of)).Select(name => files.Find(name)!).Distinct().Where(path =>
        {
            var whole = files.Storage.Read(path)!;
            return !packed.Read(path)!.AsSpan().SequenceEqual(whole)
                || !packed.ReadShort(path, Side)!.AsSpan().SequenceEqual(ShortDds.Of(whole, Side));
        });

        Assert.Empty(different);
    }

    // A version of Moonwell's reader that keeps other things to itself would have it read them all, which nothing else shows.
    [InstallFact]
    public void Textures_and_models_are_not_left_to_Moonwell()
    {
        using var files = GameFiles.Open(GameInstall.Find()!);
        using var packed = new PackedFiles(files.Storage);

        foreach (var name in files.List("Units/", "hd", ".dds").Take(20).Concat(files.List("Units/", "hd", ".mdx").Take(20)))
        {
            Assert.NotNull(packed.Read(files.Find(name)!));
            Assert.NotNull(packed.ReadShort(files.Find(name)!, 256));
        }

        Assert.Equal(0, packed.Left);
    }

    [InstallFact]
    public void A_file_the_game_does_not_have_is_none()
    {
        using var files = GameFiles.Open(GameInstall.Find()!);
        using var packed = new PackedFiles(files.Storage);

        Assert.Null(packed.Read("no/such.dds"));
        Assert.Null(packed.ReadShort("no/such.dds", 256));
    }

    // 64 by 32, with all its images: each has a number of its own in every byte.
    [Theory]
    [InlineData("DXT1", 8, 16, 1 + 2 * 1 + 1 + 1 + 1)] // 16 by 8 is 4 by 2 blocks, then 2 by 1 and three of one
    [InlineData("DXT5", 16, 8, 2 + 1 + 1 + 1)]
    [InlineData("ATI2", 16, 1, 1)]
    public void A_short_texture_has_its_header_and_its_small_images(string kind, int block, int side, int least)
    {
        var file = Dds(kind, block, 64, 32, 7);

        var made = ShortDds.Of(file, side);

        Assert.Equal(file[..ShortDds.Header], made[..ShortDds.Header]);
        Assert.Equal(file[^(made.Length - ShortDds.Header)..], made[ShortDds.Header..]);
        Assert.InRange((made.Length - ShortDds.Header) / block, least, file.Length / block / 2);
        var first = made[ShortDds.Header];
        Assert.Equal(side, 64 >> first); // the first of them is the largest that is no longer than that
    }

    [Fact]
    public void One_that_is_small_or_no_such_texture_stays_whole()
    {
        var file = Dds("DXT1", 8, 64, 32, 7);
        Assert.Same(file, ShortDds.Of(file, 64));
        var one = Dds("DXT1", 8, 64, 32, 1);
        Assert.Same(one, ShortDds.Of(one, 16));
        var other = Dds("DX10", 16, 64, 32, 7);
        Assert.Same(other, ShortDds.Of(other, 16));
        var cut = file[..^8];
        Assert.Same(cut, ShortDds.Of(cut, 16));
        byte[] tiny = [1, 2, 3];
        Assert.Same(tiny, ShortDds.Of(tiny, 16));
    }

    // Bytes of an image are its number from the largest, 0.
    private static byte[] Dds(string kind, int block, int width, int height, int images)
    {
        var header = new byte[ShortDds.Header];
        "DDS "u8.CopyTo(header);
        void Put(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(at), value);
        Put(8, images > 1 ? 0x20000 : 0);
        Put(12, height);
        Put(16, width);
        Put(28, images);
        System.Text.Encoding.ASCII.GetBytes(kind).CopyTo(header, 84);
        return
        [
            .. header,
            .. Enumerable.Range(0, images).SelectMany(image => Enumerable.Repeat(
                (byte)image, (Math.Max(width >> image, 1) + 3) / 4 * ((Math.Max(height >> image, 1) + 3) / 4) * block)),
        ];
    }
}
