using MoonwellEditor.Core;

namespace MoonwellEditor.App;

/// <summary>The one window: the page, with the core behind it.</summary>
internal class MainForm : Form
{
    // The page's own colour (--background-gutter of its theme), which shows until it has painted.
    private static readonly Color Gutter = Color.FromArgb(0x0a, 0x09, 0x09);

    private readonly EditorCore _core;
    private readonly PageView _page;
    private readonly Func<bool> _mayLoseEdits;
    private bool _closing;
    private bool _mayClose;

    /// <summary>Makes the window. The page and the game's data load once it is shown.</summary>
    /// <param name="host">What the core is started with; the window adds its dialogs.</param>
    /// <param name="source">Where the page is.</param>
    /// <param name="mayLoseEdits">
    /// Asked whether the window may close with edits that are not saved; null to ask the user.
    /// </param>
    public MainForm(EditorHost host, PageSource source, Func<bool>? mayLoseEdits = null)
    {
        _mayLoseEdits = mayLoseEdits ?? AskToLoseEdits;
        Text = Texts.Name;
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        BackColor = Gutter;
        ClientSize = LogicalToDeviceUnits(new Size(1400, 860));
        MinimumSize = LogicalToDeviceUnits(new Size(900, 600));

        _core = new EditorCore(host with { Dialogs = new Dialogs(this) });
        _page = new PageView(source, address => _core.File(address.AbsolutePath, address.Query)) { Dock = DockStyle.Fill };
        _core.Told += _page.Post;
        _page.Received += text => _core.Receive(text, _page.Post);
        _page.Titled += title => Text = title;
        _page.Failed += exception => Say(Texts.Stopped(exception.Message));
        Controls.Add(_page);
    }

    /// <summary>The page, for the tests.</summary>
    internal PageView Page => _page;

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

    /// <summary>
    /// The window closes once the page has sent what is typed and the core has done all it was asked, so a save is never cut
    /// off. It asks first when there are edits that are not saved. Windows shutting down waits for it, as the user must
    /// answer; the Task Manager does not.
    /// </summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_mayClose || e.CloseReason is not (CloseReason.UserClosing or CloseReason.WindowsShutDown))
        {
            return;
        }

        e.Cancel = true;
        if (!_closing)
        {
            _ = CloseWhenDone();
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _core.Dispose();
        }
    }

    private async Task CloseWhenDone()
    {
        _closing = true;
        try
        {
            await _page.SendTyped();
            await _core.Idle();
            _mayClose = !_core.Dirty || _mayLoseEdits();
        }
        finally
        {
            _closing = false;
        }

        if (_mayClose)
        {
            Close();
        }
    }

    private bool AskToLoseEdits() => MessageBox.Show(
        this, Texts.CloseUnsaved, Texts.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
        == DialogResult.Yes;

    private void Say(string problem) =>
        MessageBox.Show(this, problem, Texts.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
}
