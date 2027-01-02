using System.Text;
using System.Text.Json;

namespace MoonwellEditor.Session.Tests;

/// <summary>Saving the open map as another one.</summary>
public sealed class SaveAsTests : IDisposable
{
    private readonly TempMap _files = TextMap.Folder("a", "war3map.w3u");
    private readonly Dialogs _dialogs = new();
    private readonly List<string> _opened = [];
    private readonly MapSubject _subject;

    public SaveAsTests()
    {
        Directory.CreateDirectory(_files.File("war3mapImported"));
        File.WriteAllText(_files.File(@"war3mapImported\a.txt"), "import");
        Directory.CreateDirectory(_files.File(".git"));
        File.WriteAllText(_files.File(@".git\HEAD"), "no file of the map's");
        _subject = new MapSubject(map => [new TextPart(map, "a"), map.Strings], _dialogs);
        _subject.Opened += () => _opened.Add(_subject.Need().Store.Path);
    }

    public void Dispose() => _files.Dispose();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_edits_go_into_the_other_map_which_is_open_then(bool folder)
    {
        Open(_files.Map);
        _subject.Need().Text("a").Set("new");
        var copy = At("Copy.w3x");
        _dialogs.Answer = new MapPlace(copy, folder);

        var saved = SaveAs()!.Value;

        Assert.Equal((new MapPlace(_files.Map, Folder: true), ".w3x"), (_dialogs.Offered, _dialogs.Extension));
        Assert.Equal((copy, !folder), (saved.GetProperty("map").GetProperty("path").GetString(), saved.GetProperty("map").GetProperty("archive").GetBoolean()));
        Assert.Equal([_files.Map, copy], _opened);
        Assert.False(_subject.Need().Dirty());
        Assert.Equal("new", _subject.Need().Text("a").Text);
        Assert.Equal(("new", "old", "import"), (Read(copy, "a"), Read(copy, "war3map.w3u"), Read(copy, @"war3mapImported\a.txt")));
        Assert.Null(Read(copy, @".git\HEAD"));

        // The one it was is as it was, and a save goes into the other.
        Assert.Equal("old", Read(_files.Map, "a"));
        _subject.Need().Text("a").Set("newer");
        _subject.Need().Save();
        Assert.Equal(("old", "newer"), (Read(_files.Map, "a"), Read(copy, "a")));
        Assert.Empty(Directory.GetFileSystemEntries(_files.Root).Except([_files.Map, copy]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_archive_has_all_its_files_in_the_other_map(bool folder)
    {
        using var archive = TempMap.OfArchive();
        var before = File.ReadAllBytes(archive.Map);
        Open(archive.Map);
        _subject.Need().Text("a").Set("new");
        _dialogs.Answer = new MapPlace(At("Copy.w3x"), folder);

        Assert.NotNull(SaveAs());

        var (old, now) = (MapStore.Open(archive.Map), MapStore.Open(At("Copy.w3x")));
        Assert.Equal(!folder, now.IsArchive);
        var names = old.Sizes().Keys.Where(name => !name.StartsWith('(')).ToList();
        Assert.NotEmpty(names);
        Assert.All(names, name => Assert.Equal(old.Read(name), now.Read(name)));
        Assert.Equal([.. names.Append("a").Order()], now.Sizes().Keys.Where(name => !name.StartsWith('(')).Order());
        Assert.Equal(before, File.ReadAllBytes(archive.Map));
    }

    [Theory]
    [InlineData("Copy", "Copy.w3m", "Reign of Chaos")]
    [InlineData("Copy.w3m", "Copy.w3m", "Reign of Chaos")]
    [InlineData("Copy.w3x", "Copy.w3x", "Frozen Throne")]
    public void A_map_that_has_its_data_version_by_its_extension_keeps_it_or_the_user_is_told(string typed, string name, string version)
    {
        File.WriteAllBytes(_files.File("war3map.w3i"), MapInfos.ReignOfChaos);
        Open(_files.Map);
        _dialogs.Answer = new MapPlace(At(typed), Folder: false);

        var saved = SaveAs()!.Value;

        // Windows puts one behind the name itself.
        Assert.Equal(".w3m", _dialogs.Extension);
        var map = saved.GetProperty("map");
        Assert.Equal((At(name), version), (map.GetProperty("path").GetString(), _subject.Need().State().Options?.DataVersion));
        var note = saved.GetProperty("note").GetString()!;
        Assert.True(version == "Reign of Chaos" ? note.Length == 0 : note.Contains(version, StringComparison.Ordinal), note);
    }

    [Fact]
    public void Its_own_place_is_a_save()
    {
        Open(_files.Map);
        _subject.Need().Text("a").Set("new");
        _dialogs.Answer = new MapPlace(_files.Map + Path.DirectorySeparatorChar, Folder: true);

        Assert.Equal(_files.Map, SaveAs()!.Value.GetProperty("map").GetProperty("path").GetString());

        Assert.Equal("new", Read(_files.Map, "a"));
        Assert.Single(_opened);
        Assert.True(_subject.Need().Undo());
    }

    [Fact]
    public void Nothing_is_saved_when_the_user_gives_no_place()
    {
        Open(_files.Map);
        _subject.Need().Text("a").Set("new");

        Assert.Null(SaveAs());

        Assert.True(_subject.Need().Dirty());
        Assert.Single(_opened);
    }

    [Fact]
    public void One_that_cannot_be_written_leaves_the_open_map_and_its_edits()
    {
        Open(_files.Map);
        _subject.Need().Text("a").Set("new");
        File.WriteAllText(At("Taken.w3x"), "another map");
        Directory.CreateDirectory(At("Full"));
        File.WriteAllText(At(@"Full\a"), "another map");

        Refuse("mapFile", new MapPlace(_files.File("Copy.w3x"), Folder: false));
        Refuse("mapFile", new MapPlace(_files.File("Copy"), Folder: true));
        Refuse("mapFile", new MapPlace(At("Full"), Folder: true));
        Refuse("mapFile", new MapPlace(At("Taken.w3x"), Folder: true));
        Refuse("mapFile", new MapPlace(At(@"nowhere\Copy.w3x"), Folder: false));

        // Windows asked about the name without the extension.
        Refuse("placeTaken", new MapPlace(At("Taken"), Folder: false));
        Assert.Equal("another map", File.ReadAllText(At("Taken.w3x")));

        File.WriteAllText(_files.File("a"), "changed by another");
        Refuse("changedOnDisk", new MapPlace(At("Copy.w3x"), Folder: false));

        void Refuse(string code, MapPlace place)
        {
            _dialogs.Answer = place;
            Assert.Equal(code, Ask("{}").GetProperty("error").GetProperty("code").GetString());
            Assert.Single(_opened);
            Assert.Equal("new", _subject.Need().Text("a").Text);
            Assert.True(_subject.Need().Dirty());
            Assert.False(File.Exists(place.Path + ".making"));
        }
    }

    // "a" is held and edited here, and no part has the others.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_map_that_another_program_has_changed_goes_into_the_other_as_it_was_opened(bool archive, bool folder)
    {
        using var packed = Packed();
        var map = archive ? packed.Map : _files.Map;
        Change(map, ("war3map.j", "old"), ("war3map.w3e", "old"), ("a", "old"), (@"war3mapImported\a.txt", "import"));
        Open(map);
        _subject.Need().Remember();
        _subject.Need().Text("a").Set("new");
        Change(
            map, ("a", "theirs"), ("war3map.j", "theirs"), ("war3map.w3e", null), ("war3mapExtra.txt", "theirs"),
            (@"war3mapImported\a.txt", "theirs"), (@"war3mapImported\b.txt", "theirs"));
        var theirs = Files(map);
        Assert.Equal("changedOnDisk", Ask("{}", "map.save").GetProperty("error").GetProperty("code").GetString());
        var copy = At("Copy.w3x");
        _dialogs.Answer = new MapPlace(copy, folder);

        var note = SaveAs()!.Value.GetProperty("note").GetString();

        Assert.Equal(("new", "old", "old", null), (Read(copy, "a"), Read(copy, "war3map.j"), Read(copy, "war3map.w3e"), Read(copy, "war3mapExtra.txt")));
        Assert.Equal(("theirs", "theirs"), (Read(copy, @"war3mapImported\a.txt"), Read(copy, @"war3mapImported\b.txt")));
        Assert.Contains("none of those changes", note);
        Assert.Equal(theirs, Files(map));

        // The user goes on with the other one.
        Assert.Equal((copy, false), (_subject.Need().Store.Path, _subject.Need().Dirty()));
        _subject.Need().Text("a").Set("newer");
        _subject.Need().Save();
        Assert.Equal(("newer", "theirs"), (Read(copy, "a"), Read(map, "a")));
    }

    [Fact]
    public void A_map_that_another_program_has_changed_is_not_written_over_by_any_name_of_it()
    {
        using var packed = Packed();
        Open(packed.Map);
        _subject.Need().Remember();
        _subject.Need().Text("a").Set("new");
        Change(packed.Map, ("a", "theirs"));
        var theirs = File.ReadAllBytes(packed.Map);

        foreach (var path in new[] { packed.Map, packed.Map.ToUpperInvariant(), @"\\?\" + packed.Map })
        {
            _dialogs.Answer = new MapPlace(path, Folder: false);
            var error = Ask("{}").GetProperty("error");
            Assert.Equal("changedOnDisk", error.GetProperty("code").GetString());
            Assert.Contains("Save the map as another one", error.GetProperty("message").GetString());
        }

        Assert.Equal(theirs, File.ReadAllBytes(packed.Map));
        Assert.Equal(("new", true), (_subject.Need().Text("a").Text, _subject.Need().Dirty()));
    }

    [Fact]
    public void A_folder_that_another_program_has_changed_is_not_written_over_either()
    {
        Open(_files.Map);
        _subject.Need().Remember();
        _subject.Need().Text("a").Set("new");
        Change(_files.Map, ("a", "theirs"));
        var theirs = Files(_files.Map);

        foreach (var path in new[] { _files.Map, @"\\?\" + _files.Map })
        {
            _dialogs.Answer = new MapPlace(path, Folder: true);
            Assert.False(Ask("{}").GetProperty("ok").GetBoolean());
        }

        Assert.Equal(theirs, Files(_files.Map));
        Assert.Equal(("new", true), (_subject.Need().Text("a").Text, _subject.Need().Dirty()));
    }

    [Fact]
    public void An_imported_file_that_another_program_took_is_named_and_nothing_is_written()
    {
        Open(_files.Map);
        _subject.Need().Remember();
        _subject.Need().Text("a").Set("new");
        Change(_files.Map, ("a", "theirs"), (@"war3mapImported\a.txt", null));
        _dialogs.Answer = new MapPlace(At("Copy.w3x"), Folder: false);

        var error = Ask("{}").GetProperty("error");

        Assert.Equal("changedOnDisk", error.GetProperty("code").GetString());
        Assert.Contains(@"war3mapImported\a.txt", error.GetProperty("message").GetString());
        Assert.False(File.Exists(At("Copy.w3x")));
        Assert.True(_subject.Need().Dirty());
    }

    // What the map was like before is not known then.
    [Fact]
    public void A_map_that_was_changed_before_its_files_were_kept_has_no_copy()
    {
        Open(_files.Map);
        _subject.Need().Text("a").Set("new");
        Change(_files.Map, ("a", "theirs"));
        _subject.Need().Remember();
        _dialogs.Answer = new MapPlace(At("Copy.w3x"), Folder: false);

        var error = Ask("{}").GetProperty("error");

        Assert.Equal("changedOnDisk", error.GetProperty("code").GetString());
        Assert.DoesNotContain("another one", error.GetProperty("message").GetString());
        Assert.False(File.Exists(At("Copy.w3x")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_other_map_is_as_the_last_save_left_this_one(bool archive)
    {
        using var packed = Packed();
        var map = archive ? packed.Map : _files.Map;
        Change(map, ("war3map.j", "old"), ("war3map.w3e", "old"));
        _subject.Open(map, false);
        _subject.Need().Remember();

        // No part holds the script, so this is no change that a save is refused for.
        Change(map, ("war3map.j", "the user's"));
        _subject.Need().Text("a").Set("saved");
        _subject.Need().Save();
        _subject.Need().Text("a").Set("new");
        Change(map, ("a", "theirs"), ("war3map.j", "theirs"), ("war3map.w3e", "theirs"));
        _dialogs.Answer = new MapPlace(At("Copy.w3x"), Folder: false);

        Assert.NotNull(SaveAs());

        Assert.Equal(
            ("new", "the user's", "old"),
            (Read(At("Copy.w3x"), "a"), Read(At("Copy.w3x"), "war3map.j"), Read(At("Copy.w3x"), "war3map.w3e")));
    }

    [Fact]
    public void A_file_that_is_asked_for_after_another_program_changed_the_map_is_as_it_was_opened()
    {
        Change(_files.Map, ("war3map.j", "old"), ("war3map.w3e", "old"), ("war3map.w3r", "old"));
        Open(_files.Map);
        var map = _subject.Need();
        map.Remember();

        // One that no save is refused for is read as it is.
        Change(_files.Map, ("war3map.j", "theirs"));
        Assert.Equal("theirs", Encoding.UTF8.GetString(map.ReadToEdit("war3map.j")!));

        Change(_files.Map, ("a", "theirs"), ("war3map.w3e", "theirs"), ("war3map.w3r", "theirs"), ("war3map.w3c", "theirs"));
        Assert.Equal("old", Encoding.UTF8.GetString(map.Read("war3map.w3e")!));
        Assert.Null(map.Read("war3map.w3c"));
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.ReadToEdit("war3map.w3r")));
    }

    [Fact]
    public void An_archive_replaces_the_one_the_user_chose()
    {
        Open(_files.Map);
        File.WriteAllText(At("Taken.w3x"), "another map");
        _dialogs.Answer = new MapPlace(At("Taken.w3x"), Folder: false);

        Assert.NotNull(SaveAs());

        Assert.Equal("old", Read(At("Taken.w3x"), "a"));
    }

    [Fact]
    public void A_page_can_give_the_place_itself()
    {
        Open(_files.Map);
        string Typed(string path) => JsonSerializer.Serialize(new { path });

        Assert.True(Ask(Typed(At("Copy"))).GetProperty("ok").GetBoolean());
        Assert.False(_subject.Need().Store.IsArchive);
        Assert.Equal(At("Copy"), _subject.Need().Store.Path);
        Assert.Equal("placeTaken", Ask(Typed(_files.Map)).GetProperty("error").GetProperty("code").GetString());
        Assert.Equal("mapFile", Ask(Typed("")).GetProperty("error").GetProperty("code").GetString());
        Assert.Null(_dialogs.Offered);
    }

    private void Open(string path) => _subject.Open(path, false);

    private static TempMap Packed()
    {
        var map = TempMap.OfArchive();
        Change(map.Map, ("a", "old"));
        return map;
    }

    // As another program does.
    private static void Change(string map, params (string Name, string? Text)[] files) =>
        MapStore.Open(map).Write([.. files.Select(file => (file.Name, file.Text is { } text ? Encoding.UTF8.GetBytes(text) : null))]);

    private static List<(string, string)> Files(string map) =>
        [.. MapStore.Open(map) is var store ? store.Sizes().Keys.Order().Select(name => (name, Convert.ToHexString(store.Read(name)!))) : []];

    private string At(string name) => Path.Combine(_files.Root, name);

    private static string? Read(string map, string name) =>
        MapStore.Open(map) is { } store && (store.Read(name) ?? store.ReadImport(name)) is { } bytes ? Encoding.UTF8.GetString(bytes) : null;

    private JsonElement? SaveAs() => Ask("{}").GetProperty("result") is { ValueKind: JsonValueKind.Object } saved ? saved : null;

    private JsonElement Ask(string args, string command = "map.saveAs")
    {
        using var runner = new MessageRunner([_subject]);
        var reply = new TaskCompletionSource<string>();
        runner.Receive($$"""{"id":1,"command":"{{command}}","args":{{args}}}""", reply.SetResult);
        return JsonDocument.Parse(reply.Task.WaitAsync(TimeSpan.FromSeconds(20)).GetAwaiter().GetResult()).RootElement;
    }

    private sealed class Dialogs : IDialogs
    {
        public MapPlace? Answer { get; set; }

        public MapPlace? Offered { get; private set; }

        public string? Extension { get; private set; }

        public string? AskFolder(string text) => null;

        public string? AskArchive(string text) => null;

        public MapPlace? AskNewMap(string text, MapPlace? like = null, string extension = ".w3x")
        {
            Offered = like;
            Extension = extension;
            return Answer;
        }

        public string? AskFile(string text, IReadOnlyList<string> extensions) => null;

        public IReadOnlyList<string>? AskFiles(string text, IReadOnlyList<string>? extensions) => null;

        public string? AskNewFile(string text, string name, IReadOnlyList<string> extensions) => null;
    }
}
