namespace MoonwellEditor.Session.Tests;

/// <summary>Opening, reading again and asking for a map.</summary>
public sealed class MapSubjectTests
{
    [Fact]
    public void Opens_a_map_and_says_what_it_is()
    {
        using var files = TextMap.Folder("a");
        File.Copy(Fixtures.PathOf("map-info/war3map.w3i"), files.File("war3map.w3i"));
        using var archive = TempMap.OfArchive();
        var (subject, told) = Subject();
        Assert.Null(subject.Current);
        Assert.Equal(MapError.NoMap, TextMap.Refused(() => subject.Need()));

        var info = subject.Open(files.Folder + Path.DirectorySeparatorChar, false);

        Assert.Equal(("map", false), (info.Name, info.Archive));
        Assert.Equal(files.Folder, Path.TrimEndingDirectorySeparator(info.Path));
        Assert.False(string.IsNullOrEmpty(subject.Need().State().Title));
        Assert.True(info.Expansion);
        Assert.Equal("Default", subject.Need().State().Options?.DataSet);
        Assert.Empty(info.Problems);
        Assert.Equal("old", subject.Need().Text("a").Text);
        Assert.Equal(["opened", "changed"], told);

        info = subject.Open(archive.Map, false);
        Assert.Equal(("Sample.w3x", archive.Map, true), (info.Name, info.Path, info.Archive));
    }

    [Fact]
    public void Unsaved_edits_are_dropped_only_when_the_page_says_so()
    {
        using var files = TextMap.Folder("a");
        using var other = TextMap.Folder("a");
        var (subject, _) = Subject();
        subject.Open(files.Map, false);
        subject.Need().Text("a").Set("new");

        Assert.Equal(MapError.Unsaved, TextMap.Refused(() => subject.Open(other.Map, false)));
        Assert.Equal(MapError.Unsaved, TextMap.Refused(() => subject.Reload(false)));
        Assert.Equal("new", subject.Need().Text("a").Text);

        subject.Reload(true);
        Assert.Equal("old", subject.Need().Text("a").Text);
        Assert.False(subject.Need().State().CanUndo);
        subject.Need().Text("a").Set("new");
        subject.Open(other.Map, true);
        Assert.Equal(other.Folder, subject.Need().Store.Path);
    }

    [Fact]
    public void A_map_that_cannot_be_opened_leaves_the_open_one()
    {
        using var files = TextMap.Folder("a");
        File.WriteAllText(Path.Combine(files.Root, "notes.txt"), "no map");
        File.WriteAllText(Path.Combine(files.Root, "broken.w3x"), "no archive");
        var (subject, _) = Subject();
        subject.Open(files.Map, false);
        subject.Need().Text("a").Set("new");

        foreach (var path in new[] { "nothing", "notes.txt", "broken.w3x" })
        {
            var full = Path.Combine(files.Root, path);
            Assert.Equal(MapError.MapFile, TextMap.Refused(() => subject.Open(full, true)));
        }

        Assert.Equal(MapError.MapFile, TextMap.Refused(() => subject.Open("", true)));
        Assert.Equal("new", subject.Need().Text("a").Text);
        Assert.True(subject.Need().Dirty());
    }

