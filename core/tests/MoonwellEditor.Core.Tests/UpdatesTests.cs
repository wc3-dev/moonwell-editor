using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MoonwellEditor.Core.Tests;

/// <summary>The notice of a newer version, with a server on this computer in the place of GitHub's.</summary>
public sealed class UpdatesTests : IDisposable
{
    private const string Releases = "https://github.com/wc3-dev/moonwell-editor/releases/tag/";

    private readonly FakeGitHub _gitHub = new();
    private readonly EditorHost _host;
    private readonly string _folder;

    public UpdatesTests()
    {
        _host = Page.OfExport with { Version = "0.5.0", LatestRelease = _gitHub.Address };
        _folder = _host.SettingsFolder;
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => _gitHub.Dispose();

    [Fact]
    public async Task A_newer_version_is_told_of_with_its_page_and_asked_for_once_a_day()
    {
        _gitHub.Answer = Release("v0.6.0");
        using var page = new Page(_host);

        Assert.Equal(JsonValueKind.Null, (await page.Ask("updates.look")).ValueKind);
        Assert.Equal(("0.6.0", Releases + "v0.6.0"), Told(await Found(page)));

        // The page is loaded again, or the editor starts again that day.
        Assert.Equal(("0.6.0", Releases + "v0.6.0"), Told(await page.Ask("updates.look")));
        using (var second = new EditorCoreOn(_host))
        {
            Assert.Equal("0.6.0", Told(await second.Look()).Version);
        }

        await Settled();
        Assert.Single(_gitHub.Requests);

        await At(asked: DateTimeOffset.UtcNow.AddHours(-23));
        await page.Ask("updates.look");
        await Settled();
        Assert.Single(_gitHub.Requests);

        // So it is when the clock was wrong.
        foreach (var asked in new[] { DateTimeOffset.UtcNow.AddHours(-25), DateTimeOffset.UtcNow.AddYears(1) })
        {
            var before = _gitHub.Requests.Count;
            await At(asked);
            await page.Ask("updates.look");
            await Requests(before + 1);
        }
    }

    [Fact]
    public async Task The_request_says_nothing_of_the_user_or_the_computer()
    {
        _gitHub.Answer = Release("v0.6.0", "Set-Cookie: who=user\r\n");
        using var page = new Page(_host);
        await page.Ask("updates.look");
        await Found(page);
        await At(asked: DateTimeOffset.UtcNow.AddDays(-2));
        await page.Ask("updates.look");
        await Requests(2);

        var lines = $"GET /latest HTTP/1.1\r\nHost: {_gitHub.Address.Authority}\r\nUser-Agent: MoonwellEditor\r\n\r\n";
        Assert.Equal([lines, lines], _gitHub.Requests);
        Assert.Equal("https://api.github.com/repos/wc3-dev/moonwell-editor/releases/latest", UpdatesSubject.OfGitHub.AbsoluteUri);
    }

    [Theory]
    [InlineData("v0.5.0")]
    [InlineData("v0.4.9")]
    [InlineData("v0.6.0-beta")]
    [InlineData("0.6.0")]
    [InlineData("v0.6.0/../../../../evil/page")]
    [InlineData("v0.6.0\n")]
    [InlineData("v99999999999.0.0")]
    [InlineData("v٠.٦.٠")]
    public async Task What_is_not_newer_or_no_version_is_not_told_of(string tag)
    {
        _gitHub.Answer = Release(tag);
        await HearsNothing();
    }

    /// <summary>An address in the answer is not looked at either.</summary>
    [Fact]
    public async Task The_page_is_the_editors_whatever_the_answer_says()
    {
        _gitHub.Answer = Answer("""{"tag_name":"v0.10.0","html_url":"https://evil.example/","url":"https://evil.example/"}""");
        using var page = new Page(_host);
        await page.Ask("updates.look");
        Assert.Equal(("0.10.0", Releases + "v0.10.0"), Told(await Found(page)));
    }

    [Fact]
    public async Task An_answer_that_is_none_is_no_word_to_the_user()
    {
        string[] answers =
        [
            "HTTP/1.1 403 rate limit exceeded\r\nContent-Length: 0\r\n\r\n", "HTTP/1.1 500 No\r\nContent-Length: 21\r\n\r\n{\"tag_name\":\"v0.6.0\"}",
            $"HTTP/1.1 302 Found\r\nLocation: {_gitHub.Address}\r\nContent-Length: 0\r\n\r\n", "nonsense\r\n\r\n", Answer(""), Answer("<html>"),
            Answer("[]"), Answer("{}"), Answer("{\"tag_name\":6}"), Answer("{\"tag_name\":\"v0.6.0\"" + new string(' ', 1 << 21) + "}"),
        ];
        foreach (var answer in answers)
        {
            _gitHub.Answer = answer;
            await HearsNothing();
            File.Delete(Path.Combine(_folder, "state.json"));
        }

        // Each was asked for once: no address that an answer names is gone to.
        Assert.Equal(answers.Length, _gitHub.Requests.Count);

        // A line that is cut without a word .NET tries again at once by itself.
        _gitHub.Answer = "";
        using var page = new EditorCoreOn(_host);
        await page.Look();
        await Until(() => _gitHub.Requests.Count > answers.Length);
        await Settled();
        Assert.Empty(page.Page.Heard("updates.found"));
    }

    [Fact]
    public async Task Offline_it_says_nothing_and_does_not_ask_again_that_day()
    {
        _gitHub.Dispose();
        using var log = new TempLog();
        using var page = new Page(_host with { Log = log.Log });
        await page.Ask("updates.look");
        await Until(() => State().Contains("asked"));
        await Settled();

        Assert.Empty(page.Heard("updates.found"));
        Assert.False(File.Exists(log.File));
        Assert.Equal(JsonValueKind.Null, (await page.Ask("updates.look")).ValueKind);
    }

    /// <summary>It is asked for beside everything else, and the answer to the page does not wait for it.</summary>
    [Fact]
    public async Task A_server_that_does_not_answer_holds_nothing_up()
    {
        _gitHub.Answer = null;
        var soon = TimeSpan.FromSeconds(5);
        using var page = new Page(_host);
        Assert.Equal(JsonValueKind.Null, (await page.Ask("updates.look").WaitAsync(soon)).ValueKind);
        await Requests(1);
        Assert.Equal(JsonValueKind.Null, (await page.Ask("updates.look").WaitAsync(soon)).ValueKind);
        await page.Core.Idle().WaitAsync(soon);
    }

    [Theory]
    [InlineData("""{ "editor.checkForUpdates": false }""")]
    [InlineData("""{ "editor.checkForUpdates": "no" }""")]
    [InlineData("""{ "editor.checkForUpdates": false, oops """)]
    public async Task Nothing_is_asked_or_told_once_the_user_said_no(string settings)
    {
        File.WriteAllText(Path.Combine(_folder, "settings.json"), settings);
        File.WriteAllText(Path.Combine(_folder, "state.json"), """{ "updates": { "latest": "0.6.0" } }""");
        using var page = new Page(_host);

        Assert.Equal(JsonValueKind.Null, (await page.Ask("updates.look")).ValueKind);
        await Settled();
        Assert.Empty(_gitHub.Requests);

        File.WriteAllText(Path.Combine(_folder, "settings.json"), "// nothing of it\n{ }");
        Assert.Equal("0.6.0", Told(await page.Ask("updates.look")).Version);
        await Requests(1);
    }

    [Fact]
    public async Task A_version_that_the_user_has_dismissed_is_not_told_of_again_but_a_newer_one_is()
    {
        _gitHub.Answer = Release("v0.6.0");
        using var page = new Page(_host);
        await page.Ask("updates.look");
        await Found(page);
        await page.Ask("updates.dismiss", new { version = "0.6.0" });
        Assert.Equal(JsonValueKind.Null, (await page.Ask("updates.look")).ValueKind);

        await At(asked: DateTimeOffset.UtcNow.AddDays(-2));
        await page.Ask("updates.look");
        await Requests(2);
        Assert.Empty(page.Heard("updates.found"));

        _gitHub.Answer = Release("v0.6.1");
        await At(asked: DateTimeOffset.UtcNow.AddDays(-2));
        await page.Ask("updates.look");
        Assert.Equal("0.6.1", Told(await Found(page)).Version);
    }

    /// <summary>A program that gives no address is a test or a tool.</summary>
    [Fact]
    public async Task A_program_that_does_not_ask_for_it_never_goes_online()
    {
        using var page = new Page(_host with { LatestRelease = null });
        Assert.Equal(JsonValueKind.Null, (await page.Ask("updates.look")).ValueKind);
        await Settled();
        Assert.False(File.Exists(Path.Combine(_folder, "state.json")));
    }

    private static (string? Version, string? Page) Told(JsonElement version) =>
        (version.GetProperty("version").GetString(), version.GetProperty("page").GetString());

    private static string Release(string tag, string headers = "") => Answer(JsonSerializer.Serialize(new { tag_name = tag, body = "What is new" }), headers);

    private static string Answer(string body, string headers = "") =>
        $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n{headers}Content-Length: {Encoding.UTF8.GetByteCount(body)}\r\n\r\n{body}";

    private static async Task<JsonElement> Found(Page page)
    {
        List<JsonElement> heard = [];
        await Until(() => (heard = page.Heard("updates.found")).Count > 0);
        return Assert.Single(heard);
    }

    private static async Task Until(Func<bool> isSo)
    {
        for (var end = DateTime.UtcNow.AddSeconds(20); !isSo();)
        {
            Assert.True(DateTime.UtcNow < end, "Waited in vain.");
            await Task.Delay(10);
        }
    }

    // Long enough for what should not come, and for an answer to be kept.
    private static Task Settled() => Task.Delay(300);

    private async Task Requests(int count)
    {
        await Until(() => _gitHub.Requests.Count == count);
        await Settled();
    }

    private async Task HearsNothing()
    {
        var before = _gitHub.Requests.Count;
        using var page = new EditorCoreOn(_host);
        await page.Look();
        await Requests(before + 1);
        Assert.Empty(page.Page.Heard("updates.found"));
        Assert.Null(await page.LookedAt());
    }

    private string State() => File.Exists(Path.Combine(_folder, "state.json")) ? File.ReadAllText(Path.Combine(_folder, "state.json")) : "";

    // When it was asked for last.
    private async Task At(DateTimeOffset asked)
    {
        using var page = new EditorCoreOn(_host);
        await page.Page.Ask("settings.keep", new { key = "updates", value = asked, within = new[] { "asked" } });
    }

    /// <summary>One more editor on the same folder, which stays when it ends.</summary>
    private sealed class EditorCoreOn(EditorHost host) : IDisposable
    {
        public Page Page { get; } = new(host);

        public Task<JsonElement> Look() => Page.Ask("updates.look");

        public async Task<JsonElement?> LookedAt() => await Look() is { ValueKind: not JsonValueKind.Null } newer ? newer : null;

        public void Dispose() => Page.Core.Dispose();
    }

    private sealed class TempLog : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", Guid.NewGuid().ToString("N"));

        public TempLog() => Log = new ErrorLog(_folder, "test");

        public ErrorLog Log { get; }

        public string File => Path.Combine(_folder, "errors.log");

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }
    }

    /// <summary>A server that writes down what it is asked, word for word, and answers it with one text.</summary>
    private sealed class FakeGitHub : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<string> _requests = [];

        public FakeGitHub()
        {
            _listener.Start();
            Address = new Uri($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/latest");
            _ = Serve();
        }

        public Uri Address { get; }

        /// <summary>All of the answer; empty for a line that is cut, null for no answer at all.</summary>
        public string? Answer { get; set; } = Release("v0.5.0");

        public IReadOnlyList<string> Requests
        {
            get
            {
                lock (_requests)
                {
                    return [.. _requests];
                }
            }
        }

        public void Dispose() => _listener.Dispose();

        private async Task Serve()
        {
            try
            {
                while (true)
                {
                    _ = Serve(await _listener.AcceptTcpClientAsync());
                }
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException or InvalidOperationException)
            {
                // The test is over.
            }
        }

        private async Task Serve(TcpClient client)
        {
            using var line = client;
            var stream = client.GetStream();
            var request = "";
            var buffer = new byte[4096];
            while (!request.EndsWith("\r\n\r\n", StringComparison.Ordinal) && await stream.ReadAsync(buffer) is > 0 and var read)
            {
                request += Encoding.UTF8.GetString(buffer, 0, read);
            }

            lock (_requests)
            {
                _requests.Add(request);
            }

            try
            {
                if (Answer is { } answer)
                {
                    await stream.WriteAsync(Encoding.UTF8.GetBytes(answer));
                }
                else
                {
                    _ = await stream.ReadAsync(buffer);
                }
            }
            catch (IOException)
            {
                // The editor wanted no more of it.
            }
        }
    }
}
