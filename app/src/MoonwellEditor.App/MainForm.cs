using System.ComponentModel;
using System.Runtime.InteropServices;
using MoonwellEditor.Core;
using MoonwellEditor.Settings;

namespace MoonwellEditor.App;

/// <summary>
/// The one window: the page, with the core behind it. The page works the window through the core, which hands on what it asks
/// (<see cref="IWindow"/>).
/// </summary>
internal class MainForm : BareWindow, IWindow
{
    private const int AsItWas = 9; // SW_RESTORE

    private readonly EditorCore _core;
    private readonly PageView _page;
    private readonly Dialogs _dialogs;
    private readonly IQuestions _questions;
    private readonly ErrorLog? _log;
    private readonly int _wait;

    // Runs from the moment the user closes the window until the page says that it has heard.
    private readonly System.Windows.Forms.Timer _unheard;
    private Action? _changed;
    private Action? _closing;
    private volatile bool _maximized;
    private bool _sized;
    private bool _deciding;
    private bool _mayClose;

    // Whether the window decided itself since the user closed it last: what the page says after that comes too late.
    private bool _decided;

    // Why the page is gone; null while there is one, or one is on its way.
    private string? _gone;

    /// <summary>
    /// Makes the window, in the colours and at the scale the page had last, so nothing flashes before the page is there
    /// (mdlsvensson, 2026-11-03). The page and the game's data load once it is shown.
    /// </summary>
    /// <param name="host">What the core is started with; the window adds itself, its dialogs and the terminal's console.</param>
    /// <param name="source">Where the page is.</param>
    /// <param name="questions">Asks the user what the page cannot; null for dialogs.</param>
    /// <param name="patience">How long the page has to say that it has heard of the close, in milliseconds.</param>
    /// <param name="wait">
    /// How long a user who waits for a page that hangs is left alone before the window asks again, in milliseconds.
    /// </param>
    public MainForm(
        EditorHost host, PageSource source, IQuestions? questions = null, int patience = 3000, int wait = 30_000)
    {
        _questions = questions ?? new Questions(this);
        _log = host.Log;
        _wait = wait;
        _unheard = new() { Interval = patience };
        _unheard.Tick += (_, _) => DecideAlone();
        Text = Texts.Name;
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);

        _dialogs = new Dialogs(this);
        _core = new EditorCore(host with { Window = this, Dialogs = _dialogs, Console = ConsoleProcess.Start });
        _page = new PageView(source, address => _core.File(address.AbsolutePath, address.Query), host.Browser) { Dock = DockStyle.Fill };
        _core.Told += _page.Post;
        _page.Received += text => _core.Receive(text, _page.Post);
        _page.Titled += title => Text = title;
        _page.Linked += address => Later(() => OpenInBrowser(address, host.OpenPath));
        _page.Broke += problem => _log?.Write("the browser", problem);
        // Later, as WebView2 says nothing more while a dialog is open in one of its events.
        _page.Hangs += answers => Later(() => AskHanging(answers));
        _page.Failed += problem => Later(() =>
        {
            _gone = problem;
            AskGone();
        });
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

    bool IWindow.Hold()
    {
        if (IsDisposed || Disposing || !IsHandleCreated)
        {
            return false;
        }

        try
        {
            return Invoke(() =>
            {
                _unheard.Stop();
                return !_decided;
            });
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or ObjectDisposedException
            && (IsDisposed || Disposing || !IsHandleCreated))
        {
            return false;
        }
    }

    void IWindow.CloseNow() => Later(async () =>
    {
        if (_decided || _deciding)
        {
            return;
        }

        _unheard.Stop();
        _deciding = true;
        try
        {
            await _core.Idle();
            if (!_decided)
            {
                CloseAtLast();
            }
        }
        finally
        {
            if (!_decided)
            {
                _deciding = false;
            }
        }
    });

    /// <summary>A window that is all within a screen: no larger than that, and moved as little as it takes.</summary>
    /// <param name="window">Where it would be.</param>
    /// <param name="room">The screen, without its taskbar.</param>
    internal static Rectangle Fit(Rectangle window, Rectangle room)
    {
        var (width, height) = (Math.Min(window.Width, room.Width), Math.Min(window.Height, room.Height));
        return new Rectangle(
            Math.Clamp(window.X, room.Left, room.Right - width), Math.Clamp(window.Y, room.Top, room.Bottom - height), width, height);
    }

