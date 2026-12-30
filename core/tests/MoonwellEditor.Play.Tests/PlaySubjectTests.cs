using System.ComponentModel;
using System.Text;
using System.Text.Json;

namespace MoonwellEditor.Play.Tests;

/// <summary>Playing the open map, with a game that is not there.</summary>
public sealed class PlaySubjectTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "play", Guid.NewGuid().ToString("N")[..8]);
    private readonly FakeWarcraft _warcraft = new();
    private readonly MapSubject _maps = new(map => [new TextPart(map), map.Strings]);
    private readonly PlaySubject _play;
    private readonly MessageRunner _runner;
    private readonly List<PlayState> _heard = [];
    private readonly List<string> _late = [];

    public PlaySubjectTests()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Program)!);
        File.WriteAllText(Program, "");
        _play = new PlaySubject(_maps, () => Install, _warcraft, Copies);
        _runner = new MessageRunner([_maps, _play]);
        _runner.Told += text =>
        {
            var message = JsonDocument.Parse(text).RootElement;
            if (message.GetProperty("event").GetString() == "play.changed")
            {
                _heard.Add(message.GetProperty("payload").Deserialize<PlayState>(JsonSerializerOptions.Web)!);
            }
        };
    }

    private string Install => Path.Combine(_root, "Warcraft III");

    private string Program => Path.Combine(Install, "_retail_", "x86_64", "Warcraft III.exe");

    private string Copies => Path.Combine(_root, "copies");

    public void Dispose()
    {
        _runner.Dispose();
        Directory.Delete(_root, true);
    }

    [Fact]
    public async Task A_folder_is_played_as_an_archive_with_its_imports_and_the_edits_that_are_not_saved()
    {
        using var files = TempMap.Of("we-3.0");
        Directory.CreateDirectory(Path.Combine(files.Folder, "war3mapImported"));
        File.WriteAllText(Path.Combine(files.Folder, "war3mapImported", "a.txt"), "import");
        Directory.CreateDirectory(Path.Combine(files.Folder, ".git"));
        File.WriteAllText(Path.Combine(files.Folder, ".git", "HEAD"), "");
        _maps.Open(files.Map, false);
        Note.Set("new");

        Assert.Equal("", (await Start()).GetProperty("note").GetString());

        var copy = Path.Combine(Copies, "map.w3x");
        Assert.Equal((Program, $"-launch -nowfpause -loadfile \"{copy}\""), Assert.Single(_warcraft.Started));
        var played = MapArchive.Open(copy);
        Assert.Equal("new", Encoding.UTF8.GetString(played.Read(TextPart.File)!));
        Assert.Equal("import", Encoding.UTF8.GetString(played.Read(@"war3mapImported\a.txt")!));
        Assert.Equal(File.ReadAllBytes(Path.Combine(files.Folder, "war3map.w3u")), played.Read("war3map.w3u"));
        Assert.Null(played.Read(@".git\HEAD"));

        // The map itself has them only once it is saved.
        Assert.False(File.Exists(Path.Combine(files.Folder, TextPart.File)));
        Assert.True(_maps.Need().State().Dirty);
        Assert.Equal([new PlayState(true, null)], _heard);
    }

    [Fact]
    public async Task An_archive_is_played_as_a_copy_with_the_edits_that_are_not_saved()
    {
        using var files = TempMap.OfArchive();
        var before = File.ReadAllBytes(files.Map);
        _maps.Open(files.Map, false);
        Note.Set("new");
        await Start();
        var played = MapArchive.Open(Path.Combine(Copies, "Sample.w3x"));
        Assert.Equal("new", Encoding.UTF8.GetString(played.Read(TextPart.File)!));
        Assert.Equal(before, File.ReadAllBytes(files.Map));
        Assert.Equal(["Sample.w3x"], Kept());
    }

    // The game goes by the extension for the data of a map whose info file does not say which it has.
    [Fact]
    public async Task A_map_of_Reign_of_Chaos_is_played_as_one()
    {
        using var files = TempMap.Of("we-3.0");
        File.WriteAllBytes(Path.Combine(files.Folder, "war3map.w3i"), MapInfos.ReignOfChaos);
        _maps.Open(files.Map, false);

        await Start();

        var copy = Path.Combine(Copies, "map.w3m");
        Assert.Contains(copy, Assert.Single(_warcraft.Started).Arguments);
        Assert.Equal(_maps.Need().Options, MapOptions.Read(MapStore.Open(copy)));
    }

    [Fact]
    public void A_map_with_no_picture_for_the_minimap_gets_a_black_one()
    {
        using var files = TempMap.Of(null);
        File.WriteAllText(Path.Combine(files.Folder, "war3map.w3i"), "");
        MapCopy.Archive(MapStore.Open(files.Map), [], Path.Combine(_root, "none.w3x"));
        Assert.Equal(18 + (256 * 256 * 4), MapArchive.Open(Path.Combine(_root, "none.w3x")).Read("war3mapMap.tga")!.Length);

        File.WriteAllText(Path.Combine(files.Folder, "war3mapMap.blp"), "own");
        MapCopy.Archive(MapStore.Open(files.Map), [], Path.Combine(_root, "own.w3x"));
        Assert.Null(MapArchive.Open(Path.Combine(_root, "own.w3x")).Read("war3mapMap.tga"));
    }

    [Fact]
    public async Task Playing_again_ends_the_game_before_and_its_late_end_counts_for_nothing()
    {
        using var files = TempMap.Of("we-3.0");
        _maps.Open(files.Map, false);
        await Start();
        await Start();
        var (first, second) = (_warcraft.Games[0], _warcraft.Games[1]);
        Assert.True(first.Over && !second.Over);
        first.Ends(-1);
        Assert.True(await Running());

        second.Ends(1);
        Assert.False(await Running());
        Assert.Equal([new(true, null), new(false, null), new(true, null), new(false, 1)], _heard);
    }

    [Fact]
    public async Task The_end_of_a_game_that_ends_at_once_is_told_after_its_start()
    {
        using var files = TempMap.Of("we-3.0");
        _maps.Open(files.Map, false);
        Task? end = null;
        _runner.Told += text =>
        {
            // Heard while the start is being told, by a page that takes a moment.
            if (text.Contains("\"running\":true", StringComparison.Ordinal))
            {
                end = Task.Run(() => _warcraft.Games[0].Ends(1));
                end.Wait(200);
                _late.Add("start");
            }
            else if (text.Contains("\"running\":false", StringComparison.Ordinal))
            {
                _late.Add("end");
            }
        };

        await Start();
        await end!;

        Assert.Equal(["start", "end"], _late);
        Assert.False(await Running());
    }

    [Fact]
    public async Task Only_the_copy_of_the_map_played_last_is_kept()
    {
        using var first = TempMap.Of("we-3.0");
        using var second = TempMap.OfArchive();
        _maps.Open(first.Map, false);
        await Start();
        _warcraft.Games[0].Ends(0);

        // The games saved in it need it.
        Assert.Equal(["map.w3x"], Kept());

        _maps.Open(second.Map, false);
        await Start();
        Assert.Equal(["Sample.w3x"], Kept());

        await Ask("play.stop");
        _warcraft.Fails = true;
        Assert.Equal("notStarted", await Refused());
        Assert.Empty(Kept());
    }

    // The user can open a copy, to have back what was not saved, and go on with it as their map.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task A_copy_that_the_user_opened_once_is_never_deleted_or_written_over(bool saved, bool sameName)
    {
        using var files = TempMap.OfArchive();
        using var other = TempMap.Of("we-3.0");
        _maps.Open(files.Map, false);
        Note.Set("new");
        await Start();
        var recovered = Path.Combine(Copies, "Sample.w3x");
        _maps.Open(recovered, true);
        if (saved)
        {
            Note.Set("newer");
            _maps.Need().Save();
        }

        _maps.Open(sameName ? files.Map : other.Map, false);
        await Start();
        await Start();

        Assert.Equal(saved ? "newer" : "new", Encoding.UTF8.GetString(MapArchive.Open(recovered).Read(TextPart.File)!));
        Assert.Equal(sameName ? ["Sample 2.w3x", "Sample.w3x"] : ["Sample.w3x", "map.w3x"], Kept());
        Assert.Contains(sameName ? "Sample 2.w3x" : "map.w3x", _warcraft.Started[^1].Arguments);
    }

    [Fact]
    public async Task A_copy_that_another_program_saved_is_the_users()
    {
        using var files = TempMap.OfArchive();
        using var other = TempMap.Of("we-3.0");
        _maps.Open(files.Map, false);
        await Start();
        MapArchive.Open(Path.Combine(Copies, "Sample.w3x")).Write([("mine.txt", [1])]);

        _maps.Open(other.Map, false);
        await Start();

        Assert.Equal([1], MapArchive.Open(Path.Combine(Copies, "Sample.w3x")).Read("mine.txt"));
    }

    [Fact]
    public async Task A_folder_is_played_without_the_files_that_no_archive_can_have()
    {
        using var files = TempMap.Of("we-3.0");
        File.WriteAllText(Path.Combine(files.Folder, "Half\ud800.txt"), "x");
        File.WriteAllText(Path.Combine(files.Folder, "Заметки.txt"), "x");
        _maps.Open(files.Map, false);

        var note = (await Start()).GetProperty("note").GetString();

        Assert.Contains("Half", note);
        Assert.DoesNotContain("Заметки", note);
        Assert.Single(_warcraft.Started);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_copy_that_was_opened_as_the_map_is_left_as_it_is(bool fails)
    {
        using var files = TempMap.OfArchive();
        Directory.CreateDirectory(Copies);
        var map = Path.Combine(Copies, "Sample.w3x");
        File.Move(files.Map, map);
        var before = File.ReadAllBytes(map);
        _maps.Open(map, false);
        Note.Set("new");
        _warcraft.Fails = fails;

        await Reply("play.start");

        Assert.Equal(before, File.ReadAllBytes(map));
        if (!fails)
        {
            var copy = Path.Combine(Copies, "Sample 2.w3x");
            Assert.Contains(copy, Assert.Single(_warcraft.Started).Arguments);
            Assert.Equal("new", Encoding.UTF8.GetString(MapArchive.Open(copy).Read(TextPart.File)!));
        }
    }

    [Fact]
    public async Task A_copy_with_too_long_a_path_for_the_game_is_not_made()
    {
        var folder = Path.Combine(_root, new string('a', PlaySubject.LongestPath - _root.Length - "/".Length - "/Map.w3".Length));
        using var runner = new MessageRunner([new PlaySubject(_maps, () => Install, _warcraft, folder)]);
        using var files = TempMap.Of("we-3.0");
        _maps.Open(files.Map, false);

        var reply = new TaskCompletionSource<string>();
        runner.Receive("""{"id":1,"command":"play.start"}""", reply.SetResult);

        Assert.Contains("\"noCopy\"", await reply.Task);
        Assert.Empty(_warcraft.Started);
        Assert.False(Directory.Exists(folder));
    }

    // A program of Windows stands in for the game.
    [Fact]
    public async Task A_game_tells_its_exit_code_and_can_be_ended_after_that()
    {
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var ended = new TaskCompletionSource<int>();
        var game = new Warcraft().Start(Path.Combine(system, "cmd.exe"), "/c exit 3", ended.SetResult);

        Assert.Equal(3, await ended.Task.WaitAsync(TimeSpan.FromSeconds(20)));
        game.End();
        await Task.Delay(100);
        game.End();

        Assert.Throws<Win32Exception>(() => new Warcraft().Start(Path.Combine(_root, "none.exe"), "", _ => { }));
    }

    [Fact]
    public async Task Stop_ends_the_game_and_does_nothing_without_one()
    {
        using var files = TempMap.Of("we-3.0");
        _maps.Open(files.Map, false);
        await Ask("play.stop");
        await Start();
        await Ask("play.stop");
        Assert.True(_warcraft.Games[0].Over);
        Assert.Equal([new(true, null), new PlayState(false, null)], _heard);
    }

    [Fact]
    public async Task A_game_that_the_editor_did_not_start_is_left_alone()
    {
        using var files = TempMap.Of("we-3.0");
        _maps.Open(files.Map, false);
        _warcraft.OpenElsewhere = true;
        Assert.Equal("gameOpen", await Refused());
        Assert.Empty(_warcraft.Started);
        Assert.False(Directory.Exists(Copies));
    }

    [Fact]
    public async Task What_cannot_be_played_says_why()
    {
        Assert.Equal("noMap", await Refused());
        using var files = TempMap.Of("we-3.0");
        _maps.Open(files.Map, false);

        _warcraft.Fails = true;
        Assert.Equal("notStarted", await Refused());
        Assert.False(await Running());

        // A file where the folder for the copy goes.
        Directory.Delete(Copies, true);
        File.WriteAllText(Copies, "");
        Assert.Equal("noCopy", await Refused());

        File.Delete(Program);
        Assert.Equal("noGame", await Refused());
    }

    [Theory]
    [InlineData(@"C:\maps\Lost Temple.w3x", "Lost Temple.w3x")]
    [InlineData(@"C:\maps\Lost Temple.w3m\", "Lost Temple.w3x")]
    [InlineData(@"C:\maps\Älvdal.w3x", "Map.w3x")]
    [InlineData(@"C:\maps\A name that is longer than there is room for in the path.w3x", "Map.w3x")]
    public void The_copy_has_the_maps_name_where_the_game_can_open_that(string map, string name) =>
        Assert.Equal(name, PlaySubject.NameOf(map, ".w3x", 40));

    [Theory]
    [InlineData(@"C:\maps\Arena v1.2", "Arena v1.2.w3x")]
    [InlineData(@"C:\maps\Arena v1.3\", "Arena v1.3.w3x")]
    [InlineData(@"C:\maps\Arena v1.3.W3X", "Arena v1.3.w3x")]
    public void Of_a_maps_name_only_the_extension_of_a_map_goes(string map, string name) =>
        Assert.Equal(name, PlaySubject.NameOf(map, ".w3x", 40));

    // The maps in the folder for the copies.
    private IEnumerable<string?> Kept() => Directory.GetFiles(Copies, "*.w3x").Select(Path.GetFileName).Order(StringComparer.Ordinal);

    private TextPart Note => _maps.Need().Part<TextPart>();

    private async Task<JsonElement> Reply(string command)
    {
        var reply = new TaskCompletionSource<string>();
        _runner.Receive(JsonSerializer.Serialize(new { id = 1, command, args = new { } }), reply.SetResult);
        return JsonDocument.Parse(await reply.Task).RootElement;
    }

    private async Task<JsonElement> Ask(string command)
    {
        var reply = await Reply(command);
        Assert.True(reply.GetProperty("ok").GetBoolean(), reply.GetRawText());
        return reply.GetProperty("result");
    }

    private Task<JsonElement> Start() => Ask("play.start");

    private async Task<bool> Running() => (await Ask("play.state")).GetProperty("running").GetBoolean();

    private async Task<string> Refused() => (await Reply("play.start")).GetProperty("error").GetProperty("code").GetString()!;

    /// <summary>A file of the map that the map had not, as text.</summary>
    private sealed class TextPart(OpenMap map) : IMapPart
    {
        public const string File = "note.txt";
        private string? _text;

        public string Name => "note";

        public IReadOnlyList<string> Problems => [];

        public int Changes() => _text == null ? 0 : 1;

        public void Set(string text) => map.Do(this, edit =>
        {
            _text = text;
            edit.Did(() => _text = text, () => _text = null);
        });

        public void Write(SaveFiles save)
        {
            if (_text != null)
            {
                save.Put(File, Encoding.UTF8.GetBytes(_text));
            }
        }

        public void Saved()
        {
        }
    }

    private sealed class FakeWarcraft : IWarcraft
    {
        public bool OpenElsewhere { get; set; }

        public bool Fails { get; set; }

        public List<(string Program, string Arguments)> Started { get; } = [];

        public List<FakeGame> Games { get; } = [];

        public bool Open => OpenElsewhere || Games.Any(game => !game.Over);

        public IGame Start(string program, string arguments, Action<int> ended)
        {
            if (Fails)
            {
                throw new Win32Exception(5);
            }

            Started.Add((program, arguments));
            Games.Add(new FakeGame(ended));
            return Games[^1];
        }
    }

    private sealed class FakeGame(Action<int> ended) : IGame
    {
        public bool Over { get; private set; }

        public void End() => Over = true;

        public void Ends(int code)
        {
            Over = true;
            ended(code);
        }
    }
}
