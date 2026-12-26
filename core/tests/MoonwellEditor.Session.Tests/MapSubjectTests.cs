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
        Assert.False(string.IsNullOrEmpty(info.Title));
        Assert.True(info.Expansion);
        Assert.Equal("Default", info.Options?.DataSet);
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
        Assert.Equal(DialogError.NoDialogs, Refused(without, "ask", """{"archive":true}"""));
        var with = new MapSubject(_ => [], new Dialogs());
        Assert.Contains("\"archive\"", Ask(with, "ask", """{"archive":true}"""));
        Assert.Contains("\"result\":null", Ask(with, "ask", """{"archive":false}"""));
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

    // The subject with a part for the file a, and the C# events it raised, in order.
    private static (MapSubject Subject, List<string> Told) Subject()
    {
        var subject = new MapSubject(map => [new TextPart(map, "a"), map.Strings]);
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

        public MapPlace? AskNewMap(string text) => null;

        public string? AskFile(string text, IReadOnlyList<string> extensions) => null;

        public string? AskNewFile(string text, string name, IReadOnlyList<string> extensions) => null;
    }
}
