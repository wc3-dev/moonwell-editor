namespace MoonwellEditor.Objects.Tests;

/// <summary>
/// An entry of the strings file that is an object's text, and that another file of the map may name too. None of these needs an
/// install.
/// </summary>
public sealed class SharedTextsTests
{
    [Theory]
    [InlineData("war3map.w3i")]
    [InlineData("war3map.wtg")]
    [InlineData("war3map.wct")]
    [InlineData("war3map.j")]
    [InlineData("war3map.lua")]
    [InlineData("war3mapSkin.txt")]
    public void An_entry_that_another_file_names_keeps_its_text(string name)
    {
        using var files = Named();
        File.WriteAllBytes(Path.Combine(files.Folder, name), [1, 0, .. "TRIGSTR_3 TRIGSTR_12"u8, 0]);

        Assert.Equal("Guard", EntryAfterARename(files));
    }

    [Fact]
    public void An_entry_that_only_the_object_names_gets_the_new_text()
    {
        using var files = Named();
        File.WriteAllText(Path.Combine(files.Folder, "war3map.j"), "call SetMapName(\"TRIGSTR_120\")");

        Assert.Equal("Knight", EntryAfterARename(files));
    }

    [Fact]
    public void What_a_file_that_cannot_be_read_names_is_not_known()
    {
        using var files = Named();
        using var held = new FileStream(Path.Combine(files.Folder, "war3map.j"), FileMode.Create, FileAccess.Write, FileShare.None);

        Assert.Equal("Guard", EntryAfterARename(files));
    }

    // A map where the Footman's name is entry 12.
    private static TempMap Named()
    {
        var files = TempMap.Of(null);
        var skins = ObjectFile.Empty(ObjectKind.Unit);
        skins.AddOriginal("hfoo").Set("unam", 0, 0, new FieldValue.Text("TRIGSTR_012"));
        File.WriteAllBytes(Path.Combine(files.Folder, KindFiles.NameOf(ObjectKind.Unit, skin: true)), skins.ToBytes());
        File.WriteAllText(Path.Combine(files.Folder, "war3map.wts"), "STRING 12\r\n{\r\nGuard\r\n}\r\n");
        return files;
    }

    // The entry's text once the Footman has got another name.
    private static string? EntryAfterARename(TempMap files)
    {
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        Assert.Equal("Guard", map.Object(ObjectKind.Unit, "hfoo").Name);

        map.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Knight");

        Assert.Equal("Knight", map.Object(ObjectKind.Unit, "hfoo").Name);
        return map.Strings.Get(12);
    }
}
