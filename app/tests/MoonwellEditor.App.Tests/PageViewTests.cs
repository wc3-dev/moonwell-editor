using System.Diagnostics;
using System.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.App.Tests;

/// <summary>The page in a real WebView2, without the core.</summary>
public sealed class PageViewTests
{
    // How many seconds the next page may take after the browser was killed. While the computer is busy, Windows needs up to 40 s to
    // end its process, and WebView2 says so only then (measured 2026-12-27).
    private const int BrowserEnds = 90;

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

    // More than goes over at once, and a file of no whole number of words before another.
    [WindowFact]
    public Task Many_files_come_together_in_memory_that_the_page_shares() => Desk.Test(async desk =>
    {
        var large = new byte[30 << 20];
        large[^1] = 7;
        using var window = await Window.Open(desk, address => address.PathAndQuery switch
        {
            "/assets/file?path=A%20b.blp" => Task.FromResult<PageFile?>(new PageFile("", "one"u8.ToArray())),
            "/assets/file?path=two" => Task.Run(() => (PageFile?)new PageFile("", "two!"u8.ToArray())),
            "/assets/large" => Task.FromResult<PageFile?>(new PageFile("", large)),
            "/assets/broken" => throw new IOException("It cannot be read."),
            _ => Task.FromResult<PageFile?>(null),
        });

        await Desk.Run(window.Page, """
            window.got = [];
            chrome.webview.addEventListener("sharedbufferreceived", (event) => {
              const buffer = event.getBuffer();
              for (const [number, at, length] of event.additionalData) {
                const bytes = length < 0 ? null : new Uint8Array(buffer, at, length);
                got.push([number, at % 16, bytes && (length > 99 ? length + ":" + bytes.at(-1) : new TextDecoder().decode(bytes))].join());
              }
              chrome.webview.releaseBuffer(buffer);
            });
            chrome.webview.postMessage({ files: [[1, "/assets/file?path=A%20b.blp"], [2, "/assets/none"], [3, "/assets/large"]] });
            chrome.webview.postMessage({ files: [[4, "/assets/broken"], [5, "/assets/file?path=two"]] });
            """);

        await Desk.Until(window.Page, "got.length === 5");
        Assert.Equal("\"1,0,one 2,0, 3,0,31457280:7 4,0, 5,0,two!\"", await Desk.Run(window.Page, "got.sort().join(' ')"));
        Assert.Empty(window.Received);
    });

