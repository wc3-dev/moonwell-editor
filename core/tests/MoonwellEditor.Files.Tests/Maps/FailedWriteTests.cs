namespace MoonwellEditor.Files.Tests;

public sealed class FailedWriteTests : IDisposable
{
    private static readonly DateTime Then = new(2001, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private readonly TempMap _files = TempMap.Of(null);

    public void Dispose() => _files.Dispose();

    [Fact]
    public void A_write_that_fails_leaves_no_temporary_file()
    {
        // A folder of that name, so that the file cannot be put there on any system.
        Directory.CreateDirectory(Path.Combine(_files.Folder, "war3map.w3u"));

        var failed = Fail(("war3map.w3u", [1, 2, 3]));

        Assert.Equal("war3map.w3u", failed.Name);
        Assert.Empty(Directory.GetFiles(_files.Folder));
    }

    // Replaced, deleted, new, in a folder of its own or not, and where a file was a folder's name.
    [Fact]
    public void A_write_that_fails_puts_every_file_back()
    {
        Put("replaced", "deleted", @"in\replaced", @"in\deleted", @"alone\deleted", "turned", @"back\file", "last");
        var before = Now();

        using (HalfSave.Hold(PathOf("last")))
        {
            var failed = Fail(
                ("replaced", [1]), (@"in\replaced", [1]), ("new", [1]), (@"in\new", [1]), (@"far\in\new", [1]), ("turned", null),
                (@"turned\file", [1]), (@"back\file", null), ("back", [1]), ("deleted", null), (@"in\deleted", null),
                (@"alone\deleted", null), ("last", [1]), ("never", [1]));
            Assert.Equal(("last", 0), (failed.Name, failed.Left.Count));
        }

        Assert.Equal(before, Now());
    }

    // As with a full disk: nothing has taken its place then.
    [Fact]
    public void No_file_is_replaced_before_all_new_ones_are_on_the_disk()
    {
        Put("first", "last");
        var before = Now();
        Directory.CreateDirectory(PathOf(".last.writing"));
        var map = MapFolder.Open(_files.Map);
        var first = "";
        map.BeforePuttingBack = () => first = File.ReadAllText(PathOf("first"));

        Assert.Throws<MapFolderException>(() => map.Write([("first", [1]), ("last", [1])]));

        Assert.Equal("first", first);
        Directory.Delete(PathOf(".last.writing"));
        Assert.Equal(before, Now());
    }

    [Fact]
    public void What_cannot_be_put_back_is_named()
    {
        Put("replaced", "deleted", "last");
        var map = MapFolder.Open(_files.Map);

        MapFolderException? failed = null;
        HalfSave.Run(map, "last", () =>
            failed = Assert.Throws<MapFolderException>(() => map.Write([("replaced", [1]), ("new", [1]), ("deleted", null), ("last", [1])])));

        Assert.Equal(["replaced", "new"], failed!.Left);
        Assert.Equal([1], map.Read("replaced"));
        Assert.Equal("deleted"u8.ToArray(), map.Read("deleted"));
        Assert.Equal("last"u8.ToArray(), map.Read("last"));
        Assert.Equal(4, Directory.GetFiles(_files.Folder).Length);
    }

    [Fact]
    public void A_file_whose_name_ends_in_writing_is_kept_when_the_other_file_is_written()
    {
        Put("foo.blp", "foo.blp.writing");
        var map = MapFolder.Open(_files.Map);

        map.Write([("foo.blp", [1, 2, 3])]);

        Assert.Equal([1, 2, 3], File.ReadAllBytes(PathOf("foo.blp")));
        Assert.Equal("foo.blp.writing", File.ReadAllText(PathOf("foo.blp.writing")));
    }

    [Fact]
    public void Writing_both_a_file_and_its_writing_sibling_keeps_each_content()
    {
        var map = MapFolder.Open(_files.Map);

        map.Write([("foo.writing", [2]), ("foo", [1])]);

        Assert.Equal([1], File.ReadAllBytes(PathOf("foo")));
        Assert.Equal([2], File.ReadAllBytes(PathOf("foo.writing")));
    }

    private MapFolderException Fail(params (string Name, byte[]? Bytes)[] files) =>
        Assert.Throws<MapFolderException>(() => MapFolder.Open(_files.Map).Write(files));

    private string PathOf(string name) => Path.Combine(_files.Folder, name.Replace('\\', Path.DirectorySeparatorChar));

    // Files that hold their own names.
    private void Put(params string[] names)
    {
        foreach (var path in names.Select(name => (Name: name, Path: PathOf(name))))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path.Path)!);
            File.WriteAllText(path.Path, path.Name);
            File.SetLastWriteTimeUtc(path.Path, Then);
        }
    }

    // The folders, and the files with what is in them and their times.
    private List<string> Now() =>
    [
        .. Directory.GetFileSystemEntries(_files.Folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(path => Directory.Exists(path) ? path : $"{path} {File.ReadAllText(path)} {File.GetLastWriteTimeUtc(path):O}"),
    ];
}
