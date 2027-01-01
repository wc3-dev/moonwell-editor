using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Terminal.Tests;

/// <summary>What a page can ask of the shells, by its messages, with a console in which the test is the shell.</summary>
public sealed class TerminalSubjectTests : IDisposable
{
    private const string Home = @"C:\Users\Someone";
    private static readonly Shell Pwsh = new("pwsh", "PowerShell 7", @"""C:\pwsh.exe"" -NoLogo");
    private static readonly Shell Cmd = new("cmd", "Command Prompt", @"""C:\cmd.exe""");

    private readonly TerminalSubject _subject;
    private readonly MessageRunner _runner;
    private readonly List<FakeConsole> _consoles = [];
    private readonly ConcurrentQueue<string> _told = new();
    private IReadOnlyList<Shell> _shells = [Pwsh, Cmd];
    private Exception? _cannotStart;
    private int _id;

    public TerminalSubjectTests()
    {
        _subject = new TerminalSubject(Start, () => _shells, () => Home);
        _runner = new MessageRunner([_subject]);
        _runner.Told += _told.Enqueue;

        IConsole Start(string commandLine, string folder, int columns, int rows)
        {
            if (_cannotStart != null)
            {
                throw _cannotStart;
            }

            _consoles.Add(new FakeConsole(commandLine, folder, columns, rows));
            return _consoles[^1];
        }
    }

    public void Dispose()
    {
        _runner.Dispose();
        _subject.Dispose();
    }

    [Fact]
    public async Task The_shells_found_are_listed()
    {
        var shells = (await Ask("shells")).EnumerateArray().Select(shell => (Text(shell, "id"), Text(shell, "name")));

        Assert.Equal([("pwsh", "PowerShell 7"), ("cmd", "Command Prompt")], shells);
    }

    [Fact]
    public async Task A_shell_starts_takes_what_is_typed_and_closes()
    {
        var started = await Ask("start", new { shell = "cmd", columns = 120, rows = 30 });
        var id = started.GetProperty("id").GetInt32();
        Assert.Equal(("cmd", "Command Prompt"), (Text(started, "shell"), Text(started, "name")));
        Assert.Equal(Environment.OSVersion.Version.Build, started.GetProperty("windowsBuild").GetInt32());
        var console = Assert.Single(_consoles);
        Assert.Equal((@"""C:\cmd.exe""", Home, 120, 30), console.Started);

        Tell("write", new { id, text = "dir" });
        Tell("resize", new { id, columns = 100, rows = 20 });
        Tell("write", new { id, text = "é\r" });
        await Until(() => console.Heard.Count == 3);
        Assert.Equal(["dir", "100 x 20", "é\r"], console.Heard);

        Tell("close", new { id });
        Assert.Equal((id, 1), await Exited());
        Assert.True(console.Disposed);
    }

    [Fact]
    public async Task What_it_prints_reaches_the_page_whole_and_before_its_end()
    {
        var id = await Start();
        var letters = "Rosé"u8.ToArray();

        // The é is cut in two.
        _consoles[0].Print(letters[..^1]);
        await Until(() => Printed(id) == "Ros");
        _consoles[0].Print(letters[^1]);
        _consoles[0].Print(" Pine");
        _consoles[0].Exit(3);

        Assert.Equal((id, 3), await Exited());
        Assert.Equal("Rosé Pine", Printed(id));
        Assert.EndsWith("exit", Names().Last());
    }

    [Fact]
    public async Task The_page_hears_of_its_end_also_when_something_stays_in_the_console()
    {
        var id = await Start();
        _consoles[0].StaysOpen = true;
        _consoles[0].Print("bye");
        _consoles[0].Exit(0);

        Assert.Equal((id, 0), await Exited());
        Assert.Equal("bye", Printed(id));
    }

    [Fact]
    public async Task Shells_run_side_by_side_with_ids_of_their_own()
    {
        var first = await Start();
        var second = await Start("cmd");
        Assert.NotEqual(first, second);

        Tell("write", new { id = second, text = "two" });
        Tell("close", new { id = first });

        Assert.Equal((first, 1), await Exited());
        await Until(() => _consoles[1].Heard is ["two"]);
        Assert.False(_consoles[1].Ended);
    }

    [Fact]
    public async Task A_text_that_a_shell_does_not_take_holds_up_no_other_and_not_its_own_end()
    {
        var busy = await Start();
        var other = await Start("cmd");
        _consoles[0].Reads.Reset();

        Tell("write", new { id = busy, text = "long" });
        Tell("write", new { id = other, text = "two" });
        await Until(() => _consoles[1].Heard is ["two"]);

        Tell("close", new { id = busy });
        Assert.Equal((busy, 1), await Exited());
        Assert.Empty(_consoles[0].Heard);
        _consoles[0].Reads.Set();
    }

    [Fact]
    public async Task A_shell_that_is_gone_hears_nothing_more()
    {
        var id = await Start();
        _consoles[0].Exit(0);
        await Exited();

        Tell("write", new { id, text = "too late" });
        Tell("resize", new { id, columns = 80, rows = 20 });
        Tell("close", new { id });
        Tell("write", new { id = 12345, text = "nobody" });
        await _runner.Idle();

        Assert.Empty(_consoles[0].Heard);
    }

    [Fact]
    public async Task A_shell_no_longer_there_gives_way_to_the_first_one()
    {
        var started = await Ask("start", new { shell = "gone", columns = 120, rows = 30 });

        Assert.Equal("pwsh", Text(started, "shell"));
        Assert.StartsWith(@"""C:\pwsh.exe""", _consoles[0].Started.CommandLine);
    }

    [Fact]
    public async Task Without_a_shell_none_starts()
    {
        _shells = [];

        var refused = await Refused("start", new { shell = "", columns = 80, rows = 20 });
        Assert.Equal(("noShell", "No shell was found on this computer."), refused);
        Assert.Empty((await Ask("shells")).EnumerateArray());
    }

    [Fact]
    public async Task One_that_cannot_start_says_why()
    {
        _cannotStart = new Win32Exception(5);

        var (code, why) = await Refused("start", new { shell = "cmd", columns = 80, rows = 20 });

        Assert.Equal(("shellFailed", _cannotStart.Message), (code, why));
    }

    [Fact]
    public async Task A_program_without_consoles_has_no_shells()
    {
        using var subject = new TerminalSubject(null, () => null);
        using var runner = new MessageRunner([subject]);

        Assert.Empty((await Ask("shells", runner: runner)).EnumerateArray());
        var (code, why) = await Refused("start", new { shell = "cmd", columns = 80, rows = 20 }, runner);
        Assert.Equal(("noShell", "The terminal is only in the editor's window."), (code, why));
    }

    [Fact]
    public async Task A_page_that_starts_ends_the_shells_of_the_one_before()
    {
        await Start();
        await Start();

        await Ask("closeAll");
        await Until(() => Names().Count(name => name == "terminal.exit") == 2);

        await Start();
        Assert.Equal([true, true, false], _consoles.Select(console => console.Ended));
    }

    [Fact]
    public async Task None_outlives_the_core()
    {
        await Start();
        await Start();

        _subject.Dispose();
        Assert.All(_consoles, console => Assert.True(console.Ended));

        // Nor does one start that was still in the line.
        Assert.Equal("failed", (await Refused("start", new { shell = "cmd", columns = 80, rows = 20 })).Code);
        Assert.Equal(2, _consoles.Count);
    }

    [Theory]
    [InlineData(@"D:\Maps\Arena", false, @"D:\Maps\Arena")]
    [InlineData(@"D:\Maps\Arena.w3x", true, @"D:\Maps")]
    [InlineData(@"D:\Gone\Arena", false, Home)]
    [InlineData(@"D:\Gone\Arena.w3x", true, Home)]
    [InlineData(null, false, Home)]
    public void A_shell_starts_where_the_map_is_else_at_home(string? map, bool archive, string folder) =>
        Assert.Equal(folder, TerminalSubject.FolderOf(map, archive, path => !path.StartsWith(@"D:\Gone"), Home));

    private async Task<int> Start(string shell = "pwsh") =>
        (await Ask("start", new { shell, columns = 120, rows = 30 })).GetProperty("id").GetInt32();

    private async Task<JsonElement> Ask(string command, object? args = null, MessageRunner? runner = null)
    {
        var reply = await Send(command, args, runner);
        return reply.GetProperty("ok").GetBoolean()
            ? reply.GetProperty("result")
            : throw new InvalidOperationException(reply.GetRawText());
    }

    private async Task<(string Code, string Message)> Refused(string command, object args, MessageRunner? runner = null)
    {
        var error = (await Send(command, args, runner)).GetProperty("error");
        return (Text(error, "code"), Text(error, "message"));
    }

    private async Task<JsonElement> Send(string command, object? args, MessageRunner? runner)
    {
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        (runner ?? _runner).Receive(Message(command, args), reply.SetResult);
        return JsonDocument.Parse(await reply.Task.WaitAsync(TimeSpan.FromSeconds(20))).RootElement;
    }

    private void Tell(string command, object args) =>
        _runner.Receive(Message(command, args), answer => throw new InvalidOperationException($"It was answered: {answer}"));

    private string Message(string command, object? args) =>
        JsonSerializer.Serialize(new { id = ++_id, command = $"terminal.{command}", args = args ?? new { } });

    // The id and the code of the shell that ended first.
    private async Task<(int Id, int Code)> Exited()
    {
        await Until(() => Names().Contains("terminal.exit"));
        var exit = Told().First(message => Text(message, "event") == "terminal.exit").GetProperty("payload");
        return (exit.GetProperty("id").GetInt32(), exit.GetProperty("code").GetInt32());
    }

    private string Printed(int id) => string.Concat(Told()
        .Where(message => Text(message, "event") == "terminal.output")
        .Select(message => message.GetProperty("payload"))
        .Where(output => output.GetProperty("id").GetInt32() == id)
        .Select(output => Text(output, "text")));

    private List<JsonElement> Told() => [.. _told.Select(text => JsonDocument.Parse(text).RootElement)];

    private IEnumerable<string> Names() => Told().Select(message => Text(message, "event"));

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString()!;

    private static async Task Until(Func<bool> done)
    {
        for (var waited = 0; waited < 15000; waited += 10)
        {
            if (done())
            {
                return;
            }

            await Task.Delay(10);
        }

        Assert.Fail("It did not happen in time.");
    }
}
