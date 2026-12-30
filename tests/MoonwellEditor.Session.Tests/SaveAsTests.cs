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
        Assert.Equal((At(name), version), (map.GetProperty("path").GetString(), map.GetProperty("options").GetProperty("dataVersion").GetString()));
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

    private string At(string name) => Path.Combine(_files.Root, name);

    private static string? Read(string map, string name) =>
        MapStore.Open(map) is { } store && (store.Read(name) ?? store.ReadImport(name)) is { } bytes ? Encoding.UTF8.GetString(bytes) : null;

    private JsonElement? SaveAs() => Ask("{}").GetProperty("result") is { ValueKind: JsonValueKind.Object } saved ? saved : null;

    private JsonElement Ask(string args)
    {
        using var runner = new MessageRunner([_subject]);
        var reply = new TaskCompletionSource<string>();
        runner.Receive($$"""{"id":1,"command":"map.saveAs","args":{{args}}}""", reply.SetResult);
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
