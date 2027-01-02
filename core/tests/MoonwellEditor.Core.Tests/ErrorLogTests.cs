using System.Text.Json;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Core.Tests;

/// <summary>What is written down of what goes wrong, and what is not.</summary>
public sealed class ErrorLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "log", Guid.NewGuid().ToString("N"));
    private readonly ErrorLog _log;

    public ErrorLogTests() => _log = new ErrorLog(_folder, "Moonwell Editor 1.2.3");

    private string Written => Read(ErrorLog.FileName);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public void It_is_the_users_own_but_for_a_program_with_settings_of_its_own()
    {
        var users = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoonwellEditor", "log");

        Assert.Equal(@"D:\scratch\home\log", ErrorLog.UsersFolder(name => name == "MOONWELL_EDITOR_HOME" ? @"D:\scratch\home" : null));
        Assert.Equal(users, ErrorLog.UsersFolder(_ => null));
        Assert.Equal(users, ErrorLog.UsersFolder(_ => ""));
    }

    [Fact]
    public void A_fault_is_written_with_when_and_where_it_happened()
    {
        Assert.False(Directory.Exists(_folder));
        _log.Write("message map.save", Thrown("It broke."));

        var lines = Written.Split(Environment.NewLine);
        Assert.StartsWith("==== Moonwell Editor 1.2.3, .NET ", lines[0]);
        Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d [+-]\d\d:\d\d  message map\.save$", lines[2]);
        Assert.Equal("System.InvalidOperationException: It broke.", lines[3]);
        Assert.Contains($"{nameof(ErrorLogTests)}.{nameof(Thrown)}", lines[4]);

        // The program is named once in a run.
        _log.Write("message map.open", "Another");
        Assert.Equal(2, Written.Split("====").Length);
        Assert.Contains("message map.open", Written);
    }

    [Fact]
    public void One_that_comes_again_is_written_the_10th_time_and_the_100th()
    {
        for (var time = 0; time < 250; time++)
        {
            _log.Write("page, error", "The same");
        }

        Assert.Equal(3, Written.Split("The same").Length - 1);
        Assert.Contains("page, error (10 times by now)", Written);
        Assert.Contains("page, error (100 times by now)", Written);

        _log.Write("page, promise", "The same");
        Assert.Contains("page, promise", Written);
    }

    [Fact]
    public void One_run_writes_only_so_many()
    {
        for (var number = 1; number <= ErrorLog.MostInRun + 5; number++)
        {
            _log.Write("page", $"Fault {number}.");
        }

        Assert.Contains($"Fault {ErrorLog.MostInRun}.", Written);
        Assert.DoesNotContain($"Fault {ErrorLog.MostInRun + 1}.", Written);
        Assert.EndsWith("No more is written until the editor is started again.", Written.TrimEnd());
    }

    [Fact]
    public void A_long_file_is_kept_beside_a_new_one_and_a_long_fault_is_cut()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, ErrorLog.FileName), new string('a', (int)ErrorLog.LongestFile + 1));
        File.WriteAllText(Path.Combine(_folder, ErrorLog.OldName), "older");
        _log.Write("page", new string('b', ErrorLog.LongestText * 2));

        Assert.Equal(ErrorLog.LongestFile + 1, Read(ErrorLog.OldName).Length);
        Assert.InRange(Written.Length, ErrorLog.LongestText, ErrorLog.LongestText + 1000);
        Assert.Equal(2, Directory.GetFiles(_folder).Length);
    }

    [Fact]
    public void It_does_not_have_the_users_folder()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _log.Write("page", $@"No {home}\Maps\Arena.w3x and no {home.Replace('\\', '/').ToUpperInvariant()}/Maps");
        Assert.Contains(@"No %USERPROFILE%\Maps\Arena.w3x and no %USERPROFILE%/Maps", Written);
    }

    [Fact]
    public void It_waits_for_another_that_has_the_file_and_gives_up_without_a_word()
    {
        FileStream? held = null;
        var waits = 0;
        var letsGo = false;
        var log = new ErrorLog(_folder, "Moonwell Editor")
        {
            Wait = () =>
            {
                waits++;
                if (letsGo)
                {
                    held?.Dispose();
                }
            },
        };
        log.Write("page", "First");
        Assert.Equal(0, waits);

        held = new FileStream(Path.Combine(_folder, ErrorLog.FileName), FileMode.Open, FileAccess.Read, FileShare.None);
        log.Write("page", "Lost");
        Assert.Equal(ErrorLog.Tries, waits);

        letsGo = true;
        log.Write("page", "Second");
        Assert.Equal(ErrorLog.Tries + 1, waits);
        Assert.DoesNotContain("Lost", Written);
        Assert.Contains("Second", Written);
    }

    [Fact]
    public void It_waits_a_while_between_its_tries()
    {
        _log.Write("page", "First");
        using var held = new FileStream(Path.Combine(_folder, ErrorLog.FileName), FileMode.Open, FileAccess.Read, FileShare.None);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _log.Write("page", "Lost");

        // Each wait can take longer on a busy computer, and never less.
        Assert.True(clock.ElapsedMilliseconds > 50, $"{clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task Two_editors_write_to_one_file()
    {
        var logs = Enumerable.Range(0, 2).Select(_ => new ErrorLog(_folder, "Moonwell Editor")).ToList();
        await Task.WhenAll(logs.Select((log, which) => Task.Run(() =>
        {
            for (var number = 0; number < 20; number++)
            {
                log.Write("page", $"[{which} {number}]");
            }
        })));
        Assert.Equal(40, Written.Split("  page").Length - 1);
    }

    [Fact]
    public async Task The_core_writes_what_breaks_and_not_what_it_refuses()
    {
        using var page = new Page(Page.OfExport with { Log = _log });
        Assert.True((await page.Ask("window.about")).GetProperty("hasLog").GetBoolean());
        Assert.Equal("noMap", await page.Refused("map.save"));
        Assert.False(Directory.Exists(_folder));

        Assert.Equal("failed", await page.Refused("window.scale", new { percent = 33 }));
        Assert.Contains("message window.scale", Written);
        Assert.Contains("WindowSubject.SetScale", Written);

        page.Core.Receive("""{"command":"window.fault","args":{"where":"error","text":"TypeError: no\n    at x (index.js:1:2)"}}""", _ => { });
        await page.Core.Idle();
        Assert.Contains($"page, error{Environment.NewLine}TypeError: no{Environment.NewLine}    at x (index.js:1:2)", Written);
    }

    [Fact]
    public async Task The_core_writes_why_the_games_data_is_not_there()
    {
        using var page = new Page(Page.OfExport with { Log = _log, GameExport = Path.Combine(_folder, "nothing") });
        await page.Core.Start();
        Assert.Equal(JsonValueKind.String, (await page.Ask("gameData.state")).GetProperty("error").ValueKind);
        Assert.Contains("loading the game's data", Written);
        Assert.Contains("   at ", Written);
    }

    [Fact]
    public async Task The_page_opens_its_folder()
    {
        var opened = new List<string>();
        using (var page = new Page(Page.OfExport with { Log = _log, OpenPath = opened.Add }))
        {
            await page.Ask("window.showLog");
        }

        Assert.Equal([_folder], opened);
        Assert.True(Directory.Exists(_folder));

        using (var page = new Page(Page.OfExport with { Log = _log, OpenPath = _ => throw new IOException("No.") }))
        {
            Assert.Equal("noLog", await page.Refused("window.showLog"));
        }

        using var without = new Page(Page.OfExport with { OpenPath = opened.Add });
        Assert.False((await without.Ask("window.about")).GetProperty("hasLog").GetBoolean());
        await without.Ask("window.showLog");
        Assert.Single(opened);
    }

    private static InvalidOperationException Thrown(string message)
    {
        try
        {
            throw new InvalidOperationException(message);
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }

    // As a program that shows a file reads it.
    private string Read(string name)
    {
        using var file = new FileStream(Path.Combine(_folder, name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return new StreamReader(file).ReadToEnd();
    }
}
