using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.App;

/// <summary>
/// The page in its WebView2: where it is loaded from, what it may do, and the texts and files there and back. It knows
/// nothing of what they say. Until the page has painted, only the view's own colour shows. Its members are for the window's
/// thread, except <see cref="Post"/>.
/// </summary>
internal sealed class PageView : Control
{
    /// <summary>The address the files of <see cref="PageSource.Folder"/> are at.</summary>
    public const string PageAddress = "https://app.moonwelleditor/";

    /// <summary>What the address of every file of the core starts with; the page knows it too (its <c>toApp</c>).</summary>
    public const string FilesAddress = "https://game.moonwelleditor/";

    // A page that does not say that it has painted is broken. It is shown all the same after this long, with what it says of it.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    // Lies over the WebView2 until the page has painted. Before that a WebView2 shows greys and whites of its own now and then,
    // whatever colour it is told.
    private readonly Panel _cover = new() { Dock = DockStyle.Fill };
    private readonly PageSource _source;
    private readonly Func<Uri, Task<PageFile?>> _find;
    private readonly PageOrigins _origins = new();
    private readonly string _address;
    private WebView2? _web;
    private double _zoom = 1;

    /// <summary>Makes the view; it is empty before <see cref="Start"/>.</summary>
    /// <param name="source">Where the page is.</param>
    /// <param name="find">Finds a file of the core's by its address; null when there is none.</param>
    public PageView(PageSource source, Func<Uri, Task<PageFile?>> find)
    {
        _source = source;
        _find = find;
        _address = source.Server ?? PageAddress + "index.html";
        _origins.Add(_address);
        Controls.Add(_cover);
    }

    /// <summary>Raised with each text the page sends.</summary>
    public event Action<string>? Received;

    /// <summary>Raised with the page's title when it changes.</summary>
    public event Action<string>? Titled;

    /// <summary>Raised when the page stopped and could not be loaded again.</summary>
    public event Action<Exception>? Failed;

    /// <summary>The version of the computer's WebView2; null when it has none.</summary>
    public static string? BrowserVersion
    {
        get
        {
            try
            {
                return CoreWebView2Environment.GetAvailableBrowserVersionString();
            }
            catch (WebView2RuntimeNotFoundException)
            {
                return null;
            }
        }
    }

    /// <summary>Whether there is a page that hears what it is sent.</summary>
    public bool Loaded { get; private set; }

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
        var web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor, ZoomFactor = _zoom };
        _cover.Visible = true;
        Controls.Add(web);
        _cover.BringToFront();
        await web.EnsureCoreWebView2Async(environment);
        _web = web;
        SetScheme();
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

    /// <summary>Shows the page, which has painted by now.</summary>
    public void ShowPage() => _cover.Visible = false;

    /// <summary>Shows the page in another size, 1 for its own.</summary>
    public void ZoomTo(double factor)
    {
        _zoom = factor;
        Try(() =>
        {
            if (_web != null)
            {
                _web.ZoomFactor = factor;
            }
        });
    }

    /// <inheritdoc/>
    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        Try(() =>
        {
            if (_web != null)
            {
                _web.DefaultBackgroundColor = BackColor;
                SetScheme();
            }
        });
    }

    // What the browser shows of its own, such as the menu of a text box, is dark when the page is.
    private void SetScheme() => _web!.CoreWebView2.Profile.PreferredColorScheme = BackColor.GetBrightness() < 0.5
        ? CoreWebView2PreferredColorScheme.Dark
        : CoreWebView2PreferredColorScheme.Light;

    private void SetUp(CoreWebView2 core, CoreWebView2Environment environment)
    {
        // The page draws the window's title bar (see BareWindow).
        core.Settings.IsNonClientRegionSupportEnabled = true;
        // The page is never zoomed by a wheel, a key or a pinch: its size is a setting (mdlsvensson, 2026-10-27).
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
                Received?.Invoke(e.TryGetWebMessageAsString());
            }
        };
        core.NavigationStarting += (_, e) =>
        {
            e.Cancel = !_origins.Contains(e.Uri);
            Loaded &= e.Cancel;
        };
        core.NewWindowRequested += (_, e) => e.Handled = true;
        var web = _web;
        core.NavigationCompleted += async (_, e) =>
        {
            // One that was cancelled completes too, and leaves the page as it was.
            Loaded |= e.IsSuccess;
            await Task.Delay(Patience);

            // The page may have ended since: the cover is over the next one then.
            if (web == _web)
            {
                ShowPage();
            }
        };
        core.DocumentTitleChanged += (_, _) => Titled?.Invoke(core.DocumentTitle);
        core.AddWebResourceRequestedFilter(FilesAddress + "*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) => Serve(environment, e);
        core.ProcessFailed += (_, e) => LoadAgain(e.ProcessFailedKind);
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
                    Loaded = false;
                    _web?.CoreWebView2.Reload();
                    break;
                case CoreWebView2ProcessFailedKind.BrowserProcessExited:
                    Loaded = false;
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
