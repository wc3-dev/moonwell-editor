using System.Diagnostics;
namespace MoonwellEditor.Files.Tests;

/// <summary>What a save leaves when the editor is killed in the middle of it.</summary>
public sealed class CutOffSaveTests
{
    [Fact]
    public void A_folder_says_which_files_were_not_put_in_place_and_keeps_them()
    {
        using var files = TempMap.Of("we-3.0");
        Assert.Null(CutOffSave.Problem(MapStore.Open(files.Map)));
        Put(files, ".war3map.wts.writing", @"war3mapImported\.Sword.blp.writing");
        var before = Now(files);

        var map = MapStore.Open(files.Map);

        Assert.Equal(
            "A save of this map was cut off, so some of its files can be older than others. It left in the map's folder what it did not "
            + @"put in place: .war3map.wts.writing, war3mapImported\.Sword.blp.writing. Delete that once the map is as you want it.",
            CutOffSave.Problem(map));
        Assert.Equal(before, Now(files));
        Assert.DoesNotContain(map.Sizes().Keys, name => name.EndsWith(".writing", StringComparison.Ordinal));
    }

    [Fact]
    public void Files_of_the_users_with_such_names_are_not_taken_for_what_a_save_left()
    {
        using var files = TempMap.Of("we-3.0");
        Put(files, "foo.blp.writing", ".writing", ".gitignore", @".git\.index.writing", @".a.writing\b");

        Assert.Null(CutOffSave.Problem(MapStore.Open(files.Map)));
    }

    [Fact]
    public void A_link_back_to_the_maps_folder_is_not_gone_into()
    {
        using var files = TempMap.Of("we-3.0");
        Put(files, ".war3map.wts.writing");
        using var made = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", PathOf(files, "again"), files.Folder])
        {
            RedirectStandardOutput = true,
        })!;
        made.WaitForExit();
        Assert.Equal(0, made.ExitCode);

        try
        {
            Assert.Contains("put in place: .war3map.wts.writing. Delete", CutOffSave.Problem(MapStore.Open(files.Map)), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(PathOf(files, "again"));
        }
    }

    [Fact]
    public void A_folders_next_save_goes_over_what_one_left()
    {
        using var files = TempMap.Of("we-3.0");
        Put(files, ".war3map.wts.writing", ".war3map.w3u.writing");
        var units = Fixtures.Bytes("we-3.0/war3map.w3u");
        var map = MapStore.Open(files.Map);

        map.Write([("war3map.wts", [1, 2, 3])]);

        Assert.Equal([1, 2, 3], map.Read("war3map.wts"));
        Assert.Equal(units, map.Read("war3map.w3u"));
        Assert.False(File.Exists(PathOf(files, ".war3map.wts.writing")));
        Assert.Contains(".war3map.w3u.writing", CutOffSave.Problem(map), StringComparison.Ordinal);

        var copy = new MapPlace(Path.Combine(files.Root, "copy"), true);
        MapCopy.Write(map, [], copy);
        Assert.Null(CutOffSave.Problem(MapStore.Open(copy.Path)));
        Assert.True(File.Exists(PathOf(files, ".war3map.w3u.writing")));
    }

    [Theory]
    [InlineData(".saving", "the new map, which may not be whole")]
    [InlineData(".replacing", "the map from before that save")]
    public void An_archive_says_what_is_beside_it_and_its_next_save_works(string ending, string what)
    {
        using var files = TempMap.OfArchive();
        Assert.Null(CutOffSave.Problem(MapStore.Open(files.Map)));
        var left = files.Map + ending;
        File.WriteAllBytes(left, [1, 2, 3]);
        var before = Now(files);

        var map = MapStore.Open(files.Map);

        Assert.Equal(
            $"A save of this map was cut off. It left {left} ({what}). The next save deletes that: to keep it, move it away first.",
            CutOffSave.Problem(map));
        Assert.Equal(before, Now(files));

        map.Write([("war3map.w3u", [1, 2, 3])]);
        Assert.Equal([1, 2, 3], MapStore.Open(files.Map).Read("war3map.w3u"));
        Assert.Null(CutOffSave.Problem(map));
        Assert.Equal([files.Map], Directory.GetFiles(files.Folder));
    }

    // As when the editor is killed right when the new archive takes the map's place.
    [Fact]
    public void An_archive_that_is_gone_is_told_with_where_it_is()
    {
        using var files = TempMap.OfArchive();
        var (old, made) = (files.Map + ".replacing", files.Map + ".saving");
        File.Copy(files.Map, made);
        File.Move(files.Map, old);
        var before = Now(files);

        Assert.Equal(
            $"There is no map at {files.Map}: a save of it was cut off. It left {old} (the map from before that save) and {made} (the new "
            + "map, which may not be whole). To open what is there, rename it to Sample.w3x.",
            Assert.Throws<FileNotFoundException>(() => MapStore.Open(files.Map)).Message);
        Assert.Equal(File.GetAttributes(old), CutOffSave.AttributesOf(files.Map));
        Assert.Equal(before, Now(files));

        File.Delete(made);
        Assert.Contains($"It left {old} (", Assert.Throws<FileNotFoundException>(() => MapStore.Open(files.Map)).Message, StringComparison.Ordinal);

        File.Delete(old);
        Assert.Equal(
            $"There is no map folder or archive at {files.Map}.",
            Assert.Throws<FileNotFoundException>(() => MapStore.Open(files.Map)).Message);
        Assert.Throws<FileNotFoundException>(() => CutOffSave.AttributesOf(files.Map));
    }

    private static string PathOf(TempMap files, string name) => Path.Combine(files.Folder, name);

    private static void Put(TempMap files, params string[] names)
    {
        foreach (var name in names)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathOf(files, name))!);
            File.WriteAllText(PathOf(files, name), name);
        }
    }

    private static List<string> Now(TempMap files) =>
    [
        .. Directory.GetFiles(files.Folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(path => $"{path} {Convert.ToHexString(File.ReadAllBytes(path))} {File.GetLastWriteTimeUtc(path):O}"),
    ];
}
