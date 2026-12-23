using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>
/// Decodes icons of the Warcraft III install on this computer, read with Moonwell's reader. Moonwell's own tests check the
/// reader.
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
}
