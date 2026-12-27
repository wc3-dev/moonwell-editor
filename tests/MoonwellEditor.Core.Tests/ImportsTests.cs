using System.Text.Json;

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

    public void Dispose() => Directory.Delete(_disk, true);

    private static async Task<List<string>> Paths(ScriptedMap map) =>
        [.. (await map.Page.Ask("imports.list")).GetProperty("files").EnumerateArray().Select(file => file.GetProperty("path").GetString()!)];

    private string InDisk(string path) => Path.Combine(_disk, path);

    private void Write(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(InDisk(path))!);
        File.WriteAllBytes(InDisk(path), bytes);
    }
}