    /// <inheritdoc/>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!_sized)
        {
            _sized = true;
            TakeSize();
        }
    }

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
            _log?.Write("loading the page", exception);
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

    // Windows scales the window in proportion when it says nothing. WinForms would have it keep its size.
    /// <inheritdoc/>
    protected override bool OnGetDpiScaledSize(int deviceDpiOld, int deviceDpiNew, ref Size desiredSize) => false;

    /// <summary>The window comes to a screen with another scaling, or its screen gets another one.</summary>
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        // The least size of the old scaling would hold up the new size, and WinForms would scale it in its own way.
        MinimumSize = Size.Empty;
        base.OnDpiChanged(e);
        var room = Screen.FromHandle(Handle).WorkingArea;
        MinimumSize = LeastSize(room, e.DeviceDpiNew);
        if (WindowState == FormWindowState.Normal)
        {
            // The user puts one that they drag where they want it.
            var bounds = Fit(Bounds, room);
            Bounds = IsPlaced || MouseButtons != MouseButtons.None ? new Rectangle(Location, bounds.Size) : bounds;
        }
    }

    /// <summary>
    /// The page decides whether the window closes: it may hold something typed that it has not sent, and it asks the user about
    /// edits that are not saved. It does not matter who wants the window closed: the user, Windows shutting down, or another
    /// program, which WinForms takes for the Task Manager.
    /// </summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_mayClose)
        {
            return;
        }

        e.Cancel = true;
        _unheard.Stop();

        // The core waits for a dialog of the system's, and would answer nobody before the user has.
        _dialogs.Cancel();
        if (_deciding)
        {
            // The window decides already, and the user may be asked right now. The page has no more say in it.
            return;
        }

        if (_core.Dirty && WindowState == FormWindowState.Minimized)
        {
            // The user is asked about the edits, and is to see that.
            ShowWindow(Handle, AsItWas);
        }

        if (_page.Loaded)
        {
            _decided = false;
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

    // The size it should have, or what the screen has room for. Only a window that is there has a screen, and so a scaling.
    private void TakeSize()
    {
        var room = Screen.FromHandle(Handle).WorkingArea;
        var bounds = Fit(new Rectangle(Location, SizeFromClientSize(LogicalToDeviceUnits(new Size(1400, 860)))), room);
        Bounds = IsPlaced ? new Rectangle(Location, bounds.Size) : bounds;
        MinimumSize = LeastSize(room, DeviceDpi);
    }

    // The smallest that the page is made for, or all of a smaller screen.
    private static Size LeastSize(Rectangle room, int dpi) =>
        Fit(new Rectangle(room.Location, new Size(900 * dpi / 96, 600 * dpi / 96)), room).Size;

    // Only a window that Windows found a place for is moved. The tests' are off the screen.
    private bool IsPlaced => StartPosition == FormStartPosition.Manual;

    // There is no page, or it is broken. Only edits that are not saved keep the window open then.
    private async void DecideAlone()
    {
        _unheard.Stop();
        if (_deciding)
        {
            return;
        }

        _deciding = _decided = true;
        await _core.Idle();
        if (!_core.Dirty || await SettleEdits())
        {
            CloseAtLast();
        }

        _deciding = false;
        AskGone();
    }

    // What the user wants done with the edits that are not saved. False when the window is to stay, or they could not be saved.
    private async Task<bool> SettleEdits()
    {
        var answer = _questions.AskUnsaved();
        if (answer != UnsavedEdits.Save)
        {
            return answer == UnsavedEdits.Discard;
        }

        try
        {
            var note = await _core.Save();
            if (note != "")
            {
                Say(note);
            }

            return true;
        }
        catch (Exception exception)
        {
            Say(Texts.NotSaved(exception.Message));
            return false;
        }
    }

    // The page hangs, or is only busy, which nobody can know: the user says whether to wait. WebView2 tells of it once, so the
    // window asks again by itself while there is still no answer.
    private async void AskHanging(Task answers)
    {
        while (!answers.IsCompleted && !IsDisposed)
        {
            // Not while the user is asked whether to close.
            if (!_deciding && _questions.AskHanging(answers) && !answers.IsCompleted)
            {
                _page.LoadAgain();
            }

            await Task.WhenAny(answers, Task.Delay(_wait));
        }
    }

    // There is no page any more, nor its button to close the window with, so the user loads it again or closes the window.
    private void AskGone()
    {
        if (_gone == null || _deciding || IsDisposed)
        {
            return;
        }

        switch (_questions.AskGone(_core.Dirty ? $"{_gone}\n\n{Texts.EditsAreKept}" : _gone))
        {
            case true:
                _gone = null;
                _page.LoadAgain();
                break;
            case false:
                Close();
                break;
        }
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

    // The computer has a program for the web as it has one for a file.
    private void OpenInBrowser(string address, Action<string> open)
    {
        try
        {
            open(address);
        }
        catch (Win32Exception exception)
        {
            Say(exception.Message);
        }
    }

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

    // A window that is closing stops a page that is still being loaded, which is no problem to tell of.
    private void Say(string problem)
    {
        if (!Disposing && !IsDisposed)
        {
            _questions.Tell(problem);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int how);
}
