using System.Text;
using System.Text.Json;
using MoonwellEditor.Files;
using War3Net.IO.Mpq;

namespace MoonwellEditor.Core.Tests;

/// <summary>A map's imported files through the messages of a page.</summary>
public sealed class ImportsTests : IDisposable
{
    private readonly string _disk = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "imports", Guid.NewGuid().ToString("N"));

    public ImportsTests() => Directory.CreateDirectory(_disk);

    [Fact]
    public async Task A_folder_comes_with_its_name_and_all_that_is_in_it()
    {
        using var map = await ScriptedMap.Open();
        Write(@"Icons\BTNSword.blp", [1, 2]);
        Write(@"Icons\Passive\PASShield.blp", [3]);
        Write(@"Icons\.git\config", [4]);
        Write("Ship.mdx", [5]);

        var chosen = await map.Page.Ask("imports.choose", new { folder = true, into = "war3mapImported", paths = new[] { InDisk("Icons"), InDisk("Ship.mdx") } });
        Assert.Equal(
            [@"war3mapImported\Icons\BTNSword.blp", @"war3mapImported\Icons\Passive\PASShield.blp", @"war3mapImported\Ship.mdx"],
            chosen.EnumerateArray().Select(file => file.GetProperty("path").GetString()).Order(StringComparer.Ordinal));
        Assert.Empty(await Paths(map));

        var added = await map.Page.Ask("imports.add", new { files = chosen, replace = false });
        Assert.Equal(3, added.GetProperty("added").GetArrayLength());
        Assert.Equal(0, added.GetProperty("left").GetArrayLength());

        // A folder that has its own place in a map goes there.
        Write(@"War3mapImported\a.blp", [1]);
        Assert.Equal(@"War3mapImported\a.blp", (await map.Page.Ask(
            "imports.choose", new { folder = true, into = "Icons", paths = new[] { InDisk("War3mapImported") } }))[0].GetProperty("path").GetString());

        // All of it is one edit, and what is there already is told and left out.
        added = await map.Page.Ask("imports.add", new { files = chosen.EnumerateArray().Append(JsonSerializer.SerializeToElement(new { path = "new.mdx", source = InDisk("Ship.mdx") })) });
        Assert.Equal(["new.mdx"], added.GetProperty("added").EnumerateArray().Select(path => path.GetString()));
        Assert.All(added.GetProperty("left").EnumerateArray(), left => Assert.True(left.GetProperty("taken").GetBoolean()));
        await map.Page.Ask("map.undo");
        await map.Page.Ask("map.undo");
        Assert.Empty(await Paths(map));
    }

    [Fact]
    public async Task A_file_the_page_was_given_comes_in_pieces()
    {
        using var map = await ScriptedMap.Open();
        var number = (await map.Page.Ask("imports.upload", new { bytes = Convert.ToBase64String([1, 2]) })).GetInt32();
        var other = (await map.Page.Ask("imports.upload", new { bytes = "" })).GetInt32();
        await map.Page.Ask("imports.upload", new { bytes = Convert.ToBase64String([3]), upload = number });

        await map.Page.Ask("imports.add", new { files = new[] { new { path = "a.blp", upload = number }, new { path = "empty.txt", upload = other } } });
        Assert.Equal("", await map.Save());

        Assert.Equal([1, 2, 3], map.OnDisk.Read("a.blp"));
        Assert.Empty(map.OnDisk.Read("empty.txt")!);
        var left = (await map.Page.Ask("imports.add", new { files = new[] { new { path = "b.blp", upload = number } } })).GetProperty("left");
        Assert.Equal(1, left.GetArrayLength());
    }

    [Fact]
    public async Task A_file_that_may_replace_one_of_the_map_does_not_replace_one_that_comes_with_it()
    {
        using var map = await ScriptedMap.Open();
        await Add("there.blp", 1);

        var done = await Add("there.blp", 2, "a.blp", 3, "A.blp", 4, "THERE.blp", 5);

        Assert.Equal(["there.blp", "a.blp"], done.GetProperty("added").EnumerateArray().Select(path => path.GetString()));
        Assert.Equal(
            [("A.blp", true), ("THERE.blp", true)],
            done.GetProperty("left").EnumerateArray()
                .Select(left => (left.GetProperty("path").GetString()!, left.GetProperty("taken").GetBoolean())));
        await map.Save();
        Assert.Equal([2], map.OnDisk.Read("there.blp"));
        Assert.Equal([3], map.OnDisk.Read("a.blp"));

        async Task<JsonElement> Add(params object[] pathsAndBytes)
        {
            var files = new List<object>();
            foreach (var file in pathsAndBytes.Chunk(2))
            {
                var bytes = Convert.ToBase64String([(byte)(int)file[1]]);
                files.Add(new { path = file[0], upload = (await map.Page.Ask("imports.upload", new { bytes })).GetInt32() });
            }

            return await map.Page.Ask("imports.add", new { files, replace = true });
        }
    }

    [Theory]
    [InlineData("map.open")]
    [InlineData("map.saveAs")]
    [InlineData("map.reload")]
    public async Task A_file_whose_first_piece_went_with_another_map_is_not_imported(string goesBy)
    {
        using var map = await ScriptedMap.Open();
        var upload = (await map.Page.Ask("imports.upload", new { bytes = Convert.ToBase64String([1, 2, 3]) })).GetInt32();
        await (goesBy switch
        {
            "map.open" => map.Reopen(),
            "map.saveAs" => map.Page.Ask(goesBy, new { path = InDisk("Other.w3x") }),
            _ => map.Page.Ask(goesBy, new { discard = true }),
        });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => map.Page.Ask("imports.upload", new { bytes = Convert.ToBase64String([4]), upload }));

        var done = await map.Page.Ask("imports.add", new { files = new[] { new { path = "song.mp3", upload } } });
        Assert.Empty(done.GetProperty("added").EnumerateArray());
    }

    [Fact]
    public async Task The_page_sees_an_imported_file_before_it_is_saved_and_none_that_is_gone()
    {
        using var map = await ScriptedMap.Open();
        Write("text.txt", [7]);
        await map.Page.Ask("imports.add", new { files = new[] { new { path = "text.txt", source = InDisk("text.txt") } } });

        Assert.Equal([7], (await map.Page.Core.File("/assets/file", "?path=text.txt"))!.Bytes);
        Assert.Equal(["text.txt"], Told());

        var moved = await map.Page.Ask("imports.move", new { files = new[] { new { path = "text.txt", mode = "hd", locale = "deDE", name = "ui/text.txt" } } });
        await map.Page.Ask("imports.add", new { files = new[] { new { path = @"_HD.w3mod\ui\hd.txt", source = InDisk("text.txt") } } });
        var paths = moved.GetProperty("paths").EnumerateArray().Select(path => path.GetString()).ToList();
        Assert.Equal([@"_HD.w3mod\_Locales\deDE.w3mod\ui\text.txt"], paths);
        Assert.Null(await map.Page.Core.File("/assets/file", "?path=text.txt"));
        Assert.Equal([7], (await map.Page.Core.File("/assets/file", "?path=ui/hd.txt&mode=hd"))!.Bytes);
        Assert.Null(await map.Page.Core.File("/assets/file", "?path=ui/hd.txt&mode=sd"));
        Assert.Null(await map.Page.Core.File("/assets/file", "?path=ui/hd.txt&mode=hd&exact=true"));
        Assert.Equal([7], (await map.Page.Core.File("/assets/file", "?path=_HD.w3mod/ui/hd.txt&exact=true"))!.Bytes);
        Assert.Equal(["text.txt", @"ui\hd.txt", @"ui\text.txt"], Told().Order(StringComparer.Ordinal));
        var file = (await map.Page.Ask("imports.list")).GetProperty("files").EnumerateArray().Last();
        Assert.Equal(("hd", "deDE", @"ui\text.txt", "text", 1), (
            file.GetProperty("mode").GetString(), file.GetProperty("locale").GetString(), file.GetProperty("name").GetString(),
            file.GetProperty("kind").GetString(), file.GetProperty("size").GetInt32()));

        await map.Page.Ask("imports.remove", new { paths });
        Assert.Equal([@"_HD.w3mod\ui\hd.txt"], await Paths(map));
        Assert.Equal("noFile", await map.Page.Refused("imports.remove", new { paths = new[] { "text.txt" } }));

        IEnumerable<string> Told() => map.Page.Heard("assets.changed")
            .SelectMany(told => told.GetProperty("paths").EnumerateArray()).Select(path => path.GetString()!);
    }

    [Fact]
    public async Task Files_are_exported_with_their_paths_and_nothing_is_written_over()
    {
        using var map = await ScriptedMap.Open();
        Write("a.txt", [1]);
        await map.Page.Ask("imports.add", new { files = new[] { new { path = @"x\a.txt", source = InDisk("a.txt") }, new { path = "b.txt", source = InDisk("a.txt") } } });
        Write(@"out\b.txt", [9]);

        var to = await map.Page.Ask("imports.export", new { paths = new[] { @"x\a.txt", "b.txt" }, folder = InDisk("out") });

        Assert.Equal([1], File.ReadAllBytes(InDisk(@"out\x\a.txt")));
        Assert.Equal([9], File.ReadAllBytes(InDisk(@"out\b.txt")));
        Assert.Equal("b.txt", Assert.Single(to.GetProperty("left").EnumerateArray()).GetProperty("path").GetString());

        await map.Page.Ask("imports.export", new { paths = new[] { @"x\a.txt" }, file = InDisk("one.txt") });
        Assert.Equal([1], File.ReadAllBytes(InDisk("one.txt")));
        Assert.Equal("noDialogs", await map.Page.Refused("imports.export", new { paths = new[] { "b.txt" } }));
        Assert.Empty((await map.Page.Ask(
            "imports.choose", new { folder = false, into = "", paths = new[] { InDisk("a.txt") }, extensions = new[] { ".wav" } })).EnumerateArray());
        Assert.Equal("disk", await map.Page.Refused("imports.choose", new { folder = false, into = "", paths = new[] { InDisk("nowhere") } }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task One_file_that_cannot_be_read_does_not_keep_the_others_from_being_exported(bool archive)
    {
        using var map = archive ? TempMap.OfArchive() : TempMap.Of("we-3.0");
        MapStore.Open(map.Map).Write([("a.txt", [1]), ("b.txt", new byte[5000]), ("c.txt", [3])]);
        if (archive)
        {
            Spoil(map.Map, "b.txt");
        }

        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });
        await page.Ask("imports.list");
        using (archive ? null : new FileStream(Path.Combine(map.Map, "b.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var to = await page.Ask("imports.export", new { paths = new[] { "a.txt", "b.txt", "c.txt" }, folder = InDisk("out") });

            var left = Assert.Single(to.GetProperty("left").EnumerateArray());
            Assert.Equal("b.txt", left.GetProperty("path").GetString());
            Assert.Contains("b.txt", left.GetProperty("reason").GetString());
        }

        Assert.Equal([1], File.ReadAllBytes(InDisk(@"out\a.txt")));
        Assert.False(File.Exists(InDisk(@"out\b.txt")));
        Assert.Equal([3], File.ReadAllBytes(InDisk(@"out\c.txt")));
    }

    [Fact]
    public async Task Pictures_that_another_program_puts_in_the_folder_or_takes_away_are_others_after_a_save()
    {
        static byte[] Pixel(byte blue) => [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 32, 8, blue, 0, 0, 255];
        using var map = TempMap.Of("we-3.0");
        File.WriteAllBytes(Path.Combine(map.Map, "Old.tga"), Pixel(9));
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });
        await page.Ask("imports.list");
        Assert.NotNull(await page.Core.File("/assets/icon", "?path=Old.tga&mode=de"));
        Assert.Null(await page.Core.File("/assets/icon", "?path=New.tga&mode=de"));
        page.Heard("assets.changed");
        File.Delete(Path.Combine(map.Map, "Old.tga"));
        File.WriteAllBytes(Path.Combine(map.Map, "New.tga"), Pixel(200));

        await page.Ask("objects.set", new { kind = "unit", id = "hfoo", values = new[] { new { field = "uhpm", level = 0, value = "500" } } });
        await page.Ask("map.save");

        var told = page.Heard("assets.changed").SelectMany(each => each.GetProperty("paths").EnumerateArray()).Select(path => path.GetString()!);
        Assert.Equal(["New.tga", "Old.tga"], told.Order(StringComparer.Ordinal));
        Assert.Null(await page.Core.File("/assets/icon", "?path=Old.tga&mode=de"));
        Assert.NotNull(await page.Core.File("/assets/icon", "?path=New.tga&mode=de"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task One_model_that_cannot_be_read_does_not_hold_up_the_others(bool archive)
    {
        using var map = archive ? TempMap.OfArchive() : TempMap.Of("we-3.0");
        MapStore.Open(map.Map).Write([("broken.mdx", [.. "a.txt\0"u8, .. new byte[5000]]), ("a.txt", [1])]);
        if (archive)
        {
            Spoil(map.Map, "broken.mdx");
        }

        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });

        // In a folder it is another program that has it.
        using (archive ? null : new FileStream(Path.Combine(map.Map, "broken.mdx"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Empty(await Uses("a.txt"));
            Assert.Empty((await page.Ask("imports.move", new { files = new[] { new { path = "a.txt", name = "b.txt" } } })).GetProperty("behind").EnumerateArray());
            await page.Ask("map.undo");
            Assert.Empty(await Uses("a.txt"));
        }

        // It is looked at again once it can be read.
        Assert.Equal(archive ? 0 : 1, (await Uses("a.txt")).Count());

        async Task<IEnumerable<JsonElement>> Uses(string path) =>
            (await page.Ask("imports.uses", new { paths = new[] { path } }))[0].GetProperty("uses").EnumerateArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_file_that_cannot_be_read_can_be_taken_out_or_replaced(bool replace)
    {
        using var map = TempMap.OfArchive();
        MapStore.Open(map.Map).Write([("broken.blp", new byte[5000])]);
        Spoil(map.Map, "broken.blp");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });

        if (replace)
        {
            var upload = (await page.Ask("imports.upload", new { bytes = Convert.ToBase64String([1]) })).GetInt32();
            var done = await page.Ask("imports.add", new { files = new[] { new { path = "broken.blp", upload } }, replace });
            Assert.Equal("[]", done.GetProperty("left").GetRawText());
        }
        else
        {
            await page.Ask("imports.remove", new { paths = new[] { "broken.blp" } });
        }

        await page.Ask("map.save");
        Assert.Equal(replace ? [1] : null, MapStore.Open(map.Map).Read("broken.blp"));
    }

    [Fact]
    public async Task A_file_that_cannot_be_read_keeps_its_path()
    {
        using var map = TempMap.OfArchive();
        MapStore.Open(map.Map).Write([("broken.blp", new byte[5000]), ("a.txt", [1])]);
        Spoil(map.Map, "broken.blp");
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });
        var stored = MapStore.Open(map.Map).Sizes()["broken.blp"];

        Assert.Equal("disk", await page.Refused("imports.move", new { files = new[] { new { path = "a.txt", name = "b.txt" }, new { path = "broken.blp", name = "c.blp" } } }));

        // A save carries it over as it is stored.
        await page.Ask("imports.move", new { files = new[] { new { path = "a.txt", name = "b.txt" } } });
        await page.Ask("map.save");
        var saved = MapStore.Open(map.Map);
        Assert.Equal([1], saved.Read("b.txt"));
        Assert.Equal(stored, saved.Sizes()["broken.blp"]);
        Assert.Throws<MapArchiveException>(() => saved.Read("broken.blp"));

        // Once it is gone, an undo has only its place in the list.
        await page.Ask("imports.add", new { files = new[] { new { path = "broken.blp", upload = (await page.Ask("imports.upload", new { bytes = "AQ==" })).GetInt32() } }, replace = true });
        await page.Ask("map.save");
        await page.Ask("map.undo");
        await page.Ask("map.save");
        Assert.Null(MapStore.Open(map.Map).Read("broken.blp"));
    }

    [Theory]
    [InlineData("move")]
    [InlineData("remove")]
    [InlineData("folder")]
    public async Task A_file_keeps_its_copy_for_a_language(string how)
    {
        const string name = @"war3mapImported\a.txt";
        const MpqLocale german = (MpqLocale)0x407;
        using var files = TempMap.Of(null);
        var path = Path.Combine(files.Root, "Map.w3x");
        using (var archive = new MemoryStream())
        {
            MpqArchive.Create(
                archive,
                [
                    MpqFile.New(new MemoryStream("deutsch"u8.ToArray()), name, german),
                    MpqFile.New(new MemoryStream("neutral"u8.ToArray()), name),
                ],
                new MpqArchiveCreateOptions(),
                leaveOpen: true).Dispose();
            File.WriteAllBytes(path, archive.ToArray());
        }

        if (how == "folder")
        {
            var folder = Path.Combine(files.Root, "Folder");
            Assert.Throws<IOException>(() => MapCopy.Write(MapStore.Open(path), [], new MapPlace(folder, Folder: true)));
            Assert.False(Directory.Exists(folder));
            return;
        }

        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path });
        var refused = how == "move"
            ? page.Refused("imports.move", new { files = new[] { new { path = name, name = @"war3mapImported\b.txt" } } })
            : page.Refused("imports.remove", new { paths = new[] { name } });
        Assert.Equal("badPath", await refused);
        Assert.Equal("neutral", Encoding.UTF8.GetString((await page.Core.File("/assets/file", $"?path={name}"))!.Bytes));
    }

    [Theory]
    [InlineData(@"war3mapImported\a.txt ")]
    [InlineData(@"\a.txt")]
    public async Task A_file_is_taken_out_by_the_name_that_it_has_in_the_archive(string name)
    {
        using var files = TempMap.OfArchive();
        MapStore.Open(files.Map).Write([(name, [1, 2, 3])]);
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        var file = Assert.Single((await page.Ask("imports.list")).GetProperty("files").EnumerateArray(), file => file.GetProperty("path").GetString()!.EndsWith("a.txt"));
        Assert.Equal(3, file.GetProperty("size").GetInt32());
        Assert.Equal([1, 2, 3], (await page.Core.File("/assets/file", $"?path={Uri.EscapeDataString(name)}"))!.Bytes);

        await page.Ask("imports.remove", new { paths = new[] { name } });
        await page.Ask("map.save");

        Assert.DoesNotContain(name, MapStore.Open(files.Map).Sizes().Keys);
    }

    [Fact]
    public async Task A_file_with_a_strange_name_gets_a_tidy_one()
    {
        const string name = @"war3mapImported\a.txt ";
        using var files = TempMap.OfArchive();
        MapStore.Open(files.Map).Write([(name, [1, 2, 3])]);
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        // It is not touched while something else is saved.
        await page.Ask("imports.add", new { files = new[] { new { path = "b.txt", upload = (await page.Ask("imports.upload", new { bytes = "AQ==" })).GetInt32() } } });
        await page.Ask("map.save");
        Assert.Equal([1, 2, 3], MapStore.Open(files.Map).Read(name));

        await page.Ask("imports.move", new { files = new[] { new { path = name, name = "c.txt" } } });
        await page.Ask("map.save");
        Assert.Equal([1, 2, 3], MapStore.Open(files.Map).Read("c.txt"));
        Assert.DoesNotContain(name, MapStore.Open(files.Map).Sizes().Keys);

        await page.Ask("map.undo");
        await page.Ask("map.save");
        Assert.Equal([1, 2, 3], MapStore.Open(files.Map).Read(@"war3mapImported\a.txt"));
        Assert.Null(MapStore.Open(files.Map).Read("c.txt"));
    }

    [Fact]
    public async Task A_language_is_the_same_in_small_letters()
    {
        using var map = await ScriptedMap.Open();
        var upload = (await map.Page.Ask("imports.upload", new { bytes = Convert.ToBase64String([1]) })).GetInt32();
        await map.Page.Ask("imports.add", new { files = new[] { new { path = @"_locales\dede.w3mod\ui\text.txt", upload } } });

        var file = (await map.Page.Ask("imports.list")).GetProperty("files").EnumerateArray()
            .Single(file => file.GetProperty("name").GetString() == @"ui\text.txt");
        Assert.Equal("deDE", file.GetProperty("locale").GetString());
    }

    public void Dispose() => Directory.Delete(_disk, true);

    private static async Task<List<string>> Paths(ScriptedMap map) =>
        [.. (await map.Page.Ask("imports.list")).GetProperty("files").EnumerateArray().Select(file => file.GetProperty("path").GetString()!)];

    // Turns a byte in the middle of a file as an archive has it stored, so that it cannot be unpacked.
    private static void Spoil(string path, string name)
    {
        var bytes = File.ReadAllBytes(path);
        using (var archive = MpqArchive.Open(new MemoryStream(File.ReadAllBytes(path)), loadListFile: true))
        {
            var block = archive.GetMpqEntries(name).First();
            bytes[(int)(block.FilePosition + (block.CompressedSize / 2))] ^= 0xFF;
        }

        File.WriteAllBytes(path, bytes);
    }

    private string InDisk(string path) => Path.Combine(_disk, path);

    private void Write(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(InDisk(path))!);
        File.WriteAllBytes(InDisk(path), bytes);
    }
}
