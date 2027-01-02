using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using MoonwellEditor.Terminal;

namespace MoonwellEditor.App.Tests;

/// <summary>A real <c>cmd.exe</c> in a real pseudo console, as the terminal runs it.</summary>
public sealed class ConsoleProcessTests : IDisposable
{
    private static readonly string Cmd = $"\"{Environment.GetEnvironmentVariable("ComSpec")}\"";
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(20);

    private readonly string _folder =
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "app", Guid.NewGuid().ToString("N"));

    private readonly List<IConsole> _started = [];
    private readonly StringBuilder _printed = new();

    public ConsoleProcessTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        foreach (var console in _started)
        {
            console.End();
            console.Dispose();
        }

        // What ran in a shell holds the folder for a moment after that was ended.
        for (var left = 100; Directory.Exists(_folder); left--)
        {
            try
            {
                Directory.Delete(_folder, true);
            }
            catch (IOException) when (left > 0)
            {
                Thread.Sleep(50);
            }
        }
    }

    [Fact]
    public async Task It_starts_in_the_folder_given()
    {
        var (console, _) = Start(columns: 200);

        Type(console, "cd\r");

        await Printed(Path.GetFileName(_folder));
    }

    [Fact]
    public async Task What_is_typed_runs_and_what_that_prints_comes_back()
    {
        var (console, _) = Start();

        Type(console, "chcp 65001 >nul & echo Rosé^ Pine\r");

        await Printed("Rosé Pine");
    }

    [Fact]
    public async Task It_ends_with_its_exit_code_and_then_prints_no_more()
    {
        var (console, output) = Start();

        Type(console, "exit 3\r");

        Assert.Equal(3, await Task.Run(console.WaitForExit).WaitAsync(Soon));
        await output.WaitAsync(Soon);
    }

    [Fact]
    public async Task A_new_size_reaches_it()
    {
        var (console, _) = Start();

        console.Resize(133, 40);
        Type(console, "mode con\r");

        await Printed("133");
    }

    [Fact]
    public async Task Ctrl_C_stops_what_runs_in_it_even_where_this_program_ignores_it()
    {
        // As one does that was started in a process group of its own. What it starts then ignores it too.
        SetConsoleCtrlHandler(0, true);
        var (console, _) = Start();

        Type(console, "ping -t 127.0.0.1\r");
        await Printed("TTL=");
        Type(console, "\u0003");

        await Printed("Control-C");
    }

    [Fact]
    public async Task What_runs_in_it_ends_with_it()
    {
        var (console, _) = Start();
        Type(console, $"{Cmd} /k echo in^side\r");
        await Printed("inside");
        Type(console, "echo sett^led\r"); // see ConsoleProcess.End
        await Printed("settled");
        Assert.Throws<IOException>(MoveTheFolder);

        console.End();

        // A program holds the folder it runs in.
        await Until(() =>
        {
            try
            {
                MoveTheFolder();
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }, "the end of both shells");

        void MoveTheFolder()
        {
            Directory.Move(_folder, _folder + "-moved");
            Directory.Move(_folder + "-moved", _folder);
        }
    }

    [Fact]
    public async Task One_that_has_only_just_started_ends_too()
    {
        var (console, output) = Start();

        console.End();

        await Task.Run(console.WaitForExit).WaitAsync(Soon);
        await output.WaitAsync(Soon);

        // The page can ask for a new size, or for the end, a moment too late.
        console.Resize(80, 20);
        console.Dispose();
        console.Resize(80, 20);
        console.End();
    }

    [Fact]
    public void A_program_or_a_folder_that_is_not_there_is_refused()
    {
        var gone = Path.Combine(_folder, "gone");

        Assert.Throws<Win32Exception>(() => ConsoleProcess.Start($"\"{gone}.exe\"", _folder, 120, 30));
        Assert.Throws<Win32Exception>(() => ConsoleProcess.Start(Cmd, gone, 120, 30));
    }

    // Starts cmd.exe, and reads what it prints until that ends.
    private (IConsole Console, Task Output) Start(int columns = 120)
    {
        var console = ConsoleProcess.Start(Cmd, _folder, columns, 30);
        _started.Add(console);
        return (console, Task.Run(() =>
        {
            using var output = new StreamReader(console.Output, Encoding.UTF8);
            var part = new char[4096];
            while (output.Read(part) is > 0 and var length)
            {
                lock (_printed)
                {
                    _printed.Append(part, 0, length);
                }
            }
        }));
    }

    private static void Type(IConsole console, string text)
    {
        console.Input.Write(Encoding.UTF8.GetBytes(text));
        console.Input.Flush();
    }

    private Task Printed(string text) => Until(() =>
    {
        lock (_printed)
        {
            return _printed.ToString().Contains(text);
        }
    }, text);

    private static Task Until(Func<bool> test, string what) => Desk.Until(() => Task.FromResult(test()), what);

    [DllImport("kernel32.dll")]
    private static extern bool SetConsoleCtrlHandler(nint handler, bool add);
}
