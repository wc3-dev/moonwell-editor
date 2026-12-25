namespace MoonwellEditor.Files.Tests;

public sealed class FailedWriteTests
{
    [Fact]
    public void A_write_that_fails_leaves_no_temporary_file()
    {
        using var files = TempMap.Of(null);

        // A folder of that name, so that the file cannot be put there on any system.
        Directory.CreateDirectory(Path.Combine(files.Folder, "war3map.w3u"));
        var map = MapFolder.Open(files.Map);

        Assert.ThrowsAny<Exception>(() => map.Write([("war3map.w3u", [1, 2, 3])]));

        Assert.Empty(Directory.GetFiles(files.Folder));
    }
}
