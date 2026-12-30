using System.Text;
using MoonwellEditor.Imports;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;

namespace MoonwellEditor.Ai.Tests;

/// <summary>The AI scripts of a map that somebody wrote, which are edited as a text.</summary>
public sealed class MapAiScriptsTests : IDisposable
{
    private const string Blue = @"war3mapImported\u03_blue.ai";
    private const string Text = "function main takes nothing returns nothing\r\n    call CampaignAI(ELF_FARM,null)\r\nendfunction\r\n";

    private readonly TempMap _files = TempMap.Of("we-3.0");
    private OpenMap _map;

    public MapAiScriptsTests()
    {
        Put(Blue, Encoding.UTF8.GetBytes(Text));
        _map = Open();
    }

    private AiPart Part => _map.Part<AiPart>();

    [Fact]
    public void Those_without_an_AI_beside_them_are_listed()
    {
        Put(@"war3mapImported\a.AI", "// a"u8.ToArray());
        _map = Open();
        var made = Part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));

        Assert.Equal([@"war3mapImported\a.AI", Blue], Part.Scripts.Paths);
        Assert.Equal(made, Assert.Single(Part.List).Id);

        // The script of an AI that is gone, and that somebody kept, is one of its own.
        var script = Path.ChangeExtension(made, ".ai");
        _map.Do(Part, edit => _map.Part<ImportsPart>().Remove(edit, [made]));
        Assert.Contains(script, Part.Scripts.Paths);
        Assert.Contains("function main", Part.Scripts.View(script).Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_edit_is_undone_and_saved_with_the_map(bool archive)
    {
        using var packed = TempMap.OfArchive();
        if (archive)
        {
            _map = Open(packed.Map);
            _map.Do(Part, edit => _map.Part<ImportsPart>().Put(edit, Blue, Encoding.UTF8.GetBytes(Text)));
            _map.Save();
        }

        Assert.Equal(new AiScriptTextView(Blue, Text, null), Part.Scripts.View(Blue));

        // The page has its own line ends.
        var after = Text.Replace("ELF_FARM", "HOUSE", StringComparison.Ordinal);
        Part.Scripts.Edit(Part, Blue, after.ReplaceLineEndings("\n"));
        Assert.Equal(after, Part.Scripts.View(Blue).Text);
        Assert.Equal(1, _map.State().Parts["imports"].Changes);

        _map.Undo();
        Assert.Equal(Text, Part.Scripts.View(Blue).Text);
        Assert.False(_map.State().Dirty);

        _map.Redo();
        _map.Save();
        _map = Open(_map.Store.Path);
        Assert.Equal(after, Part.Scripts.View(Blue).Text);
    }

    [Fact]
    public void An_edit_of_line_ends_only_is_none()
    {
        Part.Scripts.Edit(Part, Blue, Text.ReplaceLineEndings("\n"));

        Assert.False(_map.State().CanUndo);
    }

    [Theory]
    [InlineData("a\nb", "a\nc", "a\nc")]
    [InlineData("a\r\nb\nc", "a\nb\nd", "a\r\nb\r\nd")]
    [InlineData("a", "a\nb", "a\r\nb")]
    [InlineData("", "a\nb", "a\r\nb")]
    public void The_lines_of_an_edited_script_end_as_they_did(string before, string text, string after) =>
        Assert.Equal(after, Encoding.UTF8.GetString(AiScriptText.Stored(text, Encoding.UTF8.GetBytes(before))));

    [Fact]
    public void An_edit_keeps_the_encoding_of_the_file()
    {
        byte[] marked = [.. Encoding.UTF8.Preamble, .. "// é"u8];
        Assert.Equal("// é", AiScriptText.Shown(marked));
        Assert.Equal([.. Encoding.UTF8.Preamble, .. "// éж"u8], AiScriptText.Stored("// éж", marked));

        // One from before the game read UTF-8 has a byte for each letter.
        byte[] old = [.. "// "u8, 0xE9];
        Assert.Equal("// é", AiScriptText.Shown(old));
        Assert.Equal([.. "//  "u8, 0xE9], AiScriptText.Stored("//  é", old));
        Assert.Equal("// éж"u8, AiScriptText.Stored("// éж", old));
    }

    [Fact]
    public void A_text_that_no_script_can_have_is_refused()
    {
        // No theory: xUnit would not hand over the broken letter as it is.
        Assert.Equal(AiError.BadAiValue, Refused(() => Part.Scripts.Edit(Part, Blue, "a\0b")));
        Assert.Equal(AiError.BadAiValue, Refused(() => Part.Scripts.Edit(Part, Blue, "a\ud800b")));
        Assert.False(_map.State().CanUndo);
    }

    [Fact]
    public void One_that_changed_on_disk_is_not_written_over()
    {
        Part.Scripts.View(Blue);
        var other = "// other"u8.ToArray();
        Put(Blue, other);

        Assert.Equal(MapError.ChangedOnDisk, Refused(() => Part.Scripts.Edit(Part, Blue, "// mine")));
        Assert.False(_map.State().CanUndo);
        Assert.Equal(other, File.ReadAllBytes(PathOf(Blue)));

        // Shown as it is there now, it can be edited.
        Assert.Equal("// other", Part.Scripts.View(Blue).Text);
        Part.Scripts.Edit(Part, Blue, "// mine");
        _map.Save();
        Assert.Equal("// mine", File.ReadAllText(PathOf(Blue)));
    }

    [Fact]
    public void Edits_can_follow_each_other_before_the_page_asks_again()
    {
        Part.Scripts.View(Blue);
        Part.Scripts.Edit(Part, Blue, "// one");
        Part.Scripts.Edit(Part, Blue, "// two");
        _map.Undo();
        Part.Scripts.Edit(Part, Blue, "// three");

        Assert.Equal("// three", Part.Scripts.View(Blue).Text);
    }

    [Fact]
    public void One_that_cannot_be_read_says_why()
    {
        Assert.Equal(AiError.NoAi, Refused(() => Part.Scripts.View(@"war3mapImported\none.ai")));

        using (File.Open(PathOf(Blue), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(AiError.AiUnreadable, Refused(() => Part.Scripts.View(Blue)));
            Assert.Equal(AiError.AiUnreadable, Refused(() => Part.Scripts.Edit(Part, Blue, "// mine")));
        }

        Assert.Equal(Text, Part.Scripts.View(Blue).Text);
    }

    /// <inheritdoc/>
    public void Dispose() => _files.Dispose();

    private static Enum Refused(Action run) => Assert.Throws<RefusedException>(run).Code;

    private static OpenMap Open(string map)
    {
        var known = new GameFunctions(() => TestGame.Export, () => NoFunctions.Catalog);
        return new OpenMap(
            MapStore.Open(map),
            opened => [new ObjectsPart(opened, TestGame.Export), opened.Strings, new ImportsPart(opened), new AiPart(opened, known)]);
    }

    private OpenMap Open() => Open(_files.Map);

    private string PathOf(string path) => Path.Combine(_files.Map, path);

    private void Put(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(path))!);
        File.WriteAllBytes(PathOf(path), bytes);
    }
}
