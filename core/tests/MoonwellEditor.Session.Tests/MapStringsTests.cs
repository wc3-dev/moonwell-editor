namespace MoonwellEditor.Session.Tests;

/// <summary>The strings file as a part of the map. World Editor's own (we-3.0) names entry 12 "Unit".</summary>
public sealed class MapStringsTests
{
    [Fact]
    public void An_entry_changed_is_undone_saved_and_shown()
    {
        using var files = TempMap.Of("we-3.0");
        var bytes = File.ReadAllBytes(files.File("war3map.wts"));
        var map = TextMap.Open(files, "a");
        var before = map.Strings.Get(12)!;
        Assert.Equal(before, map.Strings.Shown("TRIGSTR_012"));
        Assert.Equal("TRIGSTR_999", map.Strings.Shown("TRIGSTR_999"));
        Assert.Equal("Knight", map.Strings.Shown("Knight"));

        var (own, strings) = (map.Version("a"), map.Version("strings"));
        map.Do(map.Text("a"), edit => Assert.True(map.Strings.Set(edit, 12, "Grunt")));

        Assert.Equal("Grunt", map.Strings.Shown("TRIGSTR_012"));
        Assert.Equal(1, map.Strings.Changes());
        Assert.True(map.Dirty());
        Assert.True(map.Version("a") > own && map.Version("strings") > strings);
        Assert.True(map.Undo());
        Assert.Equal(before, map.Strings.Get(12));
        Assert.Equal(bytes, map.Strings.Bytes());
        Assert.False(map.Dirty());

        Assert.True(map.Redo());
        Assert.Equal(["war3map.wts"], map.Save().Written);
        Assert.False(map.Dirty());
        Assert.Equal("Grunt", TextMap.Open(files).Strings.Get(12));
    }

    [Fact]
    public void An_entry_added_is_undone_done_again_and_saved()
    {
        using var files = TempMap.Of("we-3.0");
        var bytes = File.ReadAllBytes(files.File("war3map.wts"));
        var map = TextMap.Open(files);

        string? name = null;
        map.Do(map.Strings, edit => name = map.Strings.Add(edit, "One\r\nTwo"));

        Assert.StartsWith("TRIGSTR_", name, StringComparison.Ordinal);
        Assert.Equal("One\nTwo", map.Strings.Shown(name!));
        Assert.True(map.Undo());
        Assert.Equal((name, false), (map.Strings.Shown(name!), map.Dirty()));
        Assert.Equal(bytes, map.Strings.Bytes());

        Assert.True(map.Redo());
        map.Save();
        Assert.Equal("One\nTwo", TextMap.Open(files).Strings.Shown(name!));
    }

    [Fact]
    public void A_map_without_the_file_gets_one_with_its_first_entry_and_none_when_that_is_undone()
    {
        using var files = TempMap.Of("we-3.0");
        File.Delete(files.File("war3map.wts"));
        var map = TextMap.Open(files);

        map.Do(map.Strings, edit => Assert.Equal("TRIGSTR_000", map.Strings.Add(edit, "One")));
        Assert.True(map.Undo());

        Assert.Null(map.Strings.Bytes());
        Assert.False(map.Dirty());
        Assert.True(map.Redo());
        Assert.Equal(["war3map.wts"], map.Save().Written);
    }

    [Fact]
    public void Undoing_gives_the_entry_back_as_it_was_read()
    {
        // An entry whose last line ends in \n alone, in a file of \r\n.
        using var files = TempMap.Of("we-3.0");
        var path = files.File("war3map.wts");
        File.WriteAllText(path, File.ReadAllText(path).Replace("{\r\nUnit\r\n}", "{\r\nUnit\n}"));
        var bytes = File.ReadAllBytes(path);
        var map = TextMap.Open(files);

        map.Do(map.Strings, edit => map.Strings.Set(edit, 12, "Grunt"));
        Assert.NotEqual(bytes, map.Strings.Bytes());
        Assert.True(map.Undo());

        Assert.Equal(bytes, map.Strings.Bytes());
    }

    [Fact]
    public void What_cannot_be_set_changes_nothing()
    {
        using var files = TempMap.Of("we-3.0");
        var map = TextMap.Open(files);
        var before = map.Strings.Bytes();

        map.Do(map.Strings, edit =>
        {
            Assert.False(map.Strings.Set(edit, 999, "No such entry"));
            Assert.False(map.Strings.Set(edit, 12, "a\n}\nb"));   // the format cannot hold a line that is only }
        });

        Assert.Equal(before, map.Strings.Bytes());
        Assert.False(map.State().CanUndo);
    }

    [Fact]
    public void A_map_with_no_strings_file_gets_none()
    {
        using var files = TextMap.Folder("a");
        var map = TextMap.Open(files, "a");

        map.Do(map.Strings, edit => Assert.False(map.Strings.Set(edit, 1, "text")));
        map.Text("a").Set("new");

        Assert.Null(map.Strings.Get(1));
        Assert.Equal(["a"], map.Save().Written);
    }
}