    [WindowFact]
    public Task Files_for_a_page_that_ended_go_nowhere() => Desk.Test(async desk =>
    {
        var late = new TaskCompletionSource<PageFile?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var asked = new TaskCompletionSource();
        using var window = await Window.Open(desk, _ =>
        {
            asked.TrySetResult();
            return late.Task;
        });
        await Desk.Run(window.Page, "window.before = true; chrome.webview.postMessage({ files: [[1, '/assets/file']] })");
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(20));
        using (var browser = Process.GetProcessById((int)window.Page.Browser!.BrowserProcessId))
        {
            browser.Kill();
            await browser.WaitForExitAsync();
        }

        late.SetResult(new PageFile("", [1, 2, 3]));

        await window.Loaded(BrowserEnds);
        await Desk.Run(window.Page, "send('here')");
        await Desk.Until(() => Task.FromResult(window.Received.Contains("here")), "a text of the new page");
        Assert.Null(window.Failure);
    });

    // As when Windows is short of memory for a moment.
    [WindowFact]
    public Task Files_that_could_not_go_over_are_tried_again_until_the_page_is_gone() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        var browser = window.Page.Browser!;
        var (fails, tried) = (true, 0);
        var late = new TaskCompletionSource<PageFile?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var files = new SharedFiles(
            browser,
            size =>
            {
                tried++;
                return fails ? throw new System.Runtime.InteropServices.COMException() : browser.Environment.CreateSharedBuffer(size);
            },
            address => address == "late" ? late.Task : Task.FromResult<PageFile?>(new PageFile("", [1, 2, 3])));
        await Desk.Run(window.Page, """
            window.got = [];
            chrome.webview.addEventListener("sharedbufferreceived", (event) => got.push(...event.additionalData.map(([number]) => number)));
            """);

        files.Ask("""{ "files": [[1, "one"]] }""");
        await Desk.Until(() => Task.FromResult(tried == 1), "a try");
        fails = false;
        await Desk.Until(window.Page, "got.join() === '1'");

        files.Ask("""{ "files": [[2, "two"]] }""");
        await Desk.Until(window.Page, "got.join() === '1,2'");
        files.Ask("""{ "files": [[3, "late"]] }""");
        files.Stop();
        late.SetResult(new PageFile("", [1]));
        await Task.Delay(300);
        Assert.Equal(3, tried);
    });

    // As when Windows is short of memory for longer, which .NET has an exception of its own for.
    [WindowFact]
    public Task Files_are_tried_for_as_long_as_the_page_is_there() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        var browser = window.Page.Browser!;
        var tried = 0;
        var files = new SharedFiles(
            browser,
            size => ++tried <= 50 ? throw new OutOfMemoryException() : browser.Environment.CreateSharedBuffer(size),
            _ => Task.FromResult<PageFile?>(new PageFile("", [1, 2, 3])),
            pause: 1);
        await Desk.Run(window.Page, """
            window.got = [];
            chrome.webview.addEventListener("sharedbufferreceived", (event) => got.push(...event.additionalData.map(([number]) => number)));
            """);

        files.Ask("""{ "files": [[1, "one"]] }""");

        await Desk.Until(window.Page, "got.join() === '1'");
        files.Stop();
    });

    [WindowFact]
    public Task Only_the_page_that_was_begun_last_comes() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "window.before = true");
        for (var wait = 0; wait < 5; wait++)
        {
            window.Page.LoadAgain();
            await Task.Delay(wait * 40);
        }

        window.Page.LoadAgain();
        await window.Loaded();
        await Task.Delay(500);

        Assert.Null(window.Failure);
        Assert.Single(window.Page.Controls.OfType<WebView2>());
        window.Page.BackColor = Color.FromArgb(0xe1, 0xe1, 0xe1);
        Assert.True(window.Page.Loaded);
    });

    [WindowFact]
    public Task A_page_on_its_way_when_the_window_closes_comes_no_more() => Desk.Test(async desk =>
    {
        foreach (var wait in new[] { 0, 60, 200 })
        {
            using var page = new PageView(desk.Source, _ => Task.FromResult<PageFile?>(null));
            using var form = new Form { Opacity = 0 };
            form.Controls.Add(page);
            Desk.Show(form);
            var start = page.Start();
            await Task.Delay(wait);

            form.Dispose();

            await start.WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Empty(page.Controls.OfType<WebView2>());
        }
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
        Assert.Equal("\"https://app.moonwelleditor.localhost/index.html\"", await Desk.Run(window.Page, "location.href"));
        Assert.True(window.Page.Loaded);
    });

    [WindowFact]
    public Task A_link_to_a_page_on_the_web_is_told_of_when_the_user_clicked_it() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        var linked = new List<string>();
        window.Page.Linked += linked.Add;
        await Desk.Run(window.Page, """
            window.clicks = 0;
            window.address = "https://example.com/none";
            document.addEventListener("click", () => { clicks++; window.open(address, "_blank", "noopener"); });
            """);

        var clicks = 0;
        foreach (var address in new[] { "https://example.com/a b?c=\"d\"", "file:///C:/Windows/notepad.exe", "ms-settings:", "http://example.com" })
        {
            await Desk.Run(window.Page, $"address = {System.Text.Json.JsonSerializer.Serialize(address)}");
            await window.Press();
            await Desk.Until(window.Page, $"clicks === {++clicks}");
        }

        await Desk.Until(() => Task.FromResult(linked.Count >= 2), "the links");

        // By itself, once no click is a few seconds old. The script that the test runs counts as one too.
        await Desk.Run(window.Page, """
            window.alone = false;
            setInterval(() => {
              if (alone || navigator.userActivation.isActive) return;
              alone = true;
              window.open("https://example.com/unasked");
            }, 50);
            """);
        await Task.Delay(6500);
        Assert.Equal("true", await Desk.Run(window.Page, "alone"));
        await Task.Delay(200);
        Assert.Equal(["https://example.com/a%20b?c=%22d%22", "http://example.com/"], linked);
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
    public Task The_page_has_the_keyboard_when_the_window_is_in_front() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);

        Assert.IsType<WebView2>(window.ActiveControl);
    });

    [WindowFact]
    public Task A_page_whose_process_ended_is_loaded_again() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        window.Page.ShowPage();
        await Desk.Run(window.Page, "window.before = true");
        var covered = false;
        window.Page.Browser!.ProcessFailed += (_, _) => covered = Desk.IsCovered(window.Page);

        window.Crash();

        await window.Loaded();
        Assert.True(covered); // or the browser's own page about it would show
        window.Page.Post("again");
        await Desk.Until(window.Page, "heard.join() === 'again'");
        Assert.Null(window.Failure);
        Assert.IsType<WebView2>(window.ActiveControl);
    });

    [WindowFact]
    public Task One_that_ends_each_time_is_not_loaded_without_end() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        for (var end = 1; end < 3; end++)
        {
            await Desk.Run(window.Page, "window.before = true");
            window.Crash();
            await window.Loaded();
        }

        Assert.Null(window.Failure);
        window.Crash();
        await Desk.Until(() => Task.FromResult(window.Failure != null), "the end of it");
        Assert.Contains("three times", window.Failure);
        Assert.False(window.Page.Loaded);
        Assert.True(Desk.IsCovered(window.Page));
        Assert.Empty(window.Page.Controls.OfType<WebView2>());

        // The user may still have it loaded, and then it counts anew.
        window.Page.LoadAgain();
        await window.Loaded();
        await Desk.Run(window.Page, "window.before = true");
        window.Crash();
        await window.Loaded();
    });

    [WindowFact]
    public Task One_that_hangs_is_loaded_again_in_another_browser() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "window.before = true; setTimeout(() => { for (;;); })");
        window.Page.OnProcessFailed(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive);
        window.Page.OnProcessFailed(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive);
        await Task.Delay(300);
        var answers = Assert.Single(window.Hangs);
        Assert.False(answers.IsCompleted);

        window.Page.LoadAgain();

        Assert.True(answers.IsCompleted);
        await window.Loaded();
        Assert.Single(window.Page.Controls.OfType<WebView2>());
    });

    [WindowFact]
    public Task One_that_is_only_busy_answers_in_the_end_and_stays() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "window.before = true; setTimeout(() => { const from = Date.now(); while (Date.now() - from < 1000); })");
        window.Page.OnProcessFailed(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive);
        Assert.False(window.Hangs[0].IsCompleted);

        await window.Hangs[0].WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal("true", await Desk.Run(window.Page, "window.before"));
        Assert.True(window.Page.Loaded);

        // It may hang again, and that is another time.
        window.Page.OnProcessFailed(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive);
        Assert.Equal(2, window.Hangs.Count);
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
        await window.Loaded(BrowserEnds);
        Assert.True(Desk.IsCovered(window.Page));
        Assert.Equal("#e1e1e1", await PixelOf(window.Page));
        Assert.Equal(1.25 * window.DeviceDpi / 96, await PixelRatioOf(window.Page), 3);
        await Desk.Run(window.Page, "send('here')");
        await Desk.Until(() => Task.FromResult(window.Received.Contains("here")), "a text of the new page");
        Assert.Null(window.Failure);
        Assert.Single(window.Page.Controls.OfType<WebView2>());
    });

    // Without its own say in it, the browser gives the card back only the first time. After the third time it gives up whatever it is
    // told on a computer without a card, as GitHub's are.
    [WindowFact]
    public Task The_page_gets_the_graphics_card_back_the_second_time_its_process_ended_too() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        var draws = await Desk.Run(window.Page, """
            (() => {
              const canvas = document.body.appendChild(document.createElement("canvas"));
              window.back = 0;
              window.gl = canvas.getContext("webgl2");
              canvas.addEventListener("webglcontextlost", (event) => event.preventDefault());
              canvas.addEventListener("webglcontextrestored", () => back++);
              return gl !== null;
            })()
            """);
        if (draws != "true")
        {
            // A computer that draws nothing in 3D.
            return;
        }

        for (var times = 1; times <= 2; times++)
        {
            await window.Page.Browser!.CallDevToolsProtocolMethodAsync("Browser.crashGpuProcess", "{}");
            await Desk.Until(window.Page, $"back === {times} && !gl.isContextLost()");
        }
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
            page.Failed += problem => Failure = problem;
            page.Hangs += Hangs.Add;
            Controls.Add(page);
        }

        public PageView Page { get; }

        public List<string> Received { get; } = [];

        public List<string> Titles { get; } = [];

        public List<Task> Hangs { get; } = [];

        public string? Failure { get; private set; }

        protected override bool ShowWithoutActivation => true;

        public static async Task<Window> Open(
            Desk desk, Func<Uri, Task<PageFile?>>? find = null, Action<PageView>? look = null)
        {
            var window = Desk.Show(new Window(new PageView(desk.Source, find ?? (_ => Task.FromResult<PageFile?>(null)))));
            look?.Invoke(window.Page);
            await window.Page.Start();
            await window.Loaded();
            return window;
        }

        /// <summary>Waits for the page; another one than the page that had <c>window.before</c> set.</summary>
        public Task Loaded(int seconds = 20)
        {
            const string there = "typeof heard === 'object' && !window.before && document.readyState === 'complete'";
            return Desk.Until(async () => await Desk.Run(Page, there) == "true", there, seconds);
        }

        /// <summary>Clicks on the page as the user does, which a script cannot.</summary>
        public async Task Press()
        {
            foreach (var type in new[] { "mousePressed", "mouseReleased" })
            {
                await Page.Browser!.CallDevToolsProtocolMethodAsync(
                    "Input.dispatchMouseEvent",
                    $$"""{ "type": "{{type}}", "x": 20, "y": 20, "button": "left", "clickCount": 1 }""");
            }
        }

        /// <summary>Ends the page's process.</summary>
        public void Crash() => _ = Page.Browser!.CallDevToolsProtocolMethodAsync("Page.crash", "{}");
    }
}
