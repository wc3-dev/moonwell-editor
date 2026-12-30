using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Settings.Tests;

/// <summary>What a page can ask of the settings, by its messages.</summary>
public sealed class SettingsSubjectTests : IDisposable
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(20);

    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "settings", Guid.NewGuid().ToString("N"));

    private readonly SettingsFolder _folder;
    private readonly MessageRunner _runner;
    private readonly List<string> _shown = [];
    private Exception? _cannotOpen;

    public SettingsSubjectTests()
    {
        _folder = new SettingsFolder(Path.Combine(_root, ".moonwell"));
        _runner = new MessageRunner([new SettingsSubject(_folder, path =>
        {
            if (_cannotOpen != null)
            {
                throw _cannotOpen;
            }

            _shown.Add(path);
        })]);
    }

    public void Dispose()
    {
        _runner.Dispose();
        _folder.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    [Fact]
    public async Task What_is_written_and_kept_is_in_the_files()
    {
        await Ask("write", new { file = "settings.json", text = "{ \"editor.confirm\": false }" });
        await Ask("keep", new { key = "columns", value = new { unit = new[] { "uhpm" } } });
        await Ask("keep", new { key = "nothing", value = (string?)null });

        var files = await Ask("files");

        Assert.Equal(_folder.Path, files.GetProperty("folder").GetString());
        Assert.Equal("{ \"editor.confirm\": false }", files.GetProperty("settings").GetString());
        Assert.Equal(JsonValueKind.Null, files.GetProperty("hotkeys").ValueKind);
        var state = JsonDocument.Parse(files.GetProperty("state").GetString()!).RootElement;
        Assert.Equal("uhpm", state.GetProperty("columns").GetProperty("unit")[0].GetString());
        Assert.Equal(JsonValueKind.Null, state.GetProperty("nothing").ValueKind);
    }

    [Fact]
    public async Task A_file_that_cannot_be_written_is_refused_with_why()
    {
        _folder.Write("settings.json", "{}");
        using (Hold("settings.json"))
        {
            Assert.Equal("settingsFile", await Refused("write", new { file = "settings.json", text = "{ }" }));
        }

        // A name it may not write is the page's mistake.
        Assert.Equal("failed", await Refused("write", new { file = "state.json", text = "{ }" }));
        Assert.Equal("badRequest", await Refused("keep", new { key = "columns" }));
    }

    [Fact]
    public async Task A_change_of_a_text_that_the_file_has_no_more_is_answered_with_what_it_has()
    {
        object Args(string text, string? from) => new { file = "settings.json", text, from = new { text = from } };
        Assert.Equal(JsonValueKind.Null, (await Ask("write", Args("{}", null))).ValueKind);
        Assert.Equal(JsonValueKind.Null, (await Ask("write", Args("{ }", "{}"))).ValueKind);

        Assert.Equal("{ }", (await Ask("write", Args("{ \"a\": 1 }", "{}"))).GetProperty("text").GetString());

        Assert.Equal("{ }", (await Ask("files")).GetProperty("settings").GetString());
        using (Hold("settings.json"))
        {
            Assert.Equal("settingsFile", await Refused("write", Args("{}", "{ }")));
        }
    }

    [Fact]
    public async Task A_place_opens_in_the_computers_program_for_it()
    {
        await Ask("show");
        await Ask("show", new { place = "themes" });
        await Ask("show", new { place = "settings.json" });

        var themes = Path.Combine(_folder.Path, "themes");
        Assert.Equal([_folder.Path, themes, Path.Combine(_folder.Path, "settings.json")], _shown);
        Assert.True(Directory.Exists(themes));

        _cannotOpen = new Win32Exception(1155);
        Assert.Equal("settingsFile", await Refused("show", new { place = "settings.json" }));
    }

    [Fact]
    public async Task The_recent_maps_say_which_are_still_there()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Arena"));
        File.WriteAllText(Path.Combine(_root, "Duel.w3x"), "");
        foreach (var map in new[] { "Gone", "Duel.w3x", "Arena" })
        {
            _folder.RememberMap(Path.Combine(_root, map));
        }

        Assert.Equal([("Arena", true), ("Duel.w3x", true), ("Gone", false)], Maps(await Ask("recentMaps")));
        await Ask("forgetMap", new { path = Path.Combine(_root, "gone") });
        Assert.Equal([("Arena", true), ("Duel.w3x", true)], Maps(await Ask("recentMaps")));
    }

    [Fact]
    public async Task A_recent_map_on_a_server_that_does_not_answer_holds_up_nothing()
    {
        using var answers = new ManualResetEventSlim();
        var looks = 0;
        using var folder = new SettingsFolder(_folder.Path, path =>
        {
            if (path.StartsWith(@"\\", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref looks);
                answers.Wait(Soon);
            }

            return path.EndsWith(".w3x", StringComparison.Ordinal) ? FileAttributes.Normal : FileAttributes.Directory;
        });
        using var runner = new MessageRunner([new SettingsSubject(folder, _ => { })]);
        _folder.Write("settings.json", "{ \"editor.reopenLastMap\": true }");
        foreach (var map in new[] { @"C:\Maps\Arena", @"\\nas\maps\Duel.w3x" })
        {
            folder.RememberMap(map);
        }

        var recent = Send(runner, "recentMaps", null);
        await Send(runner, "keep", new { key = "columns", value = 1 });
        await runner.Idle();
        Assert.False(recent.IsCompleted);

        // It counts as gone meanwhile, and is not looked for twice.
        Assert.Equal([("Duel.w3x", false), ("Arena", true)], Maps((await recent).GetProperty("result")));
        Assert.Null(folder.LastMap);
        Assert.Equal(1, looks);

        answers.Set();
        Assert.Equal(@"\\nas\maps\Duel.w3x", folder.LastMap);
        var maps = (await Send(runner, "recentMaps", null)).GetProperty("result");
        Assert.Equal([("Duel.w3x", true), ("Arena", true)], Maps(maps));
        Assert.Equal([true, false], maps.EnumerateArray().Select(map => map.GetProperty("archive").GetBoolean()));
    }

    [Fact]
    public async Task What_is_kept_within_a_value_leaves_the_rest_as_the_file_has_it()
    {
        await Ask("keep", new { key = "areas", value = new { objects = new { sizes = new { contents = 300 } } } });
        await Ask("keepInList", new { key = "favourites", within = new[] { "unit" }, add = "udef" });
        await Ask("keepInList", new { key = "colours", add = "#111111" });
        await Ask("keepInList", new { key = "colours", add = "#222222" });

        // Another editor on the folder.
        using var folder = new SettingsFolder(_folder.Path);
        using var runner = new MessageRunner([new SettingsSubject(folder, _ => { })]);
        await Send(runner, "keep", new { key = "areas", within = new[] { "objects", "sizes", "shelf" }, value = 200 });
        await Send(runner, "keep", new { key = "areas", within = new[] { "terrain", "folded" }, value = new[] { "shelf" } });
        await Send(runner, "keepInList", new { key = "favourites", within = new[] { "unit" }, add = "uhpm" });
        await Send(runner, "keepInList", new { key = "favourites", within = new[] { "item" }, add = "igol" });
        await Send(runner, "keepInList", new { key = "colours", remove = "#111111", add = "#333333" });

        await Ask("keepInList", new { key = "favourites", within = new[] { "unit" }, remove = "udef" });
        await Ask("keepInList", new { key = "favourites", within = new[] { "unit" }, add = "uhpm" });
        await Ask("keepInList", new { key = "favourites", within = new[] { "unit" }, remove = "none" });
        var state = JsonDocument.Parse((await Ask("files")).GetProperty("state").GetString()!).RootElement;
        Assert.Equal(
            [
                """{"objects":{"sizes":{"contents":300,"shelf":200}},"terrain":{"folded":["shelf"]}}""",
                """{"unit":["uhpm"],"item":["igol"]}""",
                """["#333333","#222222"]""",
            ],
            state.EnumerateObject().Select(each => JsonSerializer.Serialize(each.Value)));
    }

    [Fact]
    public async Task What_cannot_be_read_at_the_start_is_told_once_it_can_be()
    {
        _folder.Write("settings.json", "{}");
        await Ask("keep", new { key = "columns", value = 1 });
        var told = new BlockingCollection<JsonElement>();
        _runner.Told += text => told.Add(JsonDocument.Parse(text).RootElement.GetProperty("payload"));
        _folder.Watch();
        using (Hold("settings.json"))
        using (Hold("state.json"))
        {
            var files = await Ask("files");
            Assert.Equal(["settings.json", "state.json"], files.GetProperty("unreadable").EnumerateArray().Select(file => file.GetString()));
        }

        var changes = new List<JsonElement>();
        while (changes.Count < 2 && told.TryTake(out var change, Soon))
        {
            changes.Add(change);
        }

        Assert.Equal(["settings.json", "state.json"], changes.Select(change => change.GetProperty("file").GetString()).Order());
        Assert.All(changes, change => Assert.False(change.GetProperty("unreadable").GetBoolean()));
        Assert.All(changes, change => Assert.StartsWith("{", change.GetProperty("text").GetString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_change_on_disk_is_told()
    {
        var told = new ConcurrentQueue<string>();
        using var heard = new SemaphoreSlim(0);
        _runner.Told += text =>
        {
            told.Enqueue(text);
            heard.Release();
        };
        _folder.Watch();

        _folder.Write("hotkeys.json", "{ \"save\": [] }");

        Assert.True(await heard.WaitAsync(Soon));
        Assert.True(told.TryDequeue(out var text));
        var message = JsonDocument.Parse(text).RootElement;
        Assert.Equal("settings.changed", message.GetProperty("event").GetString());
        Assert.Equal("hotkeys.json", message.GetProperty("payload").GetProperty("file").GetString());
        Assert.Equal("{ \"save\": [] }", message.GetProperty("payload").GetProperty("text").GetString());
    }

    private FileStream Hold(string file) =>
        new(Path.Combine(_folder.Path, file), FileMode.Open, FileAccess.Read, FileShare.None);

    private static List<(string? Name, bool Found)> Maps(JsonElement maps) =>
        [.. maps.EnumerateArray().Select(map =>
            (Path.GetFileName(map.GetProperty("path").GetString()), map.GetProperty("found").GetBoolean()))];

    private async Task<JsonElement> Ask(string command, object? args = null)
    {
        var reply = await Send(command, args);
        Assert.True(reply.GetProperty("ok").GetBoolean(), reply.GetRawText());
        return reply.GetProperty("result");
    }

    private async Task<string?> Refused(string command, object args) =>
        (await Send(command, args)).GetProperty("error").GetProperty("code").GetString();

    private Task<JsonElement> Send(string command, object? args) => Send(_runner, command, args);

    private static async Task<JsonElement> Send(MessageRunner runner, string command, object? args)
    {
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        runner.Receive(
            JsonSerializer.Serialize(new { id = 1, command = "settings." + command, args = args ?? new { } }), reply.SetResult);
        return JsonDocument.Parse(await reply.Task.WaitAsync(Soon)).RootElement;
    }
}
