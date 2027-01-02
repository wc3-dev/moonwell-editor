using System.Text;
using System.Text.Json;

namespace MoonwellEditor.Settings.Tests;

/// <summary>The .moonwell folder: what is read of it, written to it and heard from it.</summary>
public sealed class SettingsFolderTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "settings", Guid.NewGuid().ToString("N"));

    private readonly List<SettingsFolder> _opened = [];

    private string Folder => Path.Combine(_root, ".moonwell");

    private string StateFile => Path.Combine(Folder, "state.json");

    public void Dispose()
    {
        // A watcher holds its folder, so they go first.
        foreach (var each in _opened)
        {
            each.Dispose();
        }

        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    private SettingsFolder Open(string? folder = null)
    {
        var settings = new SettingsFolder(folder ?? Folder);
        _opened.Add(settings);
        return settings;
    }

    private string Put(string file, string text, Encoding? encoding = null)
    {
        var path = Path.Combine(Folder, file.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, encoding ?? new UTF8Encoding(false));
        return path;
    }

    private static JsonElement Value(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // A file another program has open and lets no one else read, as an editor or a scanner may for a moment.
    private static FileStream Hold(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.None);

    // Lets go of a file while the editor waits for it, for 150 ms. On a thread of its own, as those of the pool can all be busy with other tests.
    private static Task After(int milliseconds, Action act) => Task.Factory.StartNew(
        () =>
        {
            Thread.Sleep(milliseconds);
            act();
        },
        CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    [Fact]
    public void The_folder_is_the_variables_then_the_one_in_the_users_home()
    {
        var home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".moonwell");

        Assert.Equal(@"D:\scratch\home", SettingsFolder.Default(name => name == "MOONWELL_EDITOR_HOME" ? @"D:\scratch\home" : null));
        Assert.Equal(home, SettingsFolder.Default(_ => null));
        Assert.Equal(home, SettingsFolder.Default(_ => ""));
    }

    [Fact]
    public void Game_folder_comes_from_settings_with_comments_and_trailing_commas()
    {
        Put("settings.json", """
            {
              // where Warcraft III is
              "game.folder": "C:\\Games\\Warcraft III", /* the install */
              "appearance.theme": "nord",
            }
            """);

        Assert.Equal(@"C:\Games\Warcraft III", Open().GameFolder);
    }

    [Theory]
    [InlineData("""{ "game.folder": null }""")]
    [InlineData("""{ "game.folder": " " }""")]
    [InlineData("""{ "game.folder": 3 }""")]
    [InlineData("""{ }""")]
    [InlineData("""["game.folder"]""")]
    [InlineData("{ this is not json")]
    public void Settings_that_name_no_game_folder(string text)
    {
        Put("settings.json", text);

        Assert.Null(Open().GameFolder);
    }

    [Fact]
    public void Of_a_key_written_twice_the_last_counts_as_it_does_for_the_page()
    {
        Put("settings.json", """{ "game.folder": "C:\\A", "editor.reopenLastMap": true, "game.folder": "C:\\B" }""");
        Put("state.json", """{ "recentMaps": ["C:\\Maps\\A"], "recentMaps": ["C:\\Maps\\B"], "terminalHeight": 300 }""");

        var settings = Open();

        Assert.Equal(@"C:\B", settings.GameFolder);
        Assert.True(settings.ReopenLastMap);
        Assert.Equal([@"C:\Maps\B"], settings.RecentMaps);

        settings.RememberMap(@"C:\Maps\C");
        Assert.Equal([@"C:\Maps\C", @"C:\Maps\B"], settings.RecentMaps);
        Assert.Contains("300", File.ReadAllText(StateFile));
    }

    [Fact]
    public void Missing_files_give_defaults()
    {
        var settings = Open();

        Assert.Null(settings.GameFolder);
        Assert.False(settings.ReopenLastMap);
        Assert.Equal(100, settings.Scale);
        Assert.Null(settings.LastColors);
        Assert.Empty(settings.RecentMaps);
        Assert.Equal(Folder, settings.Path);
        Assert.False(Directory.Exists(Folder));   // reading does not write
    }

    [Fact]
    public void A_byte_order_mark_is_read_like_any_file()
    {
        const string Text = """{ "game.folder": "C:\\Games\\Warcraft III" }""";
        Put("settings.json", Text, new UTF8Encoding(true));

        var settings = Open();

        Assert.Equal(@"C:\Games\Warcraft III", settings.GameFolder);
        Assert.Equal(Text, settings.Files().Settings);
    }

    [Theory]
    [InlineData("""{ "game.folder": "D:\\Games\\\ud83d\uDE00\\ud83d" }""", "D:\\Games\\\ud83d\uDE00\\ud83d")]
    [InlineData("""{ "game.folder": "D:\\\ud83d\\\ude00" }""", "D:\\\ufffd\\\ufffd")]
    public void Only_half_a_letter_is_read_as_another(string text, string folder)
    {
        Put("settings.json", text);

        Assert.Equal(folder, Open().GameFolder);
    }

    [Theory]
    [InlineData("""{ "editor.reopenLastMap": true }""", true)]
    [InlineData("""{ "editor.reopenLastMap": true, /* a comment */ }""", true)]
    [InlineData("""{ "editor.reopenLastMap": false }""", false)]
    [InlineData("""{ "editor.reopenLastMap": "yes" }""", false)]
    [InlineData("""{ "editor.reopenLastMap": tru""", false)]
    public void Reopening_the_last_map_is_read_from_settings(string text, bool reopens)
    {
        Put("settings.json", text);

        Assert.Equal(reopens, Open().ReopenLastMap);
    }

    [Theory]
    [InlineData("""{ "game.graphicsMode": "sd" }""", "sd")]
    [InlineData("""{ "game.graphicsMode": 2 }""", "de")]
    [InlineData("{}", "de")]
    public void The_graphics_mode_is_the_one_written_there(string text, string mode)
    {
        Put("settings.json", text);

        Assert.Equal(mode, Open().GraphicsMode);
    }

    [Theory]
    [InlineData("""{ "appearance.uiScale": 120 }""", 120)]
    [InlineData("""{ "appearance.uiScale": 80 }""", 80)]
    [InlineData("{ // one\u2028two\n\"appearance.uiScale\": 120 }", 120)]
    [InlineData("{ /* one\u2029two */ // three\u2029four\n\"a\u2028b\": \"\u2028\", \"appearance.uiScale\": 120 }", 120)]
    [InlineData("""{ "appearance.uiScale": 85 }""", 100)]
    [InlineData("""{ "appearance.uiScale": "120" }""", 100)]
    [InlineData("""{ "appearance.uiScale": 120.5 }""", 100)]
    [InlineData("""{ "appearance.uiScale": 1e30 }""", 100)]
    public void The_scale_is_one_the_editor_has(string text, int scale)
    {
        Put("settings.json", text);

        Assert.Equal(scale, Open().Scale);
    }

    [Fact]
    public void Settings_are_read_as_the_file_is_now()
    {
        var settings = Open();
        Assert.False(settings.ReopenLastMap);

        Put("settings.json", """{ "editor.reopenLastMap": true, "appearance.uiScale": 80 }""");

        Assert.True(settings.ReopenLastMap);
        Assert.Equal(80, settings.Scale);
    }

    [Fact]
    public void The_last_theme_gives_the_window_its_colours()
    {
        Put("state.json", """
            {
              "recentMaps": [],
              "lastTheme": {
                "id": "light-plus",
                "scheme": "light",
                "vars": { "--background-gutter": "#e1e1e1", "--border-normal": "#D1D1D1" }
              }
            }
            """);

        Assert.Equal(new WindowColors("#e1e1e1", "#D1D1D1"), Open().LastColors);
    }

    [Theory]
    [InlineData("""{ "recentMaps": [] }""")]
    [InlineData("""{ "lastTheme": { "vars": { "--background-gutter": "#e1e1e1" } } }""")]
    [InlineData("""{ "lastTheme": { "vars": { "--background-gutter": "red", "--border-normal": "#d1d1d1" } } }""")]
    [InlineData("""{ "lastTheme": { "vars": { "--background-gutter": 3, "--border-normal": "#d1d1d1" } } }""")]
    [InlineData("""{ "lastTheme": { "vars": [] } }""")]
    [InlineData("""{ "lastTheme": "light-plus" }""")]
    [InlineData("""{ "lastTheme": null }""")]
    [InlineData("not json")]
    public void No_last_theme_leaves_the_window_its_own_colours(string state)
    {
        Put("state.json", state);

        Assert.Null(Open().LastColors);
    }

    [Fact]
    public void Remembered_maps_are_newest_first_without_duplicates_and_at_most_ten()
    {
        var settings = Open();
        for (var i = 1; i <= 12; i++)
        {
            settings.RememberMap($@"C:\Maps\map{i}");
        }

        settings.RememberMap(@"c:\maps\MAP5");   // the same folder, spelled differently

        Assert.Equal(10, settings.RecentMaps.Count);
        Assert.Equal(@"c:\maps\MAP5", settings.RecentMaps[0]);
        Assert.Equal(@"C:\Maps\map12", settings.RecentMaps[1]);
        Assert.Single(settings.RecentMaps, map => map.Equals(@"C:\Maps\map5", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(@"C:\Maps\map2", settings.RecentMaps);
        Assert.Equal(settings.RecentMaps, Open().RecentMaps);   // saved
    }

    [Fact]
    public void A_forgotten_map_leaves_the_others_in_their_order()
    {
        var settings = Open();
        settings.RememberMap(@"C:\Maps\a");
        settings.RememberMap(@"C:\Maps\b");
        settings.RememberMap(@"C:\Maps\c");

        settings.ForgetMap(@"c:\maps\B");   // the same folder, spelled differently

        Assert.Equal([@"C:\Maps\c", @"C:\Maps\a"], settings.RecentMaps);
        Assert.Equal(settings.RecentMaps, Open().RecentMaps);   // saved
    }

    [Fact]
    public void A_state_file_with_a_mistake_starts_over_and_is_kept_beside_the_new_one()
    {
        const string State = """{ "recentMaps": ["C:\\Maps\\A"], "terminalHeight": 300""";
        Put("state.json", State);
        var settings = Open();

        Assert.Empty(settings.RecentMaps);
        settings.RememberMap(@"C:\Maps\C");
        Assert.Equal([@"C:\Maps\C"], settings.RecentMaps);

        // What a person could still read in it is not lost.
        Assert.Equal(State, File.ReadAllText(StateFile + ".bak"));
    }

    [Theory]
    [InlineData("""{ "terminalHeight": 300 }""")]
    [InlineData("")]
    [InlineData(" \r\n")]
    [InlineData("// nothing here yet\n/* nor here */\n")]
    public void A_good_state_file_or_an_empty_one_is_changed_without_a_copy(string state)
    {
        Put("state.json", state);
        var settings = Open();

        settings.RememberMap(@"C:\Maps\C");

        Assert.Equal([@"C:\Maps\C"], settings.RecentMaps);
        Assert.False(File.Exists(StateFile + ".bak"));
    }

    // JSON can have half a letter (of a pair of surrogates), which no text of ours can.
    [Theory]
    [InlineData("""{ "game.folder": "D:\ud83d", "editor.reopenLastMap": true }""", "{}")]
    [InlineData("""{ "game.graphicsMode": "\ud800", "editor.reopenLastMap": true }""", "{}")]
    [InlineData("""{ "\udc00": 1, "editor.reopenLastMap": true }""", """{ "\ud800": 1, "recentMaps": [] }""")]
    [InlineData("""{ "editor.reopenLastMap": true }""", """{ "recentMaps": ["D:\\Maps\\\ud83d.w3x", "D:\\Maps\\Arena.w3x"] }""")]
    [InlineData("""{ "editor.reopenLastMap": true }""", """{ "lastTheme": { "vars": { "--background-gutter": "\ud800" } } }""")]
    public void Half_a_letter_in_a_file_does_not_stop_the_editor(string text, string state)
    {
        Put("settings.json", text);
        Put("state.json", state);
        var settings = Open();
        Assert.True(settings.ReopenLastMap);
        _ = (settings.GameFolder, settings.GraphicsMode, settings.LastColors, settings.LastMap, settings.FindRecentMaps());

        settings.RememberMap(@"D:\Maps\Other.w3x");
        settings.SetState("a", Value("1"));

        Assert.Equal(@"D:\Maps\Other.w3x", Open().RecentMaps[0]);
        Assert.Equal([StateFile], Directory.GetFiles(Folder, "state*"));
    }

    [Fact]
    public void One_of_all_editors_that_start_at_once_gets_the_turn()
    {
        Put("state.json", """{ "updates": { "latest": "0.6.0" } }""");
        var editors = Enumerable.Range(0, 8).Select(_ => Open()).ToList();

        var turns = editors.AsParallel().WithDegreeOfParallelism(8).Select(each => each.TakeTurn("updates", "asked", TimeSpan.FromDays(1))).ToList();

        Assert.Single(turns, turn => turn);
        Assert.Equal("0.6.0", Open().StateOf("updates", "latest")?.GetString());
        Assert.True(Open().TakeTurn("updates", "asked", TimeSpan.Zero));
    }

    // It would be taken at every start then.
    [Fact]
    public void A_turn_that_cannot_be_kept_is_none()
    {
        using (Hold(Put("state.json", "{}")))
        {
            Assert.ThrowsAny<Exception>(() => Open().TakeTurn("updates", "asked", TimeSpan.FromDays(1)));
        }
    }

    [Fact]
    public void SetState_keeps_the_other_keys()
    {
        var settings = Open();
        settings.RememberMap(@"C:\Maps\a");

        settings.SetState("terminalHeight", Value("300"));
        settings.SetState("columns", Value("""{ "unit": ["uhpm"], "name": "Å <b>" }"""));
        settings.SetState("terminalHeight", Value("320"));

        var text = File.ReadAllText(StateFile);
        using var state = JsonDocument.Parse(text);
        Assert.Equal(
            ["recentMaps", "terminalHeight", "columns"], state.RootElement.EnumerateObject().Select(each => each.Name));
        Assert.Equal(320, state.RootElement.GetProperty("terminalHeight").GetInt32());
        Assert.Equal("uhpm", state.RootElement.GetProperty("columns").GetProperty("unit")[0].GetString());
        Assert.Equal([@"C:\Maps\a"], Open().RecentMaps);
        Assert.Contains("Å <b>", text);   // for a person to read
        Assert.Contains("\n  \"terminalHeight\": 320", text);
    }

    [Theory]
    [InlineData("../x.json")]
    [InlineData(@"..\x.json")]
    [InlineData("themes/../../x.json")]
    [InlineData("state.json")]
    [InlineData("config.toml")]
    [InlineData("Settings.json")]
    [InlineData("themes/a/b.json")]
    [InlineData(@"themes\a.json")]
    [InlineData("themes/.json")]
    [InlineData("themes/.hidden.json")]
    [InlineData("themes/a.json\n")]
    [InlineData("themes/a.json:stream")]
    [InlineData("themes/a.txt")]
    [InlineData("schemas/theme.json")]
    [InlineData("schemas/a/b.schema.json")]
    [InlineData("")]
    public void Write_refuses_names_outside_the_folder(string file)
    {
        var settings = Open();

        Assert.Throws<ArgumentException>(() => settings.Write(file, "{}"));
        Assert.Throws<ArgumentException>(() => settings.PathOf(file));

        Assert.False(File.Exists(Path.Combine(_root, "x.json")));
        Assert.False(Directory.Exists(Folder));
    }

    [Fact]
    public void The_places_that_can_be_opened()
    {
        var settings = Open();

        Assert.Equal(Folder, settings.PathOf(null));
        Assert.Equal(Path.Combine(Folder, "themes"), settings.PathOf("themes"));
        Assert.Equal(Path.Combine(Folder, "themes", "mine.json"), settings.PathOf("themes/mine.json"));
    }

    [Fact]
    public void Write_makes_the_folders_and_the_file_and_leaves_no_temporary_file()
    {
        var settings = Open();
        var files = new[]
        {
            "settings.json", "hotkeys.json", "themes/My Theme.json", "themes/a.b-c_d.json", "schemas/theme.schema.json",
        };

        foreach (var file in files)
        {
            settings.Write(file, "{ \"file\": \"" + file + "\" }");
        }

        foreach (var file in files)
        {
            Assert.Equal("{ \"file\": \"" + file + "\" }", File.ReadAllText(Path.Combine(Folder, file)));
        }

        Assert.Empty(Directory.EnumerateFiles(Folder, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void What_is_there_already_is_not_written_again()
    {
        var settings = Open();
        settings.Write("settings.json", "{ \"a\": 1 }");
        settings.RememberMap(@"C:\Maps\a");
        var path = Path.Combine(Folder, "settings.json");
        var old = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, old);
        File.SetLastWriteTimeUtc(StateFile, old);

        settings.Write("settings.json", "{ \"a\": 1 }");
        settings.RememberMap(@"C:\Maps\a");

        Assert.Equal(old, File.GetLastWriteTimeUtc(path));
        Assert.Equal(old, File.GetLastWriteTimeUtc(StateFile));

        settings.Write("settings.json", "{ \"a\": 2 }");

        Assert.NotEqual(old, File.GetLastWriteTimeUtc(path));
        Assert.Equal("{ \"a\": 2 }", File.ReadAllText(path));
    }

    [Fact]
    public void The_page_gets_the_files_as_they_are()
    {
        const string Theme = "// from \"Nord\"\n{ \"name\": \"Nord \u00e5\", \"type\": \"dark\" }\n";
        Put("settings.json", "{ \"game.folder\": \"C:\\\\Games\" }");
        Put("state.json", """{ "terminalHeight": 300 }""");
        Put("themes/b.json", Theme);
        Put("themes/a.json", "{}");
        Put("themes/notes.txt", "not a theme");
        Put("themes/mine.json.tmp", "half");

        var files = Open().Files();

        Assert.Equal(Folder, files.Folder);
        Assert.Equal("{ \"game.folder\": \"C:\\\\Games\" }", files.Settings);
        Assert.Null(files.Hotkeys);
        Assert.Equal("""{ "terminalHeight": 300 }""", files.State);
        Assert.Equal([new("themes/a.json", "{}"), new("themes/b.json", Theme)], files.Themes);
        Assert.Empty(files.Unreadable);   // a missing file is not one
    }

    [Fact]
    public async Task A_file_that_is_held_for_a_moment_is_waited_for()
    {
        var settingsFile = Put("settings.json", """{ "appearance.theme": "nord" }""");
        var theme = Put("themes/mine.json", "{ \"name\": \"Mine\" }");
        var settings = Open();
        using var heldSettings = Hold(settingsFile);
        using var heldTheme = Hold(theme);
        var released = After(40, () =>
        {
            heldSettings.Dispose();
            heldTheme.Dispose();
        });

        var files = settings.Files();
        await released;

        Assert.Equal("""{ "appearance.theme": "nord" }""", files.Settings);
        Assert.Equal("themes/mine.json", files.Themes[0].File);
        Assert.Empty(files.Unreadable);
    }

    [Fact]
    public void A_file_that_stays_held_is_not_taken_for_a_missing_one()
    {
        var settingsFile = Put("settings.json", """{ "game.folder": "C:\\Chosen" }""");
        Put("hotkeys.json", """{ "save": [] }""");
        Put("state.json", "{}");
        var theme = Put("themes/held.json", "{ \"name\": \"Held\" }");
        Put("themes/fine.json", "{ \"name\": \"Fine\" }");
        using var heldSettings = Hold(settingsFile);
        using var heldTheme = Hold(theme);

        var settings = Open();
        var files = settings.Files();

        // It is named, with no text; one that was read is not.
        Assert.Null(settings.GameFolder);
        Assert.Equal(["settings.json", "themes/held.json"], files.Unreadable);
        Assert.Null(files.Settings);
        Assert.Equal("""{ "save": [] }""", files.Hotkeys);
        Assert.Equal("{}", files.State);
        Assert.Equal(["themes/fine.json"], files.Themes.Select(each => each.File));
    }

    [Fact]
    public void Two_editors_on_one_folder_keep_each_others_state()
    {
        var first = Open();
        var second = Open();   // both are made before either writes

        first.SetState("favourites", Value("""{ "unit": ["uhpm"] }"""));
        second.SetState("columns", Value("""{ "unit": ["umvs"] }"""));
        first.RememberMap(@"C:\Maps\a1");
        second.RememberMap(@"C:\Maps\b1");
        first.RememberMap(@"C:\Maps\a2");
        second.SetState("terminalHeight", Value("300"));

        using var state = JsonDocument.Parse(File.ReadAllText(StateFile));
        Assert.Equal("uhpm", state.RootElement.GetProperty("favourites").GetProperty("unit")[0].GetString());
        Assert.Equal("umvs", state.RootElement.GetProperty("columns").GetProperty("unit")[0].GetString());
        Assert.Equal(300, state.RootElement.GetProperty("terminalHeight").GetInt32());
        Assert.Equal([@"C:\Maps\a2", @"C:\Maps\b1", @"C:\Maps\a1"], first.RecentMaps);
        Assert.Equal(first.RecentMaps, second.RecentMaps);
    }

    [Fact]
    public async Task Two_editors_that_change_the_state_at_the_same_moment_both_keep_theirs()
    {
        for (var i = 0; i < 50; i++)
        {
            var first = Open();
            var second = Open();
            using var both = new Barrier(2);
            Task Remember(SettingsFolder settings, string map) => Task.Factory.StartNew(
                () =>
                {
                    both.SignalAndWait();
                    settings.RememberMap(map);
                },
                TaskCreationOptions.LongRunning);

            await Task.WhenAll(Remember(first, $@"C:\Maps\a{i}"), Remember(second, $@"C:\Maps\b{i}"));

            Assert.Equal([$@"C:\Maps\a{i}", $@"C:\Maps\b{i}"], first.RecentMaps.Take(2).Order());
        }
    }

    // Windows replaces no file that anybody has open, the editor itself included.
    [Fact]
    public async Task A_save_waits_for_a_program_that_reads_the_file()
    {
        var settingsFile = Put("settings.json", "{}");
        var stateFile = Put("state.json", "{}");
        var settings = Open();
        async Task WhileRead(string path, Action save)
        {
            var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var released = After(40, reader.Dispose);
            save();
            await released;
        }

        await WhileRead(settingsFile, () => settings.Write("settings.json", "{ \"a\": 1 }"));
        await WhileRead(stateFile, () => settings.RememberMap(@"C:\Maps\a"));

        Assert.Equal("{ \"a\": 1 }", File.ReadAllText(settingsFile));
        Assert.Equal([@"C:\Maps\a"], settings.RecentMaps);
    }

    // The page hears of what another program saved only once that has been quiet for a moment.
    [Fact]
    public void A_change_is_not_written_over_what_another_program_saved()
    {
        const string mine = "{\n  // my note\n  \"editor.confirm\": true,\n  \"appearance.theme\": \"nord\"\n}\n";
        var path = Put("settings.json", "{ \"editor.confirm\": true }");
        var settings = Open();
        settings.Watch();
        var before = settings.Files().Settings!;
        File.WriteAllText(path, mine);

        var there = settings.Change("settings.json", before.Replace("true", "false", StringComparison.Ordinal), before);

        Assert.Equal(new FileText(mine), there);
        Assert.Equal(mine, File.ReadAllText(path));
        Assert.Null(settings.Change("settings.json", mine.Replace("true", "false", StringComparison.Ordinal), mine));
        Assert.Equal(mine.Replace("true", "false", StringComparison.Ordinal), File.ReadAllText(path));

        File.Delete(path);
        Assert.Equal(new FileText(null), settings.Change("settings.json", "{}", mine));
        Assert.False(File.Exists(path));
        Assert.Null(settings.Change("settings.json", "{}", null));
        Assert.Equal(new FileText("{}"), settings.Change("settings.json", "{ }", null));

        // Another editor made the very same change.
        Assert.Null(settings.Change("settings.json", "{}", "{ }"));
        Assert.Throws<ArgumentException>(() => settings.Change("state.json", "{}", null));
    }

    [Fact]
    public async Task A_change_is_not_written_over_what_a_program_saves_while_it_holds_the_file()
    {
        var path = Put("settings.json", "{}");
        var settings = Open();
        await using var saving = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
        var saved = After(60, () =>
        {
            saving.Write("{ }"u8);
            saving.Dispose();
        });

        var there = settings.Change("settings.json", "{ \"a\": 1 }", "{}");
        await saved;

        Assert.Equal(new FileText("{ }"), there);
        Assert.Equal("{ }", File.ReadAllText(path));
    }

    // One program lets nobody read it, another only keeps it from being replaced.
    [Theory]
    [InlineData(FileShare.None)]
    [InlineData(FileShare.Read)]
    public async Task A_file_that_could_not_be_changed_is_told_of_once_it_can_be(FileShare share)
    {
        var path = Put("settings.json", "{}");
        var settings = Open();
        settings.Watch();
        await Task.Delay(300);
        var told = Next(settings, "settings.json", "{}");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, share))
        {
            Assert.ThrowsAny<Exception>(() => settings.Change("settings.json", "{ \"a\": 1 }", "{}"));
        }

        await told.WaitAsync(Patience);
        Assert.Equal("{}", File.ReadAllText(path));
        Assert.Empty(Directory.EnumerateFiles(Folder, "*.tmp"));
    }

    // As programs of before save, or Windows PowerShell's Set-Content. The tests' texts are the same in every western code page.
    [Fact]
    public void A_file_in_the_computers_old_encoding_keeps_its_letters()
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, "settings.json");
        const string Text = "{\n  // f\u00fcr den Laptop\n  \"game.folder\": \"D:\\\\Spiele f\u00fcr mich\"\n}";
        File.WriteAllBytes(path, Encoding.Latin1.GetBytes(Text));
        var settings = Open();

        Assert.Equal("D:\\Spiele f\u00fcr mich", settings.GameFolder);
        Assert.Equal(Text, settings.Files().Settings);

        settings.Write("settings.json", Text + "\n");

        Assert.Equal(Text + "\n", File.ReadAllText(path));
    }

    [LinkFact]
    public async Task A_file_that_is_a_link_stays_one_and_what_it_leads_to_is_written_and_heard()
    {
        var real = Path.Combine(_root, "dotfiles", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(real)!);
        File.WriteAllText(real, "{}");
        Directory.CreateDirectory(Folder);
        var link = Path.Combine(Folder, "settings.json");
        File.CreateSymbolicLink(link, real);
        var settings = Open();
        settings.Watch();
        var written = Next(settings, "settings.json", """{ "game.folder": "C:\\A" }""");
        var folder = NextGameFolder(settings);

        settings.Write("settings.json", """{ "game.folder": "C:\\A" }""");

        Assert.Equal(real, new FileInfo(link).LinkTarget);
        Assert.Equal("""{ "game.folder": "C:\\A" }""", File.ReadAllText(real));
        Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(real)!));
        await written.WaitAsync(Patience);
        Assert.Equal(@"C:\A", await folder.WaitAsync(Patience));
    }

    [Fact]
    public void A_state_file_that_cannot_be_read_is_not_written_over()
    {
        var path = Put("state.json", """{ "terminalHeight": 300 }""");
        var settings = Open();
        using (Hold(path))
        {
            Assert.ThrowsAny<IOException>(() => settings.SetState("columns", Value("[]")));
            Assert.ThrowsAny<IOException>(() => settings.RememberMap(@"C:\Maps\a"));
            Assert.Empty(settings.RecentMaps);
        }

        Assert.Equal("""{ "terminalHeight": 300 }""", File.ReadAllText(path));
    }

    [Fact]
    public void A_side_file_another_editor_holds_does_not_stop_a_save()
    {
        Directory.CreateDirectory(Folder);
        var settings = Open();
        using var heldSettings = new FileStream(
            Path.Combine(Folder, "settings.json.tmp"), FileMode.Create, FileAccess.Write, FileShare.None);
        using var heldState = new FileStream(StateFile + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None);

        settings.Write("settings.json", "{ \"a\": 1 }");
        settings.SetState("terminalHeight", Value("300"));

        Assert.Equal("{ \"a\": 1 }", File.ReadAllText(Path.Combine(Folder, "settings.json")));
        Assert.Contains("300", File.ReadAllText(StateFile));
    }

    [Fact]
    public void A_save_that_fails_leaves_the_file_and_no_side_file()
    {
        var path = Put("settings.json", "{}");
        var settings = Open();
        using (Hold(path))
        {
            Assert.ThrowsAny<Exception>(() => settings.Write("settings.json", "{ \"a\": 1 }"));
        }

        Assert.Empty(Directory.EnumerateFiles(Folder, "*.tmp", SearchOption.AllDirectories));
        Assert.Equal("{}", File.ReadAllText(path));
    }

    [Fact]
    public void A_folder_that_cannot_be_watched_does_not_stop_the_editor()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Folder, "not a folder");
        var isFile = Open();
        var noName = Open(Path.Combine(_root, "bad\0name"));

        foreach (var settings in new[] { isFile, noName })
        {
            settings.Watch();

            Assert.Null(settings.GameFolder);
            Assert.Null(settings.LastColors);
            Assert.Empty(settings.Files().Themes);
        }
    }

    [Fact]
    public void A_themes_folder_that_is_a_file_does_not_stop_the_editor()
    {
        Put("themes", "not a folder");
        var settings = Open();

        settings.Watch();

        Assert.Empty(settings.Files().Themes);
    }

    // Waits for the first change of a file; the watcher raises on a thread of its own.
    private static Task<SettingsChange> Next(SettingsFolder settings, string file)
    {
        var heard = new TaskCompletionSource<SettingsChange>(TaskCreationOptions.RunContinuationsAsynchronously);
        settings.Changed += change =>
        {
            if (change.File == file)
            {
                heard.TrySetResult(change);
            }
        };
        return heard.Task;
    }

    // Waits until a file is told of with a text, or with none. One can be told of more than once.
    private static Task Next(SettingsFolder settings, string file, string? text)
    {
        var heard = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        settings.Changed += change =>
        {
            if (change == new SettingsChange(file, text))
            {
                heard.TrySetResult();
            }
        };
        return heard.Task;
    }

    private static Task<string?> NextGameFolder(SettingsFolder settings)
    {
        var heard = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        settings.GameFolderChanged += folder => heard.TrySetResult(folder);
        return heard.Task;
    }

    [Fact]
    public async Task A_saved_theme_is_heard_with_its_text_and_a_deleted_one_with_none()
    {
        var gone = Put("themes/gone.json", "{}");
        var settings = Open();
        settings.Watch();
        var saved = Next(settings, "themes/mine.json");
        var deleted = Next(settings, "themes/gone.json");

        File.WriteAllText(Path.Combine(Folder, "themes", "mine.json"), "{ \"name\": \"Mine\" }");
        File.Delete(gone);

        Assert.Equal("{ \"name\": \"Mine\" }", (await saved.WaitAsync(Patience)).Text);
        Assert.Null((await deleted.WaitAsync(Patience)).Text);
    }

    [Fact]
    public async Task The_editors_own_saves_are_heard_once_and_never_the_temporary_file()
    {
        var settings = Open();
        settings.Watch();
        var changes = new List<SettingsChange>();
        settings.Changed += change =>
        {
            lock (changes)
            {
                changes.Add(change);
            }
        };
        var heard = Next(settings, "hotkeys.json");

        settings.Write("settings.json", "{ \"a\": 1 }");
        settings.Write("hotkeys.json", "{ \"save\": [] }");
        settings.RememberMap(@"C:\Maps\a");
        await heard.WaitAsync(Patience);
        await Task.Delay(500);

        lock (changes)
        {
            Assert.Equal(["hotkeys.json", "settings.json"], changes.Select(change => change.File).Order());
            Assert.Equal("{ \"a\": 1 }", changes.Single(change => change.File == "settings.json").Text);
        }
    }

    [Fact]
    public async Task A_save_that_another_program_holds_for_a_while_is_heard()
    {
        var path = Put("settings.json", "{}");
        var settings = Open();
        settings.Watch();
        var changes = new System.Collections.Concurrent.BlockingCollection<SettingsChange>();
        settings.Changed += changes.Add;

        Put("settings.json", "{ }");
        using (Hold(path))
        {
            Assert.True(changes.TryTake(out var held, Patience));
            Assert.Equal(new SettingsChange("settings.json", null, Unreadable: true), held);
            await Task.Delay(1500);
            Assert.Empty(changes);   // said once
        }

        Assert.True(changes.TryTake(out var heard, Patience));
        Assert.Equal(new SettingsChange("settings.json", "{ }"), heard);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_themes_folder_that_is_made_again_is_watched(bool moved)
    {
        Put("themes/one.json", "{}");
        var settings = Open();
        settings.Watch();
        var gone = Next(settings, "themes/one.json", null);
        var themes = Path.Combine(Folder, "themes");
        if (moved)
        {
            Directory.Move(themes, themes + " of before");
        }
        else
        {
            Directory.Delete(themes, true);
        }

        await gone.WaitAsync(Patience);
        var saved = Next(settings, "themes/two.json", "{}");

        Put("themes/two.json", "{}");

        await saved.WaitAsync(Patience);
        var again = Next(settings, "themes/two.json", "{ }");
        Put("themes/two.json", "{ }");
        await again.WaitAsync(Patience);
    }

    // Windows lets nobody move it while its themes are watched.
    [Theory]
    [InlineData("")]
    [InlineData(@"\")]
    [InlineData("/")]
    public async Task A_folder_that_is_made_again_is_watched(string behind)
    {
        Put("settings.json", "{}");
        Put("themes/one.json", "{}");
        var settings = Open(Folder + behind);
        settings.Watch();
        var gone = Next(settings, "settings.json", null);
        var oneGone = Next(settings, "themes/one.json", null);
        Directory.Delete(Folder, true);
        await gone.WaitAsync(Patience);
        await oneGone.WaitAsync(Patience);
        Assert.False(Directory.Exists(Folder));   // whoever takes it away may want to put another there
        var saved = Next(settings, "settings.json", "{ }");
        var theme = Next(settings, "themes/two.json", "{}");

        Put("settings.json", "{ }");
        Put("themes/two.json", "{}");

        await saved.WaitAsync(Patience);
        await theme.WaitAsync(Patience);
        var again = Next(settings, "settings.json", "{  }");
        Put("settings.json", "{  }");
        await again.WaitAsync(Patience);
    }

    // One that is told of slowly holds up the next, or the older text would be the last one heard.
    [Fact]
    public async Task What_is_saved_later_is_heard_later_and_nothing_after_the_end()
    {
        var settings = Open();
        settings.Watch();
        var heard = new System.Collections.Concurrent.ConcurrentQueue<string?>();
        using var first = new ManualResetEventSlim();
        using var go = new ManualResetEventSlim();
        settings.Changed += change =>
        {
            if (!first.IsSet)
            {
                first.Set();
                go.Wait(Patience);
            }

            heard.Enqueue(change.Text);
        };

        Put("settings.json", "1");
        Assert.True(first.Wait(Patience));
        Put("settings.json", "2");
        await Task.Delay(500);
        Assert.Empty(heard);
        var ends = Task.Run(async () =>
        {
            await Task.Delay(300);
            settings.Dispose();
            return heard.Count;
        });
        await Task.Delay(500);
        Assert.False(ends.IsCompleted);
        go.Set();

        var count = await ends.WaitAsync(Patience);
        await Task.Delay(500);
        Assert.Equal(count, heard.Count);
        Assert.Equal("1", heard.First());
    }

    [Theory]
    [InlineData("""{ "game.folder": "C:\\B" }""", @"C:\B")]
    [InlineData("""{ "appearance.theme": "nord" }""", null)]
    public async Task Another_game_folder_in_the_file_is_heard(string text, string? folder)
    {
        Put("settings.json", """{ "game.folder": "C:\\A" }""");
        var settings = Open();
        settings.Watch();
        var heard = NextGameFolder(settings);

        Put("settings.json", text);

        Assert.Equal(folder, await heard.WaitAsync(Patience));
        Assert.Equal(folder, settings.GameFolder);
    }

    [Fact]
    public async Task A_game_folder_that_could_not_be_read_at_the_start_is_heard_later()
    {
        var path = Put("settings.json", """{ "game.folder": "C:\\Chosen" }""");
        SettingsFolder settings;
        using (Hold(path))
        {
            settings = Open();
        }

        Assert.Null(settings.GameFolder);
        var heard = NextGameFolder(settings);

        settings.Watch();

        Assert.Equal(@"C:\Chosen", await heard.WaitAsync(Patience));
        Assert.Equal(@"C:\Chosen", settings.GameFolder);
    }

    [Theory]
    [InlineData("""{ "game.folder": "C:\\A", "appearance.theme": "nord" }""")]
    [InlineData("{ \"game.folder\": ")]   // a mistake; the page is told all the same, as it shows it
    public async Task The_game_folder_stays_when_the_file_does_not_say_another(string text)
    {
        Put("settings.json", """{ "game.folder": "C:\\A" }""");
        var settings = Open();
        settings.Watch();
        var moved = NextGameFolder(settings);
        var heard = Next(settings, "settings.json");

        Put("settings.json", text);

        Assert.Equal(text, (await heard.WaitAsync(Patience)).Text);
        await Task.Delay(300);
        Assert.False(moved.IsCompleted);
        Assert.Equal(@"C:\A", settings.GameFolder);
    }
}

/// <summary>A fact that makes a symbolic link: skipped where Windows does not let this user make one.</summary>
internal sealed class LinkFactAttribute : FactAttribute
{
    public LinkFactAttribute()
    {
        var link = Path.Combine(Path.GetTempPath(), $"MoonwellEditor.Tests.{Guid.NewGuid():N}");
        try
        {
            File.CreateSymbolicLink(link, link + ".target");
            File.Delete(link);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Skip = "This user may not make symbolic links; Windows' developer mode or an administrator's console allows it";
        }
    }
}
