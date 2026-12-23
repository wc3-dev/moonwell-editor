using System.Diagnostics;
using System.Text;
using Microsoft.Web.WebView2.Core;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.App.Tests;

/// <summary>The page in a real WebView2, without the core.</summary>
public sealed class PageViewTests
{
    [WindowFact]
    public Task Texts_go_there_and_back_in_order() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);

        await Desk.Run(window.Page, "send('one'); send('two')");
        await Task.Run(() =>
        {
            window.Page.Post("three");
            window.Page.Post("four");
        });

        await Desk.Until(window.Page, "heard.join() === 'three,four'");
        Assert.Equal(["one", "two"], window.Received);
    });

    [WindowFact]
    public Task The_page_names_the_window() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);

        await Desk.Run(window.Page, "document.title = 'Arena'");

        await Desk.Until(() => Task.FromResult(window.Titles.LastOrDefault() == "Arena"), "the title");
        Assert.Contains("A page", window.Titles);
    });

    [WindowFact]
    public Task The_core_s_files_are_at_an_address_of_their_own() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, address => address.PathAndQuery switch
        {
            "/assets/icon?path=A%20b.blp" => Task.FromResult<PageFile?>(new PageFile("image/png", Encoding.UTF8.GetBytes("a picture"))),
            "/assets/broken" => throw new IOException("It cannot be read."),
            _ => Task.FromResult<PageFile?>(null),
        });

        await Desk.Run(window.Page, """
            window.got = [];
            for (const path of ["assets/icon?path=A%20b.blp", "assets/none", "assets/broken"]) {
              fetch("https://game.moonwelleditor/" + path)
                .then(async (file) => got.push([path, file.status, file.headers.get("Content-Type"), await file.text()].join()));
            }
            """);

        await Desk.Until(window.Page, "got.length === 3");
        await Desk.Until(window.Page, """
            got.sort().join(" ") === "assets/broken,404,, assets/icon?path=A%20b.blp,200,image/png,a picture assets/none,404,,"
            """);
    });

    [WindowFact]
    public Task The_window_never_leaves_its_page() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        var stayed = new TaskCompletionSource<CoreWebView2WebErrorStatus>();
        window.Page.Browser!.NavigationCompleted += (_, e) => stayed.TrySetResult(e.WebErrorStatus);

        Assert.Equal("true", await Desk.Run(window.Page, "window.open('https://example.com/') === null"));
        await Desk.Run(window.Page, "location.href = 'https://example.com/'");

        Assert.Equal(CoreWebView2WebErrorStatus.OperationCanceled, await stayed.Task.WaitAsync(TimeSpan.FromSeconds(20)));
        Assert.Equal("\"https://app.moonwelleditor/index.html\"", await Desk.Run(window.Page, "location.href"));
        await Desk.Run(window.Page, "typed = 'still here'");
        await window.Page.SendTyped();
        Assert.Equal(["still here"], window.Received);
    });

    [WindowFact]
    public Task What_is_typed_is_there_once_the_page_was_asked_for_it() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "typed = 'half a word'");

        await window.Page.SendTyped();

        Assert.Equal(["half a word"], window.Received);
    });

    [WindowFact]
    public Task A_page_that_hangs_is_not_waited_for_long() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "setTimeout(() => { for (;;); })");
        var clock = Stopwatch.StartNew();

        await window.Page.SendTyped();

        Assert.InRange(clock.Elapsed.TotalSeconds, 2, 10);
    });

    [WindowFact]
    public Task A_page_whose_process_ended_is_loaded_again() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "window.before = true");

        _ = window.Page.Browser!.CallDevToolsProtocolMethodAsync("Page.crash", "{}");

        await Desk.Until(window.Page, "typeof heard === 'object' && !window.before");
        window.Page.Post("again");
        await Desk.Until(window.Page, "heard.join() === 'again'");
        Assert.Null(window.Failure);
    });

    [WindowFact]
    public Task So_is_one_whose_browser_ended() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "window.before = true");

        using (var browser = Process.GetProcessById((int)window.Page.Browser!.BrowserProcessId))
        {
            browser.Kill();
        }

        // Meanwhile there is no page, and nothing breaks.
        window.Page.Post("lost");
        await window.Page.SendTyped();
        await Desk.Until(window.Page, "typeof heard === 'object' && !window.before");
        await Desk.Run(window.Page, "send('here')");
        await Desk.Until(() => Task.FromResult(window.Received.Contains("here")), "a text of the new page");
        Assert.Null(window.Failure);
        Assert.Single(window.Page.Controls);
    });

    [WindowFact]
    public Task A_page_that_is_not_there_is_named() => Desk.Test(async desk =>
    {
        using var page = new PageView(desk.Source with { Folder = desk.Source.Folder + "-none" }, _ => Task.FromResult<PageFile?>(null));

        var exception = await Assert.ThrowsAsync<FileNotFoundException>(page.Start);

        Assert.Contains("npm run build", exception.Message);
    });

    /// <summary>A window with only a page, and what came from it.</summary>
    private sealed class Window : Form
    {
        private Window(PageView page)
        {
            Page = page;
            page.Dock = DockStyle.Fill;
            page.Received += Received.Add;
            page.Titled += Titles.Add;
            page.Failed += exception => Failure = exception;
            Controls.Add(page);
        }

        public PageView Page { get; }

        public List<string> Received { get; } = [];

        public List<string> Titles { get; } = [];

        public Exception? Failure { get; private set; }

        protected override bool ShowWithoutActivation => true;

        public static async Task<Window> Open(Desk desk, Func<Uri, Task<PageFile?>>? find = null)
        {
            var window = Desk.Show(new Window(new PageView(desk.Source, find ?? (_ => Task.FromResult<PageFile?>(null)))));
            await window.Page.Start();
            await Desk.Until(window.Page, "typeof heard === 'object' && document.readyState === 'complete'");
            return window;
        }
    }
}
