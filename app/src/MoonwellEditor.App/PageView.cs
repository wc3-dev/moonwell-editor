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
    /// <summary>
    /// The address the files of <see cref="PageSource.Folder"/> are at. A browser never looks for one in <c>localhost</c> on the network.
    /// Any other it does look for first, which can take it two seconds, though the page comes from the folder all the same.
    /// </summary>
    public const string PageAddress = "https://app.moonwelleditor.localhost/";

    /// <summary>What the address of every file of the core starts with; the page knows it too (its <c>toApp</c>).</summary>
    public const string FilesAddress = "https://game.moonwelleditor/";

    // A page whose process ends this often within this long, in milliseconds, would only end again.
    private const int MostEnds = 3;
    private const long EndsWithin = 60_000;

    // The browser gives a page no graphics card any more once that was lost twice, as it cannot know which page is to blame. This
    // one is the only page, and draws in Classic when the other graphics are too much for the card.
    private const string BrowserArguments = "--disable-domain-blocking-for-3d-apis";

    // The first that lets the page draw the title bar (IsNonClientRegionSupportEnabled). All else that the window and the page ask of a
    // browser is older.
    private const string LeastVersion = "123.0.2420.47";

    // A page that does not say that it has painted is broken. It is shown all the same after this long, with what it says of it.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    // Lies over the WebView2 until the page has painted. Before that a WebView2 shows greys and whites of its own now and then,
    // whatever colour it is told.
    private readonly Panel _cover = new() { Dock = DockStyle.Fill };
    private readonly PageSource _source;
    private readonly Func<Uri, Task<PageFile?>> _find;
    private readonly PageOrigins _origins = new();
    private readonly string _address;
    private readonly string? _version;
    private readonly List<long> _ends = [];
    private WebView2? _web;
    private SharedFiles? _files;
    private TaskCompletionSource? _hanging;

    // Counts the pages begun. One that is still on its way when it goes up is not wanted any more.
    private int _begun;
    private double _zoom = 1;

    /// <summary>Makes the view; it is empty before <see cref="Start"/>.</summary>
    /// <param name="source">Where the page is.</param>
    /// <param name="find">Finds a file of the core's by its address; null when there is none.</param>
    /// <param name="version">The version of the computer's WebView2 (<see cref="BrowserVersion"/>); null when it is not known.</param>
    public PageView(PageSource source, Func<Uri, Task<PageFile?>> find, string? version = null)
    {
        _source = source;
        _find = find;
        _version = version;
        _address = source.Server ?? PageAddress + "index.html";
        _origins.Add(_address);
        Controls.Add(_cover);
    }

    /// <summary>Raised with each text the page sends.</summary>
    public event Action<string>? Received;

    /// <summary>Raised with the page's title when it changes.</summary>
    public event Action<string>? Titled;

    /// <summary>Raised with the address of a page on the web, <c>http</c> or <c>https</c>, when the user clicked a link to it.</summary>
    public event Action<string>? Linked;

    /// <summary>
    /// Raised when the page has not answered the user for some time: it hangs, or is only busy. The task ends once it answers
    /// again, or is gone.
    /// </summary>
    public event Action<Task>? Hangs;

    /// <summary>Raised when the page stopped and is not loaded again, with why.</summary>
    public event Action<string>? Failed;

    /// <summary>Raised with what went wrong in the browser, for a log: a process of its own that ended, or a page that could not be loaded.</summary>
    public event Action<string>? Broke;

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

    /// <summary>
    /// Whether the browser could not do what it was asked: its process ended, or Windows is short of memory, which .NET has an
    /// exception of its own for.
    /// </summary>
    internal static bool IsOfBrowser(Exception exception) =>
        exception is COMException or InvalidOperationException or OutOfMemoryException;

    /// <summary>Loads the page. It gives up without a word when the page is dropped or loaded again meanwhile.</summary>
    /// <exception cref="FileNotFoundException">The page is not there.</exception>
    /// <exception cref="NotSupportedException">The computer has no WebView2, or one that is too old.</exception>
    public async Task Start()
    {
        if (_version != null && CoreWebView2Environment.CompareBrowserVersions(_version, LeastVersion) < 0)
        {
            throw new NotSupportedException(Texts.OldBrowser(_version, LeastVersion[..LeastVersion.IndexOf('.')]));
        }

        if (_source.Server == null && !File.Exists(Path.Combine(_source.Folder, "index.html")))
        {
            throw new FileNotFoundException(Texts.NoPage(_source.Folder));
        }

        var begun = ++_begun;
        CoreWebView2Environment environment;
        try
        {
            environment = await CoreWebView2Environment.CreateAsync(
                userDataFolder: _source.BrowserData, options: new CoreWebView2EnvironmentOptions(BrowserArguments));
        }
        catch (Exception) when (begun != _begun)
        {
            return;
        }
        catch (WebView2RuntimeNotFoundException exception)
        {
            throw new NotSupportedException(Texts.NoBrowser, exception);
        }

        if (begun != _begun)
        {
            return;
        }

        var web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor, ZoomFactor = _zoom };
        _cover.Visible = true;
        Controls.Add(web);
        _cover.BringToFront();
        // The control that has the keyboard whenever the window is in front. WinForms would give it to this view, which does
        // nothing with it.
        web.Select();
        try
        {
            await web.EnsureCoreWebView2Async(environment);
        }
        catch (Exception) when (begun != _begun)
        {
            return;
        }

        if (begun != _begun)
        {
            web.Dispose();
            return;
        }

        _web = web;
        SetScheme();
        SetUp(web.CoreWebView2, environment);
        web.CoreWebView2.Navigate(_address);
    }

    /// <summary>
    /// Loads the page again. It shows the open map, as the edits are in this process; only what is being typed is lost. It gets
    /// a new WebView2: one whose page hangs never loads another, and one whose page ended shows a page of the browser's own.
    /// </summary>
    public async void LoadAgain()
    {
        if (IsDisposed || Disposing || !IsHandleCreated)
        {
            return;
        }

        Drop();
        try
        {
            await Start();
        }
        catch (Exception exception)
        {
            Broke?.Invoke($"{exception}");
            Failed?.Invoke(Texts.Stopped(exception.Message));
        }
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

    /// <summary>
    /// A process of the browser's ended or does not answer. The tests say so of a page that hangs, as WebView2 takes 16 s to.
    /// </summary>
    internal void OnProcessFailed(CoreWebView2ProcessFailedKind kind)
    {
        if (IsDisposed || Disposing || !IsHandleCreated)
        {
            return;
        }

        switch (kind)
        {
            case CoreWebView2ProcessFailedKind.RenderProcessUnresponsive:
                Wait();
                break;
            case CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.BrowserProcessExited:
                if (EndsOften())
                {
                    Drop();
                    Failed?.Invoke(Texts.StopsOften);
                }
                else
                {
                    LoadAgain();
                }

                break;
        }
    }

    // The window closes: this comes before the WebView2 goes, which stops a page that is on its way.
    /// <inheritdoc/>
    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (!RecreatingHandle)
        {
            _begun++;
            _files?.Stop();
        }

        base.OnHandleDestroyed(e);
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
        SetRules(core.Settings);
        KeepWithin(core);
        core.PermissionRequested += (_, e) =>
        {
            if (e.PermissionKind == CoreWebView2PermissionKind.ClipboardRead && _origins.Contains(e.Uri))
            {
                e.State = CoreWebView2PermissionState.Allow;
            }
        };
        _files = new SharedFiles(core, environment.CreateSharedBuffer, address => _find(new Uri(new Uri(FilesAddress), address)));
        Hear(core, _files);
        var web = _web;
        core.NavigationCompleted += (_, e) => OnLoaded(web, e.IsSuccess);
        core.DocumentTitleChanged += (_, _) => Titled?.Invoke(core.DocumentTitle);
        core.AddWebResourceRequestedFilter(FilesAddress + "*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) => Serve(environment, e);
        core.ProcessFailed += (_, e) =>
        {
            Broke?.Invoke($"{e.ProcessFailedKind}: {e.Reason}, exit code 0x{e.ExitCode:X8} {e.ProcessDescription}");
            OnProcessFailed(e.ProcessFailedKind);
        };
        if (_source.Server == null)
        {
            core.SetVirtualHostNameToFolderMapping(
                new Uri(PageAddress).Host, _source.Folder, CoreWebView2HostResourceAccessKind.Allow);
        }
    }

    private static void SetRules(CoreWebView2Settings settings)
    {
        // The page draws the window's title bar (see BareWindow).
        settings.IsNonClientRegionSupportEnabled = true;
        // The page is never zoomed by a wheel, a key or a pinch: its size is a setting (mdlsvensson, 2026-10-27).
        settings.IsZoomControlEnabled = false;
        settings.IsPinchZoomEnabled = false;
#if !DEBUG
        // It is no web page to reload or to go back from: that would drop what is typed.
        settings.AreBrowserAcceleratorKeysEnabled = false;
#endif
    }

    // The window never leaves its own pages.
    private void KeepWithin(CoreWebView2 core)
    {
        core.NavigationStarting += (_, e) =>
        {
            e.Cancel = !_origins.Contains(e.Uri);
            Loaded &= e.Cancel;
        };
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            // What a program prints in the terminal can be a link to anything, and only a click may follow it.
            if (e.IsUserInitiated
                && Uri.TryCreate(e.Uri, UriKind.Absolute, out var address)
                && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps))
            {
                Linked?.Invoke(address.AbsoluteUri);
            }
        };
    }

    // Only the window's own pages use the bridge.
    private void Hear(CoreWebView2 core, SharedFiles files) => core.WebMessageReceived += (_, e) =>
    {
        if (!_origins.Contains(e.Source))
        {
            return;
        }

        // A text is for the core. Anything else asks for files.
        if (e.WebMessageAsJson is ['"', ..])
        {
            Received?.Invoke(e.TryGetWebMessageAsString());
        }
        else
        {
            files.Ask(e.WebMessageAsJson);
        }
    };

    // The page has arrived, or could not. A navigation that was cancelled completes too, and leaves the page as it was.
    private async void OnLoaded(WebView2? web, bool arrived)
    {
        Loaded |= arrived;
        await Task.Delay(Patience);

        // The page may have ended since: the cover is over the next one then.
        if (web == _web)
        {
            ShowPage();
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
            // One that cannot be read is as good as none. The core logs faults itself.
            file = null;
        }

        try
        {
            Try(() =>
            {
                const string anyPage = "Access-Control-Allow-Origin: *";
                e.Response = file == null
                    ? environment.CreateWebResourceResponse(null, 404, "Not Found", anyPage)
                    : environment.CreateWebResourceResponse(
                        new MemoryStream(file.Bytes), 200, "OK", $"Content-Type: {file.Type}\r\nCache-Control: no-store\r\n{anyPage}");
            });
        }
        finally
        {
            Try(deferral.Complete);
        }
    }

    // The page took no click or key for 16 s. WebView2 says so once, and never that it is over (measured, 159). A page that is only
    // busy is not to be lost, so a script waits in it, and runs as soon as it is free.
    private async void Wait()
    {
        if (_web == null || _hanging != null)
        {
            return;
        }

        var hanging = _hanging = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Hangs?.Invoke(hanging.Task);
        try
        {
            await _web.CoreWebView2.ExecuteScriptAsync("0");
        }
        catch (Exception exception) when (IsOfBrowser(exception))
        {
            // It ended.
        }

        hanging.TrySetResult();
        _hanging = _hanging == hanging ? null : _hanging;
    }

    // Lets go of the page and its WebView2, and of one that is still being made.
    private void Drop()
    {
        Loaded = false;
        _begun++;
        _files?.Stop();
        _files = null;
        _cover.Visible = true;
        _hanging?.TrySetResult();
        _hanging = null;
        _web = null;
        foreach (var web in Controls.OfType<WebView2>().ToList())
        {
            web.Dispose();
        }
    }

    // Counts one more end of the page. True when there were too many lately, and the count starts anew.
    private bool EndsOften()
    {
        var now = Environment.TickCount64;
        _ends.RemoveAll(end => now - end > EndsWithin);
        _ends.Add(now);
        if (_ends.Count < MostEnds)
        {
            return false;
        }

        _ends.Clear();
        return true;
    }

    // Uses the browser, whose process may have just ended: OnProcessFailed follows then.
    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (IsOfBrowser(exception))
        {
        }
    }
}
