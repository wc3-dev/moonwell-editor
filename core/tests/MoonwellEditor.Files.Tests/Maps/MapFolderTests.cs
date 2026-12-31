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
    public void Junctions_inside_a_map_folder_are_neither_followed_nor_written_through()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Files.Tests", Guid.NewGuid().ToString("N"));
        var mapPath = Path.Combine(root, "map");
        var outside = Path.Combine(root, "outside");
        var junction = Path.Combine(mapPath, "out");
        var loop = Path.Combine(mapPath, "loop");
        Directory.CreateDirectory(mapPath);
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "secret.txt"), "secret");
        try
        {
            CreateJunction(junction, outside);
            var map = MapFolder.Open(mapPath);

            Assert.Empty(map.Sizes());
            Assert.Null(map.Read(@"out\secret.txt"));
            Assert.False(map.Has(@"out\secret.txt"));
            Assert.Equal("missing", map.Stamp(@"out\secret.txt"));
            Assert.Throws<ArgumentException>(() => map.Write([(@"out\secret.txt", [1, 2])]));
            Assert.Equal("secret", File.ReadAllText(Path.Combine(outside, "secret.txt")));

            // Cyclic junction pointing back to the map folder must not recurse infinitely.
            CreateJunction(loop, mapPath);
            Assert.Empty(map.Sizes());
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
