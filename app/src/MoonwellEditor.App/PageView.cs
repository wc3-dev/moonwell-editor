using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.App;

/// <summary>
/// The page in its WebView2: where it is loaded from, what it may do, and the texts and files there and back. It knows
/// nothing of what they say. Its members are for the window's thread, except <see cref="Post"/>.
/// </summary>
internal sealed class PageView : Control
{
    /// <summary>The address the files of <see cref="PageSource.Folder"/> are at.</summary>
    public const string PageAddress = "https://app.moonwelleditor/";

    /// <summary>What the address of every file of the core starts with; the page knows it too (its <c>toApp</c>).</summary>
    public const string FilesAddress = "https://game.moonwelleditor/";

    // A page sends what is typed when it goes, so it is told that it does. (That its box loses the focus would not be enough:
    // a window that is not in front gives its page no blur.) The page's texts come in the order it sent them, so when this
    // one is here, what was typed is too.
    private const string TypedIsSent = "typed is sent";
    private const string SendTypedScript =
        $"dispatchEvent(new Event('beforeunload')); chrome.webview.postMessage('{TypedIsSent}');";

    // How long a page that does not answer is waited for.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    private readonly PageSource _source;
    private readonly Func<Uri, Task<PageFile?>> _find;
    private readonly PageOrigins _origins = new();
    private readonly string _address;
    private WebView2? _web;
    private bool _loaded;
    private TaskCompletionSource? _typedIsSent;

    /// <summary>Makes the view; it is empty before <see cref="Start"/>.</summary>
    /// <param name="source">Where the page is.</param>
    /// <param name="find">Finds a file of the core's by its address; null when there is none.</param>
    public PageView(PageSource source, Func<Uri, Task<PageFile?>> find)
    {
        _source = source;
        _find = find;
        _address = source.Server ?? PageAddress + "index.html";
        _origins.Add(_address);
    }

    /// <summary>Raised with each text the page sends.</summary>
    public event Action<string>? Received;

    /// <summary>Raised with the page's title when it changes.</summary>
    public event Action<string>? Titled;

    /// <summary>Raised when the page stopped and could not be loaded again.</summary>
    public event Action<Exception>? Failed;

    /// <summary>The WebView2 that shows the page, for the tests; null before <see cref="Start"/> and while it is made again.</summary>
    internal CoreWebView2? Browser => _web?.CoreWebView2;

    /// <summary>Loads the page.</summary>
    /// <exception cref="FileNotFoundException">The page is not there.</exception>
    /// <exception cref="WebView2RuntimeNotFoundException">The computer has no WebView2.</exception>
    public async Task Start()
    {
        if (_source.Server == null && !File.Exists(Path.Combine(_source.Folder, "index.html")))
        {
            throw new FileNotFoundException(Texts.NoPage(_source.Folder));
        }

        var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: _source.BrowserData);
        // It has the window's colour until the page paints.
        var web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor };
        Controls.Add(web);
        await web.EnsureCoreWebView2Async(environment);
        _web = web;
        SetUp(web.CoreWebView2, environment);
        web.CoreWebView2.Navigate(_address);
    }

    /// <summary>Sends the page a text, from any thread. The texts of one thread arrive in order.</summary>
    public void Post(string text)
    {
        try
        {
            BeginInvoke(() => Try(() => _web?.CoreWebView2.PostWebMessageAsString(text)));
        }
        catch (InvalidOperationException)
        {
            // The window is closed.
        }
    }

    /// <summary>
    /// Has the page send what is typed in a box and not sent yet. Ends once <see cref="Received"/> was raised for it, or the
    /// page has not answered for a while.
    /// </summary>
    public async Task SendTyped()
    {
        if (!_loaded)
        {
            return;
        }

        _typedIsSent = new TaskCompletionSource();
        Try(() => _ = _web?.ExecuteScriptAsync(SendTypedScript));
        await Task.WhenAny(_typedIsSent.Task, Task.Delay(Patience));
    }

    private void SetUp(CoreWebView2 core, CoreWebView2Environment environment)
    {
        // The page is never zoomed by a wheel, a key or a pinch: its scale will be a setting (mdlsvensson, 2026-10-27).
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsPinchZoomEnabled = false;
#if !DEBUG
        // It is no web page to reload or to go back from: that would drop what is typed.
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
#endif
        if (_source.Server == null)
        {
            core.SetVirtualHostNameToFolderMapping(
                new Uri(PageAddress).Host, _source.Folder, CoreWebView2HostResourceAccessKind.Allow);
        }

        // Only the window's own pages use the bridge, and the window never leaves them.
        core.WebMessageReceived += (_, e) =>
        {
            if (_origins.Contains(e.Source))
            {
                Receive(e.TryGetWebMessageAsString());
            }
        };
        core.NavigationStarting += (_, e) =>
        {
            e.Cancel = !_origins.Contains(e.Uri);
            _loaded &= e.Cancel;
        };
        core.NewWindowRequested += (_, e) => e.Handled = true;
        // One that was cancelled completes too, and leaves the page as it was.
        core.NavigationCompleted += (_, e) => _loaded |= e.IsSuccess;
        core.DocumentTitleChanged += (_, _) => Titled?.Invoke(core.DocumentTitle);
        core.AddWebResourceRequestedFilter(FilesAddress + "*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) => Serve(environment, e);
        core.ProcessFailed += (_, e) => LoadAgain(e.ProcessFailedKind);
    }

    private void Receive(string text)
    {
        if (text == TypedIsSent)
        {
            _typedIsSent?.TrySetResult();
        }
        else
        {
            Received?.Invoke(text);
        }
    }

    // Answers a request for a file of the core's, once the core has it.
    private async void Serve(CoreWebView2Environment environment, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        PageFile? file;
        try
        {
            file = await _find(new Uri(e.Request.Uri));
        }
        catch (Exception)
        {
            // One that cannot be read is as good as none.
            file = null;
        }

        Try(() =>
        {
            const string anyPage = "Access-Control-Allow-Origin: *";
            e.Response = file == null
                ? environment.CreateWebResourceResponse(null, 404, "Not Found", anyPage)
                : environment.CreateWebResourceResponse(
                    new MemoryStream(file.Bytes), 200, "OK", $"Content-Type: {file.Type}\r\nCache-Control: no-store\r\n{anyPage}");
            deferral.Complete();
        });
    }

    // The page's process ended or hangs. The page is loaded again and shows the open map, as the edits are in this process;
    // only what is being typed is lost. When the browser's own process ended, its WebView2 cannot be used again.
    private async void LoadAgain(CoreWebView2ProcessFailedKind kind)
    {
        try
        {
            switch (kind)
            {
                case CoreWebView2ProcessFailedKind.RenderProcessExited:
                case CoreWebView2ProcessFailedKind.RenderProcessUnresponsive:
                    _loaded = false;
                    _web?.CoreWebView2.Reload();
                    break;
                case CoreWebView2ProcessFailedKind.BrowserProcessExited:
                    _loaded = false;
                    var old = _web;
                    _web = null;
                    old?.Dispose();
                    await Start();
                    break;
            }
        }
        catch (Exception exception)
        {
            Failed?.Invoke(exception);
        }
    }

    // Uses the browser, whose process may have just ended: LoadAgain follows then.
    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
        }
    }
}
