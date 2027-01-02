namespace MoonwellEditor.Files.Tests;

public sealed class MapFolderTests
{
    [Fact]
    public void Map_folder_reads_writes_deletes_and_stamps()
    {
        var path = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Files.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            var stamp = new DateTime(2001, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            foreach (var file in Directory.GetFiles(Path.Combine(Fixtures.Root, "we-3.0")))
            {
                var copy = Path.Combine(path, Path.GetFileName(file));
                File.Copy(file, copy);
                File.SetLastWriteTimeUtc(copy, stamp.AddHours(-1));
            }

            File.SetLastWriteTimeUtc(Path.Combine(path, "war3map.wts"), stamp);
            File.WriteAllText(Path.Combine(path, "notes.txt"), "not a map file");
            var map = MapFolder.Open(path);

            Assert.Equal(path, map.Path);
            Assert.Equal(Fixtures.Bytes("we-3.0/war3map.w3u"), map.Read("war3map.w3u"));
            Assert.Null(map.Read("war3map.w3o"));
            Assert.False(map.IsArchive);
            var units = map.Stamp("war3map.w3u");
            var strings = map.Stamp("war3map.wts");
            Assert.StartsWith(stamp.Ticks + ":", strings);
            Assert.Equal(strings, map.Stamp("war3map.wts"));
            Assert.Equal("missing", map.Stamp("war3map.w3o"));

            map.Write([("war3map.w3u", [1, 2, 3]), ("war3mapSkin.w3u", null), ("war3map.w3o", null)]);

            Assert.Equal([1, 2, 3], map.Read("war3map.w3u"));
            Assert.Null(map.Read("war3mapSkin.w3u"));
            Assert.False(File.Exists(Path.Combine(path, "war3mapSkin.w3u")));
            Assert.NotEqual(units, map.Stamp("war3map.w3u"));
            Assert.Equal("missing", map.Stamp("war3mapSkin.w3u"));
            Assert.Equal(strings, map.Stamp("war3map.wts"));

            // A name that no file of a map can have is that of a file it has not, but nothing is written by one.
            foreach (var bad in new[] { @"..\war3map.w3u", @"war3mapImported\\Gone.mdx", @"Textures\", "" })
            {
                Assert.Null(map.Read(bad));
                Assert.Null(((IMapStore)map).ReadAll([bad])[bad]);
                Assert.Equal("missing", map.Stamp(bad));
                map.Write([(bad, null)]);
                Assert.Throws<ArgumentException>(() => map.Write([("war3map.w3o", [1]), (bad, [1])]));
            }

            Assert.Null(map.Read("war3map.w3o"));
            Assert.Equal(path, MapFolder.Open(path + Path.DirectorySeparatorChar).Path);
            Assert.Throws<DirectoryNotFoundException>(() => MapFolder.Open(Path.Combine(path, "missing")));
        }
        finally
        {
            Directory.Delete(path, true);
        }
    }

    [Fact]
    public void Another_program_can_delete_a_file_but_not_write_into_it_while_it_is_read()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "MoonwellEditor.Files.Tests", Guid.NewGuid().ToString("N"))).FullName;
        var path = Path.Combine(folder, "war3map.j");
        File.WriteAllBytes(path, [1, 2, 3]);

        using var read = MapFolder.OpenRead(path);
        Assert.Throws<IOException>(() => File.WriteAllBytes(path, [4]));
        Directory.Delete(folder, true);

        Assert.False(Directory.Exists(folder));
        Assert.Equal(1, read.ReadByte());
    }

    [Fact]
    public void Linked_folders_are_read_saved_and_copied_while_loops_stop()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Files.Tests", Guid.NewGuid().ToString("N"));
        var mapPath = Path.Combine(root, "map");
        var shared = Path.Combine(root, "shared");
        var copyPath = Path.Combine(root, "copy");
        var imported = Path.Combine(mapPath, "war3mapImported");
        var junction = Path.Combine(imported, "shared");
        var loop = Path.Combine(mapPath, "loop");
        Directory.CreateDirectory(imported);
        Directory.CreateDirectory(shared);
        File.WriteAllText(Path.Combine(shared, "asset.txt"), "before");
        try
        {
            CreateJunction(junction, shared);
            CreateJunction(loop, mapPath);
            var map = MapFolder.Open(mapPath);

            // Linked shared folder is listed, read, saved, and copied, while the cyclic junction stops.
            Assert.Equal([@"war3mapImported\shared\asset.txt"], map.Sizes().Keys);
            Assert.Equal("before"u8.ToArray(), map.Read(@"war3mapImported\shared\asset.txt"));

            map.Write([(@"war3mapImported\shared\asset.txt", "after"u8.ToArray())]);
            Assert.Equal("after", File.ReadAllText(Path.Combine(shared, "asset.txt")));

            MapCopy.Write(map, [], new MapPlace(copyPath, Folder: true));
            Assert.Equal("after", File.ReadAllText(Path.Combine(copyPath, "war3mapImported", "shared", "asset.txt")));
        }
        finally
        {
            if (Directory.Exists(loop))
            {
                Directory.Delete(loop);
            }

            if (Directory.Exists(junction))
            {
                Directory.Delete(junction);
            }

            Directory.Delete(root, true);
        }

        static void CreateJunction(string link, string target)
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c mklink /J \"{link}\" \"{target}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
            })!;
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }
    }
}
