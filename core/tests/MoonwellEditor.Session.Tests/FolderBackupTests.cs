namespace MoonwellEditor.Session.Tests;

/// <summary>The backups of a folder whose saves fail, because another program holds one of its files.</summary>
public sealed class FolderBackupTests
{
    [Fact]
    public void A_save_that_wrote_nothing_leaves_no_backup()
    {
        using var files = TextMap.Folder("a");
        var map = TextMap.Open(files, "a");
        for (var version = 1; version <= 3; version++)
        {
            map.Text("a").Set("version " + version);
            map.Save();
        }

        Assert.Equal(["old", "version 1", "version 2"], Backups(files, "a"));
        map.Text("a").Set("version 4");
        using (Hold(files, "a"))
        {
            for (var i = 0; i < 10; i++)
            {
                Assert.Equal(MapError.MapFile, TextMap.Refused(() => map.Save()));
            }
        }

        Assert.Equal(["a"], Directory.GetFiles(files.Folder).Select(Path.GetFileName));
        map.Save();

        Assert.Equal(["old", "version 1", "version 2", "version 3"], Backups(files, "a"));
    }

    [Fact]
    public void A_save_that_wrote_a_file_keeps_its_backup()
    {
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b");
        map.Text("a").Set("new");
        map.Text("b").Set("new");

        // The first writes a, and the second has only b to write.
        using (Hold(files, "b"))
        {
            Assert.Equal(MapError.MapFile, TextMap.Refused(() => map.Save()));
            Assert.Equal(MapError.MapFile, TextMap.Refused(() => map.Save()));
        }

        Assert.Equal("new", File.ReadAllText(files.File("a")));
        Assert.Equal(["old"], Backups(files, "a"));
    }

    private static FileStream Hold(TempMap files, string name) =>
        new(files.File(name), FileMode.Open, FileAccess.Read, FileShare.Read);

    // What a file was at each save, the oldest first.
    private static List<string> Backups(TempMap files, string name) =>
    [
        .. Directory.GetDirectories(files.Folder + ".backup").Order(StringComparer.Ordinal)
            .Select(folder => File.ReadAllText(Path.Combine(folder, name))),
    ];
}
