using System.Collections.Concurrent;
using System.Text.Json;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Core.Tests;

/// <summary>A core with the small export's data, or an install's, and what a page would send it and hear from it.</summary>
internal sealed class Page : IDisposable
{
    private readonly ConcurrentQueue<string> _told = new();
    private readonly string _settings;
    private int _id;

    public Page(EditorHost? host = null)
    {
        host ??= OfExport;
        _settings = host.SettingsFolder;
        Core = new EditorCore(host);
        Core.Told += _told.Enqueue;
    }

    /// <summary>
    /// A host with the data of the small export in the fixtures and a settings folder of its own, which goes with the page.
    /// </summary>
    public static EditorHost OfExport => new()
    {
        SettingsFolder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "settings", Guid.NewGuid().ToString("N")),
        CacheFolder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata"),
        GameExport = Fixtures.PathOf("mini-export/war3.w3mod"),
    };

    /// <summary>A host with the install on this computer, for an <see cref="InstallFactAttribute"/>.</summary>
    public static EditorHost OfInstall => OfExport with { GameExport = null };

    public EditorCore Core { get; }

    /// <summary>What a command answers.</summary>
    public async Task<JsonElement> Ask(string command, object? args = null)
    {
        var reply = await Send(command, args);
        return reply.GetProperty("ok").GetBoolean()
            ? reply.GetProperty("result")
            : throw new InvalidOperationException(reply.GetRawText());
    }

    /// <summary>The placed things of the open map as they look in Classic: what each has that others can have too, and its number.</summary>
    public async Task<IReadOnlyList<(JsonElement Look, int Number)>> Things()
    {
        var table = await Ask("terrain.things", new { mode = "sd" });
        var looks = table.GetProperty("looks");
        return [.. table.GetProperty("look").EnumerateArray().Zip(
            table.GetProperty("number").EnumerateArray(), (look, number) => (looks[look.GetInt32()], number.GetInt32()))];
    }

    /// <summary>The code a command is refused with, which is one that its subject lists.</summary>
    public async Task<string> Refused(string command, object? args = null)
    {
        var code = (await Send(command, args)).GetProperty("error").GetProperty("code").GetString()!;
        var subject = Core.Subjects.Single(each => each.Name == command.Split('.')[0]);
        Assert.Contains(code, subject.Errors.Append(typeof(MessageError)).SelectMany(Enum.GetNames).Select(JsonNamingPolicy.CamelCase.ConvertName));
        return code;
    }

    /// <summary>The payloads of an event heard since it was last asked for, in order.</summary>
    public List<JsonElement> Heard(string name)
    {
        var heard = new List<JsonElement>();
        while (_told.TryDequeue(out var text))
        {
            var message = JsonDocument.Parse(text).RootElement;
            if (message.GetProperty("event").GetString() == name)
            {
                heard.Add(message.GetProperty("payload"));
            }
        }

        return heard;
    }

    public void Dispose()
    {
        Core.Dispose();
        if (Directory.Exists(_settings))
        {
            Directory.Delete(_settings, true);
        }
    }

    private async Task<JsonElement> Send(string command, object? args)
    {
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var id = ++_id;
        Core.Receive(JsonSerializer.Serialize(new { id, command, args = args ?? new { } }), reply.SetResult);
        var answer = JsonDocument.Parse(await reply.Task.WaitAsync(TimeSpan.FromSeconds(60))).RootElement;
        Assert.Equal(id, answer.GetProperty("id").GetInt32());
        return answer;
    }
}

/// <summary>Dialogs that answer with what they are given.</summary>
internal sealed class Answers(string? folder, MapPlace? newMap = null) : IDialogs
{
    public string? AskFolder(string text) => folder;

    public string? AskArchive(string text) => null;

    public MapPlace? AskNewMap(string text, MapPlace? like = null, string extension = ".w3x") => newMap;

    public string? AskFile(string text, IReadOnlyList<string> extensions) => null;

    public IReadOnlyList<string>? AskFiles(string text, IReadOnlyList<string>? extensions) => null;

    public string? AskNewFile(string text, string name, IReadOnlyList<string> extensions) => null;
}
