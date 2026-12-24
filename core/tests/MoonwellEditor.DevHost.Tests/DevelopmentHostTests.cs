using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace MoonwellEditor.DevHost.Tests;

public sealed class DevelopmentHostTests : IAsyncLifetime
{
    private const string Page = "http://localhost:5173";

    private static readonly CancellationTokenSource Late = new(TimeSpan.FromMinutes(1));

    private readonly TempMap _files = TempMap.Of("we-3.0");
    private EditorCore _core = null!;
    private DevelopmentHost _host = null!;

    public async Task InitializeAsync()
    {
        _core = new EditorCore(new EditorHost
        {
            SettingsFolder = Path.Combine(_files.Root, ".moonwell"),
            GameExport = Fixtures.PathOf("mini-export/war3.w3mod"),
        });
        _host = await DevelopmentHost.Start(_core, Page, 0);
        await _core.Start();
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        _core.Dispose();
        _files.Dispose();
    }

    [Fact]
    public async Task A_page_talks_to_the_core()
    {
        using var page = await Connect(Page);

        await Send(page, "map.open", new { path = _files.Map });
        Assert.Contains("\"event\":\"map.changed\"", await Next(page));
        Assert.Contains("\"ok\":true", await Next(page));

        // More than one frame's worth, both ways.
        var name = new { field = "unam", level = 0, value = new string('a', 100_000) };
        await Send(page, "objects.set", new { kind = "unit", id = "hfoo", values = new[] { name } });
        Assert.Contains("\"dirty\":true", await Next(page));
        Assert.Contains("\"ok\":true", await Next(page));
        Assert.True(_core.Dirty);
        await Send(page, "objects.object", new { kind = "unit", id = "hfoo" });
        Assert.Contains(new string('a', 100_000), await Next(page));
    }

    [Fact]
    public async Task What_the_core_tells_goes_to_every_page_and_a_reply_to_the_one_that_asked()
    {
        using var first = await Connect(Page);
        using var second = await Connect(Page);

        await Send(first, "map.open", new { path = _files.Map });
        Assert.Contains("map.changed", await Next(first));
        Assert.Contains("map.changed", await Next(second));
        Assert.Contains("\"ok\":true", await Next(first));

        // A page loaded again (the first closes) finds the map open.
        await first.CloseAsync(WebSocketCloseStatus.NormalClosure, null, Late.Token);
        await Send(second, "map.current");
        Assert.Contains(JsonEncodedText.Encode(_files.Map).ToString(), await Next(second));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://localhost:5174")]
    [InlineData("http://evil.example")]
    [InlineData("https://localhost:5173")]
    [InlineData("null")]
    public async Task Another_origin_gets_no_connection(string? origin)
    {
        var refused = await Assert.ThrowsAsync<WebSocketException>(() => Connect(origin));

        Assert.Contains("403", refused.Message);
    }

    [Fact]
    public async Task Files_are_for_the_page_only()
    {
        // The map's own picture: the small export has none.
        File.WriteAllBytes(Path.Combine(_files.Folder, "picture.tga"), Tga());
        using var page = await Connect(Page);
        await Send(page, "map.open", new { path = _files.Map });
        await Next(page);
        await Next(page);

        var icon = await Get("/assets/icon?path=picture.tga");
        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.Equal("image/png", icon.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Page, icon.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal(HttpStatusCode.NotFound, (await Get("/assets/icon?path=none.tga")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Get("/")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Get("/assets/icon?path=picture.tga", ("Sec-Fetch-Site", "same-site"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/assets/icon?path=picture.tga", ("Sec-Fetch-Site", "cross-site"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/assets/icon?path=picture.tga", ("Origin", "http://evil.example"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/assets/icon?path=picture.tga", ("Host", "evil.example"))).StatusCode);
    }

    [Fact]
    public void The_arguments()
    {
        Assert.Equal(new Options(), Options.Read([]));
        Assert.Equal(new Options { Sample = true, Port = 6000 }, Options.Read(["--sample", "--port", "6000"]));
        Assert.Equal(Path.GetFullPath("Arena"), Options.Read(["--map", "Arena"])!.Map);
        Assert.Equal(Path.GetFullPath("mine"), Options.Read(["--settings", "mine"])!.Settings);
        Assert.Equal("http://localhost:3000", Options.Read(["--page", "http://localhost:3000/index.html"])!.Page);
        Assert.Null(Options.Read(["--map"]));
        Assert.Null(Options.Read(["--port", "many"]));
        Assert.Null(Options.Read(["Arena", "x"]));
    }

    private async Task<HttpResponseMessage> Get(string path, (string Name, string Value)? header = null)
    {
        using var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Get, _host.Address + path);
        if (header is { } given)
        {
            request.Headers.TryAddWithoutValidation(given.Name, given.Value);
        }

        return await client.SendAsync(request, Late.Token);
    }

    private async Task<ClientWebSocket> Connect(string? origin)
    {
        var socket = new ClientWebSocket();
        if (origin != null)
        {
            socket.Options.SetRequestHeader("Origin", origin);
        }

        await socket.ConnectAsync(new Uri(_host.Address.Replace("http", "ws") + "/bridge"), Late.Token);
        return socket;
    }

    private static Task Send(ClientWebSocket page, string command, object? args = null) => page.SendAsync(
        JsonSerializer.SerializeToUtf8Bytes(new { id = 1, command, args = args ?? new { } }), WebSocketMessageType.Text, true, Late.Token);

    private static async Task<string> Next(ClientWebSocket page)
    {
        var text = new MemoryStream();
        var part = new byte[4096];
        WebSocketReceiveResult received;
        do
        {
            received = await page.ReceiveAsync(part, Late.Token);
            text.Write(part, 0, received.Count);
        }
        while (!received.EndOfMessage);

        return Encoding.UTF8.GetString(text.ToArray());
    }

    // A picture of one red pixel, uncompressed, 32 bits.
    private static byte[] Tga() => [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 32, 8, 0, 0, 255, 255];
}
