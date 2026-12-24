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
        using (new FileStream(Path.Combine(_folder.Path, "settings.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal("settingsFile", await Refused("write", new { file = "settings.json", text = "{ }" }));
        }

        // A name it may not write is the page's mistake.
        Assert.Equal("failed", await Refused("write", new { file = "state.json", text = "{ }" }));
        Assert.Equal("badRequest", await Refused("keep", new { key = "columns" }));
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
        var left = await Ask("forgetMap", new { path = Path.Combine(_root, "gone") });
        Assert.Equal([("Arena", true), ("Duel.w3x", true)], Maps(left));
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

    private async Task<JsonElement> Send(string command, object? args)
    {
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _runner.Receive(
            JsonSerializer.Serialize(new { id = 1, command = "settings." + command, args = args ?? new { } }), reply.SetResult);
        return JsonDocument.Parse(await reply.Task.WaitAsync(Soon)).RootElement;
    }
}
