using System.Diagnostics;
using System.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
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
        Assert.True(window.Page.Loaded);
    });

    [WindowFact]
    public Task The_page_is_covered_until_it_has_painted() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        Assert.True(Desk.IsCovered(window.Page));

        window.Page.ShowPage();

        Assert.False(Desk.IsCovered(window.Page));
    });

    [WindowFact]
    public Task A_page_that_never_says_it_has_is_shown_in_the_end() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);

        await Desk.Until(() => Task.FromResult(!Desk.IsCovered(window.Page)), "the page");
    });

    [WindowFact]
    public Task The_view_gives_the_page_its_colour_and_its_size() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, look: page =>
        {
            page.BackColor = Color.FromArgb(0xe1, 0xd2, 0xc3);
            page.ZoomTo(1.25);
        });
        var screen = window.DeviceDpi / 96.0;

        Assert.Equal("#e1d2c3", await PixelOf(window.Page));
        Assert.Equal(1.25 * screen, await PixelRatioOf(window.Page), 3);
        await Desk.Until(window.Page, "matchMedia('(prefers-color-scheme: light)').matches");

        window.Page.BackColor = Color.FromArgb(0x0a, 0x0b, 0x0c);
        window.Page.ZoomTo(0.8);
        await Desk.Until(async () => Math.Abs(0.8 * screen - await PixelRatioOf(window.Page)) < 0.001, "the size");
        Assert.Equal("#0a0b0c", await PixelOf(window.Page));
        await Desk.Until(window.Page, "matchMedia('(prefers-color-scheme: dark)').matches");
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

        // The time this page has to say that it has painted (3 s) is over while the next one is on its way.
        await Task.Delay(2700);
        using (var browser = Process.GetProcessById((int)window.Page.Browser!.BrowserProcessId))
        {
            browser.Kill();
        }

        // Meanwhile there is no page, and nothing breaks.
        window.Page.Post("lost");
        window.Page.ShowPage();
        window.Page.BackColor = Color.FromArgb(0xe1, 0xe1, 0xe1);
        window.Page.ZoomTo(1.25);
        await Desk.Until(window.Page, "typeof heard === 'object' && !window.before");
        Assert.True(Desk.IsCovered(window.Page));
        Assert.Equal("#e1e1e1", await PixelOf(window.Page));
        Assert.Equal(1.25 * window.DeviceDpi / 96, await PixelRatioOf(window.Page), 3);
        await Desk.Run(window.Page, "send('here')");
        await Desk.Until(() => Task.FromResult(window.Received.Contains("here")), "a text of the new page");
        Assert.Null(window.Failure);
        Assert.Single(window.Page.Controls.OfType<WebView2>());
    });

    [WindowFact]
    public Task A_page_that_is_not_there_is_named() => Desk.Test(async desk =>
    {
        using var page = new PageView(desk.Source with { Folder = desk.Source.Folder + "-none" }, _ => Task.FromResult<PageFile?>(null));

        var exception = await Assert.ThrowsAsync<FileNotFoundException>(page.Start);

        Assert.Contains("npm run build", exception.Message);
    });

    // The colour of the page's first point.
    private static async Task<string> PixelOf(PageView page)
    {
        using var picture = new MemoryStream();
        await page.Browser!.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, picture);
        using var bitmap = new Bitmap(picture);
        var color = bitmap.GetPixel(0, 0);
        return $"#{color.R:x2}{color.G:x2}{color.B:x2}";
    }

    private static async Task<double> PixelRatioOf(PageView page) =>
        double.Parse(await Desk.Run(page, "devicePixelRatio") ?? "0", System.Globalization.CultureInfo.InvariantCulture);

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

        public static async Task<Window> Open(
            Desk desk, Func<Uri, Task<PageFile?>>? find = null, Action<PageView>? look = null)
        {
            var window = Desk.Show(new Window(new PageView(desk.Source, find ?? (_ => Task.FromResult<PageFile?>(null)))));
            look?.Invoke(window.Page);
            await window.Page.Start();
            await Desk.Until(window.Page, "typeof heard === 'object' && document.readyState === 'complete'");
            return window;
        }
    }
}