    [Fact]
    public void A_reload_that_cannot_read_the_map_leaves_it_as_it_was()
    {
        using var files = TextMap.Folder("a");
        File.Copy(Fixtures.PathOf("map-info/war3map.w3i"), files.File("war3map.w3i"));
        var (subject, told) = Subject();
        subject.Open(files.Map, false);
        subject.Need().Text("a").Set("new");
        told.Clear();

        foreach (var file in new[] { "a", "war3map.w3i" })
        {
            using (new FileStream(files.File(file), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.Equal(MapError.MapFile, TextMap.Refused(() => subject.Reload(true)));
            }
        }

        Assert.Empty(told);
        Assert.True(subject.Need().Dirty());
        Assert.Equal("new", subject.Need().Text("a").Text);
        Assert.True(subject.Need().Undo());
        Assert.Equal("old", subject.Need().Text("a").Text);
    }

    // A map can lack any file, so a folder that is gone could be taken for a map with nothing in it.
    [Fact]
    public void A_map_whose_folder_is_gone_is_not_read_again()
    {
        using var files = TextMap.Folder("a");
        File.Copy(Fixtures.PathOf("map-info/war3map.w3i"), files.File("war3map.w3i"));
        var (subject, told) = Subject();
        subject.Open(files.Map, false);
        subject.Need().Text("a").Set("new");
        told.Clear();
        Directory.Move(files.Folder, files.Folder + " 2");

        Assert.Equal(MapError.MapFile, TextMap.Refused(() => subject.Reload(true)));

        Assert.Empty(told);
        Assert.Equal("new", subject.Need().Text("a").Text);
        Directory.Move(files.Folder + " 2", files.Folder);
        subject.Need().Save();
        Assert.Equal("new", File.ReadAllText(files.File("a")));

        // For the data of another game it is read again without a question.
        Directory.Move(files.Folder, files.Folder + " 2");
        var map = subject.Current;
        subject.ReadForGame();
        Assert.Same(map, subject.Current);
    }

    [Fact]
    public void A_folder_whose_save_was_cut_off_says_so_until_what_it_left_is_gone()
    {
        using var files = TextMap.Folder("a");
        File.WriteAllText(files.File(".a.writing"), "new");
        var (subject, _) = Subject();

        Assert.Contains(": .a.writing.", Assert.Single(subject.Open(files.Map, false).Problems), StringComparison.Ordinal);
        Assert.Equal("old", subject.Need().Text("a").Text);
        Assert.Equal("new", File.ReadAllText(files.File(".a.writing")));

        File.Delete(files.File(".a.writing"));
        Assert.Empty(subject.Reload(false).Problems);
    }

    [Fact]
    public void An_archive_that_a_cut_off_save_left_under_another_name_is_told_by_it()
    {
        using var files = TempMap.OfArchive();
        var (subject, _) = Subject();
        subject.Open(files.Map, false);
        subject.Need().Text("a").Set("new");
        var left = files.Map + ".replacing";
        File.Move(files.Map, left);

        Assert.Throws<RefusedException>(() => subject.Need().Save());
        foreach (var read in new Action[] { () => subject.Reload(true), () => subject.Open(files.Map, true) })
        {
            var refused = Assert.Throws<RefusedException>(read);
            Assert.Equal(MapError.MapFile, refused.Code);
            Assert.Contains(left, refused.Message, StringComparison.Ordinal);
        }

        Assert.True(File.Exists(left));
    }

    [Fact]
    public void A_build_whose_project_is_gone_is_not_read_again()
    {
        using var files = TempMap.Of(null, "project/build/map");
        File.WriteAllText(Path.Combine(files.Root, "project", "Project.csproj"), "");
        File.WriteAllText(Path.Combine(files.Folder, "a"), "old");
        var (subject, _) = Subject();
        subject.Open(files.Map, false);
        Directory.Move(Path.Combine(files.Root, "project"), Path.Combine(files.Root, "moved"));

        Assert.Equal(MapError.MapFile, TextMap.Refused(() => subject.Reload(true)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_page_that_is_loaded_again_gets_the_open_map_also_while_its_file_is_gone_or_held(bool archive)
    {
        using var folder = TextMap.Folder("a");
        File.Copy(Fixtures.PathOf("map-info/war3map.w3i"), folder.File("war3map.w3i"));
        using var packed = TempMap.OfArchive();
        var files = archive ? packed.Map : folder.File("war3map.w3i");
        var (subject, _) = Subject();
        using var runner = new MessageRunner([subject]);
        subject.Open(archive ? packed.Map : folder.Map, false);
        subject.Need().Text("a").Set("new");
        var before = Ask(runner, "map.current");
        Assert.Contains("\"options\":{", before);

        using (new FileStream(files, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(before, Ask(runner, "map.current"));
        }

        if (archive)
        {
            File.Move(packed.Map, packed.Map + ".old");
        }
        else
        {
            Directory.Move(folder.Folder, folder.Folder + " 2");
        }

        Assert.Equal(before, Ask(runner, "map.current"));
    }

    // What the page is told of a map comes from its info file.
    [Fact]
    public void A_map_whose_info_another_program_holds_is_not_opened()
    {
        using var files = TextMap.Folder("a");
        using var other = TextMap.Folder("a");
        File.Copy(Fixtures.PathOf("map-info/war3map.w3i"), other.File("war3map.w3i"));
        var (subject, _) = Subject();
        subject.Open(files.Map, false);
        subject.Need().Text("a").Set("new");
        var told = 0;
        subject.Opened += () => told++;
        subject.Changed += _ => told++;

        using (new FileStream(other.File("war3map.w3i"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(MapError.MapFile, TextMap.Refused(() => subject.Open(other.Map, true)));
        }

        Assert.Equal(0, told);
        Assert.Equal("new", subject.Need().Text("a").Text);
    }

    [Fact]
    public void A_version_never_comes_back_whatever_map_is_open()
    {
        using var files = TextMap.Folder("a");
        using var other = TextMap.Folder("a");
        var (subject, _) = Subject();
        var seen = new List<int>();
        subject.Changed += state => seen.Add(state.Parts["a"].Version);

        subject.Open(files.Map, false);
        subject.Need().Text("a").Set("new");
        subject.Need().Undo();
        subject.Reload(false);
        subject.Open(other.Map, false);
        subject.Need().Text("a").Set("new");

        Assert.Equal(6, seen.Count);
        Assert.Equal(seen.Distinct().Order(), seen);
    }

    [Fact]
    public void Asks_with_the_dialogs_there_are()
    {
        var (without, _) = Subject();
        Assert.Equal(DialogError.NoDialogs, Refused(without, "ask", """{"kind":"archive"}"""));
        var with = new MapSubject(_ => [], new Dialogs());
        Assert.Contains("\"archive\"", Ask(with, "ask", """{"kind":"archive"}"""));
        Assert.Contains("\".w3n\"", Ask(with, "ask", """{"kind":"campaign"}"""));
        Assert.Contains("\"result\":null", Ask(with, "ask", """{"kind":"folder"}"""));
    }

    [Fact]
    public void The_map_the_program_was_started_with_is_given_once()
    {
        var asked = 0;
        var subject = new MapSubject(_ => [], null, () => $@"C:\Maps\Arena{++asked}");
        using var runner = new MessageRunner([subject]);

        Assert.Contains("Arena1", Ask(runner, "map.startup"));
        Assert.Contains("\"result\":null", Ask(runner, "map.startup"));
        Assert.Equal(1, asked);
        Assert.Contains("\"result\":null", Ask(new MapSubject(_ => []), "startup", "{}"));
    }

    [Fact]
    public async Task The_map_to_open_first_is_read_before_it_is_asked_for()
    {
        using var files = TextMap.Folder("a", "war3map.w3i");
        var (subject, told) = Subject(files.Map);
        using var go = new ManualResetEventSlim();
        OpenMap? prepared = null;

        subject.ReadAhead(map =>
        {
            Assert.Same(map, subject.Nearest); // its imports are looked for meanwhile
            go.Wait();
            prepared = map;
        });
        Assert.Null(subject.Current);
        Assert.Empty(told);
        var opening = Task.Run(() => subject.Open(files.Map, false));
        await Task.Delay(100);
        Assert.False(opening.IsCompleted);
        go.Set();
        await opening;

        Assert.NotNull(prepared);
        Assert.Same(prepared, subject.Current);
        Assert.Same(prepared, subject.Nearest);
        Assert.Equal(["opened", "changed"], told);

        // Once: it may be another one the next time.
        subject.Open(files.Map, false);
        Assert.NotSame(prepared, subject.Current);
    }

    [Fact]
    public void One_that_was_saved_since_is_read_again_and_so_is_another()
    {
        using var files = TextMap.Folder("a", "war3map.w3i");
        using var other = TextMap.Folder("a", "war3map.w3i");
        var (subject, _) = Subject(files.Map);
        using var read = new ManualResetEventSlim();
        subject.ReadAhead(_ => read.Set());
        Assert.True(read.Wait(TimeSpan.FromSeconds(20)));
        File.WriteAllText(files.File("a"), "saved");
        File.WriteAllText(files.File("war3map.w3i"), "saved");

        subject.Open(files.Map, false);

        Assert.Equal("saved", subject.Need().Text("a").Text);

        (subject, _) = Subject(files.Map);
        subject.ReadAhead(_ => { });
        subject.Open(other.Map, false);
        Assert.Equal(other.Folder, subject.Need().Store.Path);
    }

    [Fact]
    public void Of_one_that_cannot_be_read_the_page_is_told_when_it_opens_it()
    {
        using var files = TextMap.Folder("a");
        var broken = Path.Combine(files.Root, "broken.w3x");
        File.WriteAllText(broken, "no archive");
        var (subject, _) = Subject(broken);

        subject.ReadAhead(_ => Assert.Fail("There is no map."));

        Assert.Equal(MapError.MapFile, TextMap.Refused(() => subject.Open(broken, false)));
        Assert.Null(subject.Nearest);
        subject.Open(files.Map, false);

        // Not while a map is open, nor where there is none to open first.
        subject.ReadAhead(_ => Assert.Fail("A map is open."));
        Assert.Same(subject.Current, subject.Nearest);
        (subject, _) = Subject();
        subject.ReadAhead(_ => Assert.Fail("There is no map."));
        Assert.Null(subject.Nearest);
    }

    // The subject with a part for the file a, and the C# events it raised, in order.
    private static (MapSubject Subject, List<string> Told) Subject(string? first = null)
    {
        var subject = new MapSubject(map => [new TextPart(map, "a"), map.Strings], startup: () => first);
        var told = new List<string>();
        subject.Opened += () => told.Add("opened");
        subject.Changed += _ => told.Add("changed");
        return (subject, told);
    }

    private static string Ask(MapSubject subject, string command, string args)
    {
        using var runner = new MessageRunner([subject]);
        return Ask(runner, "map." + command, args);
    }

    private static string Ask(MessageRunner runner, string command, string args = "{}")
    {
        var reply = new TaskCompletionSource<string>();
        runner.Receive($$"""{"id":1,"command":"{{command}}","args":{{args}}}""", reply.SetResult);
        return reply.Task.WaitAsync(TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();
    }

    private static Enum? Refused(MapSubject subject, string command, string args) =>
        Ask(subject, command, args).Contains("\"code\":\"noDialogs\"") ? DialogError.NoDialogs : null;

    private sealed class Dialogs : IDialogs
    {
        public string? AskFolder(string text) => null;

        public string? AskArchive(string text) => "archive";

        public MapPlace? AskNewMap(string text, MapPlace? like = null, string extension = ".w3x") => null;

        public string? AskFile(string text, IReadOnlyList<string> extensions) => string.Join(' ', extensions);

        public IReadOnlyList<string>? AskFiles(string text, IReadOnlyList<string>? extensions) => null;

        public string? AskNewFile(string text, string name, IReadOnlyList<string> extensions) => null;
    }
}
