using MoonwellEditor.Core;
using MoonwellEditor.Settings;

namespace MoonwellEditor.App;

/// <summary>
/// The one window: the page, with the core behind it. The page works the window through the core, which hands on what it asks
/// (<see cref="IWindow"/>).
/// </summary>
internal class MainForm : BareWindow, IWindow
{
    private readonly EditorCore _core;
    private readonly PageView _page;
    private readonly Func<bool> _mayLoseEdits;

    // Runs from the moment the user closes the window until the page says that it has heard.
    private readonly System.Windows.Forms.Timer _unheard;
    private Action? _changed;
    private Action? _closing;
    private volatile bool _maximized;
    private bool _deciding;
    private bool _mayClose;

    /// <summary>
    /// Makes the window, in the colours and at the size the page had last, so nothing flashes before the page is there
    /// (mdlsvensson, 2026-11-03). The page and the game's data load once it is shown.
    /// </summary>
    /// <param name="host">What the core is started with; the window adds itself, its dialogs and the terminal's console.</param>
    /// <param name="source">Where the page is.</param>
    /// <param name="mayLoseEdits">
    /// Asked whether the window may close with edits that are not saved, when there is no page to ask; null to ask the user.
    /// </param>
    /// <param name="patience">How long the page has to say that it has heard of the close, in milliseconds.</param>
    public MainForm(EditorHost host, PageSource source, Func<bool>? mayLoseEdits = null, int patience = 3000)
    {
        _mayLoseEdits = mayLoseEdits ?? AskToLoseEdits;
        _unheard = new() { Interval = patience };
        _unheard.Tick += (_, _) => DecideAlone();
        Text = Texts.Name;
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        ClientSize = LogicalToDeviceUnits(new Size(1400, 860));
        MinimumSize = LogicalToDeviceUnits(new Size(900, 600));

        _core = new EditorCore(host with { Window = this, Dialogs = new Dialogs(this), Console = ConsoleProcess.Start });
        _page = new PageView(source, address => _core.File(address.AbsolutePath, address.Query)) { Dock = DockStyle.Fill };
        _core.Told += _page.Post;
        _page.Received += text => _core.Receive(text, _page.Post);
        _page.Titled += title => Text = title;
        _page.Failed += exception => Say(Texts.Stopped(exception.Message));
        var (colors, scale) = _core.LastLook;
        Wear(colors);
        ShowAt(scale);
        Controls.Add(_page);
    }

    event Action? IWindow.Changed
    {
        add => _changed += value;
        remove => _changed -= value;
    }

    event Action? IWindow.Closing
    {
        add => _closing += value;
        remove => _closing -= value;
    }

    bool IWindow.Maximized => _maximized;

    /// <summary>The page, for the tests.</summary>
    internal PageView Page => _page;

    void IWindow.ShowPage() => Later(_page.ShowPage);

    void IWindow.Minimize() => Later(() => WindowState = FormWindowState.Minimized);

    void IWindow.ToggleMaximized() => Later(() =>
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized);

    void IWindow.Close() => Later(Close);

    void IWindow.SetScale(int percent) => Later(() => ShowAt(percent));

    void IWindow.SetColors(WindowColors colors) => Later(() => Wear(colors));

    void IWindow.Hold() => Later(_unheard.Stop);

    void IWindow.CloseNow() => Later(async () =>
    {
        await _core.Idle();
        CloseAtLast();
    });

    /// <inheritdoc/>
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _ = _core.Start();
        try
        {
            await _page.Start();
        }
        catch (Exception exception)
        {
            // Without the page there is nothing to show.
            Say(Texts.NotLoaded(exception.Message));
            Close();
        }
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        var maximized = WindowState == FormWindowState.Maximized;
        if (maximized != _maximized)
        {
            _maximized = maximized;
            _changed?.Invoke();
        }
    }

    /// <summary>
    /// The page decides whether the window closes: it may hold something typed that it has not sent, and it asks the user about
    /// edits that are not saved. Windows shutting down waits for it too; the Task Manager does not.
    /// </summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_mayClose || e.CloseReason is not (CloseReason.UserClosing or CloseReason.WindowsShutDown))
        {
            return;
        }

        e.Cancel = true;
        _unheard.Stop();
        if (_page.Loaded)
        {
            _unheard.Start();
            _closing?.Invoke();
        }
        else
        {
            DecideAlone();
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _unheard.Dispose();
            _core.Dispose();
        }
    }

    // There is no page, or it is broken. Only edits that are not saved keep the window open then.
    private async void DecideAlone()
    {
        _unheard.Stop();
        if (_deciding)
        {
            return;
        }

        _deciding = true;
        await _core.Idle();
        if (!_core.Dirty || _mayLoseEdits())
        {
            CloseAtLast();
        }

        _deciding = false;
    }

    // Only ever once the core has done all it was asked, so a save is never cut off.
    private void CloseAtLast()
    {
        _mayClose = true;
        Close();
    }

    private void Wear(WindowColors colors)
    {
        BackColor = ColorTranslator.FromHtml(colors.Gutter);
        SetBorder(ColorTranslator.FromHtml(colors.Border));
    }

    private void ShowAt(int percent) => _page.ZoomTo(percent / 100.0);

    // On the window's thread. The core asks on others.
    private void Later(Action action)
    {
        try
        {
            BeginInvoke(action);
        }
        catch (InvalidOperationException)
        {
            // The window is closed.
        }
    }

    private bool AskToLoseEdits() => MessageBox.Show(
        this, Texts.CloseUnsaved, Texts.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
        == DialogResult.Yes;

    // A window that is closing stops a page that is still being loaded, which is no problem to tell of.
    private void Say(string problem)
    {
        if (!Disposing && !IsDisposed)
        {
            MessageBox.Show(this, problem, Texts.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
