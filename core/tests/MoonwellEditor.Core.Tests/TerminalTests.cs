using MoonwellEditor.Terminal;

namespace MoonwellEditor.Core.Tests;

/// <summary>What the core gives the terminal's shells: where the map is, and an end.</summary>
public sealed class TerminalTests
{
    [Fact]
    public async Task A_shell_starts_where_the_open_map_is_and_ends_with_the_core()
    {
        using var files = TempMap.Of("we-3.0");
        var shells = new List<Shell>();
        var page = new Page(Page.OfExport with { Console = Start });
        try
        {
            // With no map, and before the game's data is there.
            await page.Ask("terminal.start", new { shell = "cmd", columns = 80, rows = 20 });
            await page.Core.Start();
            await page.Ask("map.open", new { path = files.Map });
            await page.Ask("terminal.start", new { shell = "cmd", columns = 80, rows = 20 });
            Assert.False(page.Core.Subjects.Single(subject => subject.Name == "terminal").TouchesMap);
        }
        finally
        {
            page.Dispose();
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.Equal([home, files.Map], shells.Select(shell => shell.Folder));
        Assert.All(shells, shell => Assert.True(shell.Ended));

        IConsole Start(string commandLine, string folder, int columns, int rows)
        {
            shells.Add(new Shell(folder));
            return shells[^1];
        }
    }

    // A console whose shell says nothing.
    private sealed class Shell(string folder) : IConsole
    {
        private readonly TaskCompletionSource<int> _ended = new();

        public string Folder => folder;

        public bool Ended => _ended.Task.IsCompleted;

        public Stream Input => Stream.Null;

        public Stream Output => Stream.Null;

        public void Resize(int columns, int rows)
        {
        }

        public int WaitForExit() => _ended.Task.Result;

        public void End() => _ended.TrySetResult(1);

        public void Dispose()
        {
        }
    }
}
