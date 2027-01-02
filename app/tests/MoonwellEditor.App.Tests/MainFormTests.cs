using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using MoonwellEditor.Core;

namespace MoonwellEditor.App.Tests;

/// <summary>The whole window with the real core, and a page of the tests' own.</summary>
public sealed class MainFormTests
{
    // A page that says nothing is given up on this soon, in milliseconds.
    private const int Hasty = 200;

    private const string Hang = "window.before = true; setTimeout(() => { for (;;); })";

    [WindowFact]
    public Task The_page_talks_to_the_core() => Desk.Test(async desk =>
    {
        var map = desk.CopyOfMap();
        using var window = await Window.Open(desk, map);

        await Desk.Run(window.Page, "ask(1, 'map.startup')");
        await Desk.Until(window.Page, $"answer(1)?.result === {JsonSerializer.Serialize(map)}");
        await window.OpenMap(map);

        await Desk.Run(window.Page, "ask(3, 'objects.object', { kind: 'unit', id: 'hfoo' })");
        await Desk.Until(window.Page, "answer(3)?.result.id === 'hfoo'");
        Assert.Equal("A page", window.Text);
    });

    [WindowFact]
    public Task It_starts_as_the_page_looked_last_and_follows_it() => Desk.Test(async desk =>
    {
        Directory.CreateDirectory(desk.Settings);
        File.WriteAllText(Path.Combine(desk.Settings, "settings.json"), """{ "appearance.uiScale": 120 }""");
        File.WriteAllText(Path.Combine(desk.Settings, "state.json"), """
            { "lastTheme": { "vars": { "--background-gutter": "#e1e1e1", "--border-normal": "#d1d1d1" } } }
            """);
        using var window = await Window.Open(desk);
        var screen = window.DeviceDpi / 96.0;
        Task Has(double scale) => Desk.Until(window.Page, FormattableString.Invariant($"Math.abs(devicePixelRatio - {scale * screen}) < 0.001"));

        Assert.Equal(ColorTranslator.FromHtml("#e1e1e1"), window.BackColor);
        await Has(1.2);
        Assert.True(Desk.IsCovered(window.Page));
        await Desk.Run(window.Page, "ask(4, 'window.painted')");
        await Desk.Until(() => Task.FromResult(!Desk.IsCovered(window.Page)), "the page");

        await Desk.Run(window.Page, """
            ask(1, "window.scale", { percent: 80 });
            ask(2, "window.colors", { gutter: "#0a0909", border: "#373636" });
            """);
        await Has(0.8);
        await Desk.Until(() => Task.FromResult(window.BackColor == ColorTranslator.FromHtml("#0a0909")), "the colours");
        Assert.Equal(window.BackColor, window.Page.BackColor);
    });

    // Each is a version of WebView2, as Windows gives it; the second is the last before the one that is needed.
    [Theory]
    [InlineData("109.0.1518.140")]
    [InlineData("122.0.2365.113")]
    public Task With_a_browser_that_is_too_old_it_says_so_and_closes(string version) => Desk.Test(async desk =>
    {
        using var window = Desk.Show(new Window(desk, browser: version));

        await window.Closed();

        var said = Assert.Single(window.User.Heard);
        Assert.Contains($"WebView2 {version} is too old. The editor needs version 123 or newer. Get it at https://", said);
        Assert.Contains("too old", File.ReadAllText(Path.Combine(desk.Log, "errors.log")));
    });

    [WindowFact]
    public Task A_link_opens_in_the_program_that_the_computer_has_for_it() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);

        // A script that a test runs counts as a click.
        await Desk.Run(window.Page, "window.open('https://example.com/a')");
        await Desk.Until(() => Task.FromResult(window.User.Opened.Count > 0), "the link");
        window.User.OnOpened = () => throw new System.ComponentModel.Win32Exception("No program.");
        await Desk.Run(window.Page, "window.open('https://example.com/b')");
        await Desk.Until(() => Task.FromResult(window.User.Heard.Count > 0), "the problem");

        Assert.Equal(["https://example.com/a", "https://example.com/b"], window.User.Opened);
        Assert.Equal(["No program."], window.User.Heard);
    });

    [WindowFact]
    public Task The_page_maximizes_and_minimizes_it() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "ask(1, 'window.state'); ask(2, 'window.maximize')");
        await Desk.Until(window.Page, "answer(1)?.result.maximized === false");
        await Desk.Until(window.Page, "told('window.changed').at(-1)?.payload.maximized === true");
        Assert.Equal(FormWindowState.Maximized, window.WindowState);

        await Desk.Run(window.Page, "ask(3, 'window.maximize')");
        await Desk.Until(window.Page, "told('window.changed').at(-1)?.payload.maximized === false");
        Assert.Equal(FormWindowState.Normal, window.WindowState);

        await Desk.Run(window.Page, "ask(4, 'window.minimize')");
        await Desk.Until(() => Task.FromResult(window.WindowState == FormWindowState.Minimized), "the minimized window");
    });

    // What a window of 1400 by 860 comes to at some scalings of the screen, and the room a taskbar leaves.
    [Theory]
    [InlineData(1366, 720, 1416, 899, 1366, 720)] // 100 %
    [InlineData(1920, 1032, 1416, 899, 1416, 899)]
    [InlineData(1920, 1020, 1768, 1122, 1768, 1020)] // 125 %
    [InlineData(1920, 1008, 2122, 1345, 1920, 1008)] // 150 %
    public void It_is_all_on_its_screen(int roomWidth, int roomHeight, int width, int height, int fitWidth, int fitHeight)
    {
        // The screen is right of another one, and Windows puts a window a little way in from its corner.
        var room = new Rectangle(1920, 0, roomWidth, roomHeight);

        var window = MainForm.Fit(new Rectangle(1920 + 130, 130, width, height), room);

        Assert.Equal(new Size(fitWidth, fitHeight), window.Size);
        Assert.True(room.Contains(window));
        Assert.Equal(new Rectangle(2000, 9, 800, 600), MainForm.Fit(new Rectangle(2000, 9, 800, 600), room));
    }

    [WindowFact]
    public Task Its_size_goes_by_the_screen_it_is_on() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        var room = Screen.FromControl(window).WorkingArea.Size;
        Size Room(Size size) => new(Math.Min(size.Width, room.Width), Math.Min(size.Height, room.Height));
        var frame = window.Width - window.ClientSize.Width;

        Assert.Equal(Room(window.LogicalToDeviceUnits(new Size(900, 600))), window.MinimumSize);
        Assert.Equal(Room(window.LogicalToDeviceUnits(new Size(1400, 0)) + new Size(frame, 0)).Width, window.Width);
        Assert.InRange(window.Height, window.MinimumSize.Height, room.Height);
    });

    // What Windows sends as the window comes to a screen with twice the scaling, and back.
    [WindowFact]
    public Task It_is_scaled_for_another_screen() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        var (dpi, least) = (window.DeviceDpi, window.MinimumSize);
        var room = Screen.FromControl(window).WorkingArea.Size;
        Size Room(Size size) => new(Math.Min(size.Width, room.Width), Math.Min(size.Height, room.Height));

        void HasLeast(int width, int height)
        {
            var expected = Room(new Size(width * dpi / 96, height * dpi / 96));
            // WinForms takes a little off what is as wide or as high as the screen.
            Assert.InRange(expected.Width - window.MinimumSize.Width, 0, 2);
            Assert.InRange(expected.Height - window.MinimumSize.Height, 0, 2);
        }

        // 0 has Windows scale it in proportion.
        Assert.Equal(0, window.Send(0x02E4, 2 * dpi, [window.Width, window.Height])); // WM_GETDPISCALEDSIZE

        var before = window.Size;
        window.ComeTo(2 * dpi, 2 * before.Width, 2 * before.Height);
        HasLeast(1800, 1200);
        Assert.Equal(Room(new Size(2 * before.Width, 2 * before.Height)), window.Size);

        window.ComeTo(dpi, least.Width, least.Height);
        Assert.Equal((least, least), (window.MinimumSize, window.Size));

        window.WindowState = FormWindowState.Maximized;
        window.ComeTo(2 * dpi, window.Width, window.Height);
        HasLeast(1800, 1200);
    });

    [WindowFact]
    public Task It_closes_when_the_page_says_so() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();

        await Desk.Run(window.Page, "ask(4, 'window.close')"); // its close button
        await window.Closed();

        Assert.Equal(0, window.User.Asked); // that is the page's to do
    });

    [WindowFact]
    public Task The_page_is_told_when_another_program_wants_it_closed_too() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        await Desk.Run(window.Page, "atClose = ['window.hold']");

        // As taskkill and Process.CloseMainWindow do. The user's own close comes as another message.
        PostMessage(window.Handle, 0x0010, 0, 0); // WM_CLOSE

        await Desk.Until(window.Page, "told('window.closing').length === 1");
        Assert.False(window.IsDisposed);
    });

    [WindowFact]
    public Task It_stays_open_as_long_as_the_page_wants() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, patience: 1000);
        await Desk.Run(window.Page, "atClose = ['window.hold']");

        window.Close();
        window.Close();
        await Task.Delay(2000);
        Assert.False(window.IsDisposed);
        Assert.Equal("2", await Desk.Run(window.Page, "told('window.closing').length"));

        await Desk.Run(window.Page, "ask(4, 'window.closeNow')");
        await window.Closed();
        Assert.Equal(0, window.User.Asked);
    });

    [WindowFact]
    public Task A_save_is_never_cut_off() => Desk.Test(async desk =>
    {
        var map = desk.CopyOfMap();
        var units = Path.Combine(map, "war3map.w3u");
        var before = File.ReadAllBytes(units);
        using var window = await Window.Open(desk);
        await window.OpenMap(map);

        await Desk.Run(window.Page, $"{Window.EditScript}; ask(4, 'map.save'); ask(5, 'window.closeNow')");
        await window.Closed();

        Assert.NotEqual(before, File.ReadAllBytes(units));
    });

    [WindowFact]
    public Task A_shell_runs_where_the_map_is_and_ends_with_the_window() => Desk.Test(async desk =>
    {
        var map = desk.CopyOfMap();
        using var window = await Window.Open(desk);
        await window.OpenMap(map);

        await Desk.Run(window.Page, "ask(4, 'terminal.start', { shell: 'cmd', columns: 200, rows: 30 })");
        await Desk.Until(window.Page, "answer(4)?.result.shell === 'cmd'");
        await Desk.Run(window.Page, """
            send(JSON.stringify({ command: "terminal.write", args: { id: answer(4).result.id, text: "echo moon^well\r" } }))
            """);
        const string printed = "told('terminal.output').map(({ payload }) => payload.text).join('')";
        await Desk.Until(window.Page, $"{printed}.includes('moonwell')");
        await Desk.Until(window.Page, $"{printed}.includes({JsonSerializer.Serialize(map + ">")})");
        Assert.Throws<IOException>(() => Directory.Move(map, map + "-moved")); // the shell holds it

        await Desk.Run(window.Page, "ask(5, 'window.close')");
        await window.Closed();

        Directory.Move(map, map + "-moved");
    });

    [WindowFact]
    public Task It_does_not_wait_for_a_page_that_says_nothing() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, patience: Hasty);
        await window.OpenMap(desk.CopyOfMap());
        await Desk.Run(window.Page, "setTimeout(() => { for (;;); })");

        window.Close();
        await window.Closed();

        Assert.Equal(0, window.User.Asked);
    });

    [WindowFact]
    public Task It_asks_the_user_itself_when_the_page_does_not() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, patience: Hasty);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        await Desk.Run(window.Page, "atClose = []");

        window.Close();
        await Desk.Until(() => Task.FromResult(window.User.Asked == 1), "the question");
        Assert.False(window.IsDisposed);

        window.User.Edits = UnsavedEdits.Discard;
        window.Close();
        await window.Closed();
        Assert.Equal(2, window.User.Asked);
    });

    // As from a page that was only busy: the user has answered by then.
    [WindowFact]
    public Task What_the_page_says_after_the_window_decided_comes_too_late() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, patience: Hasty);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        await Desk.Run(window.Page, "atClose = []");
        window.Close();
        await Desk.Until(() => Task.FromResult(window.User.Asked == 1), "the question");

        await Desk.Run(window.Page, "ask(4, 'window.hold'); ask(5, 'window.closeNow')");
        await Desk.Until(window.Page, "answer(4)?.result === false && answer(5) !== undefined");
        await Task.Delay(Hasty);
        Assert.False(window.IsDisposed);

        // It decides again the next time.
        await Desk.Run(window.Page, "atClose = ['window.hold']; heard.length = 0");
        window.Close();
        await Desk.Until(window.Page, "answer(1000)?.result === true");
        await Desk.Run(window.Page, "ask(6, 'window.closeNow')");
        await window.Closed();
        Assert.Equal(1, window.User.Asked);
    });

    [WindowFact]
    public Task A_close_that_the_user_cancelled_stays_so_when_another_came_meanwhile() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, patience: Hasty);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        await Desk.Run(window.Page, "atClose = []");
        window.User.OnAsked = () =>
        {
            // As taskkill does while the question is open. The user takes longer to answer than the window waits for the page.
            window.Close();
            for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < 3 * Hasty;)
            {
                Application.DoEvents();
            }
        };

        window.Close();
        await Desk.Until(() => Task.FromResult(window.User.Asked == 1), "the question");

        await Desk.Run(window.Page, "ask(4, 'window.hold'); ask(5, 'window.closeNow')");
        await Desk.Until(window.Page, "answer(4)?.result === false && answer(5) !== undefined");
        await Task.Delay(Hasty);
        Assert.False(window.IsDisposed);
        Assert.Equal("1", await Desk.Run(window.Page, "told('window.closing').length"));
        Assert.Equal(1, window.User.Asked);
    });

    [WindowFact]
    public Task Minimized_it_comes_up_for_the_question_before_closing() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        await Desk.Run(window.Page, "atClose = ['window.hold']"); // and asks the user
        window.WindowState = FormWindowState.Maximized;
        window.WindowState = FormWindowState.Minimized;

        window.Close();
        await Desk.Until(window.Page, "answer(1000)?.result === true");

        Assert.Equal(FormWindowState.Maximized, window.WindowState);
    });

    [WindowFact]
    public Task It_says_what_its_own_save_warns_of() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, patience: Hasty);
        await window.OpenMap(desk.CopyOfMapWithoutUnits());
        await Desk.Run(window.Page, "ask(4, 'terrain.setRegion', { left: 0, bottom: 0, right: 64, top: 64, name: 'Drawn Here' })");
        await Desk.Until(window.Page, "answer(4)?.ok");
        await Desk.Run(window.Page, Hang);
        window.User.Edits = UnsavedEdits.Save;

        window.Close();
        await window.Closed();

        Assert.StartsWith("The map was saved, but ", Assert.Single(window.User.Heard));
    });

    [WindowFact]
    public Task It_saves_the_edits_itself_when_the_user_wants_that() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, patience: Hasty);
        var map = desk.CopyOfMap();
        var units = Path.Combine(map, "war3map.w3u");
        var before = File.ReadAllBytes(units);
        await window.OpenMap(map);
        await window.Edit();
        await Desk.Run(window.Page, Hang);
        window.User.Edits = UnsavedEdits.Save;

        // A save that fails keeps the window open, and the user hears why.
        File.WriteAllBytes(units, [.. before, 0]);
        window.Close();
        await Desk.Until(() => Task.FromResult(window.User.Heard.Count == 1), "the problem");
        Assert.Contains("changed on disk", window.User.Heard[0]);
        Assert.False(window.IsDisposed);

        File.WriteAllBytes(units, before);
        window.Close();
        await window.Closed();
        Assert.NotEqual(before, File.ReadAllBytes(units));
    });

    [WindowFact]
    public Task A_page_that_hangs_is_loaded_again_with_the_edits_once_the_user_has_waited_enough() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, wait: Hasty);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        await Desk.Run(window.Page, Hang);
        var asked = 0;
        window.User.LoadAgain = _ => ++asked == 3;

        window.Page.OnProcessFailed(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive);

        await Desk.Until(window.Page, "typeof heard === 'object' && !window.before");
        await Desk.Run(window.Page, "ask(1, 'map.current')");
        await Desk.Until(window.Page, "answer(1)?.result.state.dirty === true");
        Assert.Equal(3, asked);
        await Task.Delay(3 * Hasty);
        Assert.Equal(3, asked);
    });

    [WindowFact]
    public Task A_page_that_answers_while_the_user_is_asked_stays() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await Desk.Run(window.Page, "window.before = true; setTimeout(() => { const from = Date.now(); while (Date.now() - from < 500); })");
        var asked = 0;
        window.User.LoadAgain = answers =>
        {
            // The window goes on while a dialog is open, as it does here.
            asked++;
            while (!answers.IsCompleted)
            {
                Application.DoEvents();
            }

            return true;
        };

        window.Page.OnProcessFailed(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive);

        await Desk.Until(() => Task.FromResult(asked == 1), "the question");
        await Task.Delay(200);
        Assert.Equal("true", await Desk.Run(window.Page, "window.before"));
    });

    [WindowFact]
    public Task Without_a_page_the_user_loads_it_again_or_closes_the_window() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        var choices = new Queue<bool?>([true, false, false]);
        window.User.LoadGone = choices.Dequeue;

        await window.EndPage();
        await Desk.Until(window.Page, "typeof heard === 'object' && !window.before");
        Assert.Equal(2, choices.Count);
        Assert.Contains("three times", window.User.Heard[0]);
        Assert.Contains("still there", window.User.Heard[0]);

        // The user closes it, would rather keep the edits, is asked again, and lets them go.
        window.User.OnAsked = () => window.User.Edits = window.User.Asked == 1 ? UnsavedEdits.Keep : UnsavedEdits.Discard;
        await window.EndPage();
        await window.Closed();
        Assert.Empty(choices);
        Assert.Equal(2, window.User.Asked);
    });

    [WindowFact]
    public Task What_breaks_in_the_page_s_process_and_the_core_is_in_the_log() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        Assert.False(Directory.Exists(desk.Log));
        await Desk.Run(window.Page, "ask(4, 'window.scale', { percent: 33 })");
        await Desk.Until(window.Page, "answer(4)?.ok === false");
        await window.EndPage();
        await window.Closed();

        var log = File.ReadAllText(Path.Combine(desk.Log, ErrorLog.FileName));
        Assert.Contains("message window.scale", log);
        Assert.Contains("the browser", log);
        Assert.Contains("RenderProcessExited: ", log);
    });

    // The close closes the question that is open, and asks its own.
    [WindowFact]
    public Task A_close_while_the_user_is_asked_about_a_page_that_is_gone_takes_the_question_s_place() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        var asked = 0;
        window.User.LoadGone = () =>
        {
            if (++asked > 1)
            {
                return true;
            }

            window.Close();
            while (asked == 1)
            {
                Application.DoEvents();
            }

            return null;
        };

        await window.EndPage();

        await Desk.Until(window.Page, "typeof heard === 'object' && !window.before");
        await Task.Delay(Hasty);
        Assert.Equal((2, 1), (asked, window.User.Asked));
        Assert.False(window.IsDisposed);
    });

    [WindowFact]
    public Task It_closes_before_there_is_a_page() => Desk.Test(async desk =>
    {
        using var window = Desk.Show(new Window(desk));

        window.Close();
        await window.Closed();

        Assert.Equal(0, window.User.Asked);
    });

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint window, int message, nint w, nint l);

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, int message, nint w, nint l);

    /// <summary>
    /// The editor's window, which the test answers the questions of. Nobody sees it, even where it is on the screen because it is
    /// maximized.
    /// </summary>
    private sealed class Window : MainForm
    {
        public const string EditScript =
            "ask(3, 'objects.set', { kind: 'unit', id: 'hfoo', values: [{ field: 'uhpm', level: 0, value: '500' }] })";

        public Window(Desk desk, string? map = null, int patience = 3000, int wait = 30_000, string? browser = null)
            : this(desk, map, patience, wait, browser, new User())
        {
        }

        private Window(Desk desk, string? map, int patience, int wait, string? browser, User user)
            : base(
                new EditorHost
                {
                    SettingsFolder = desk.Settings,
                    Map = map,
                    GameExport = Path.Combine(Desk.FixtureOf("war3.w3mod"), "war3.w3mod"),
                    OpenPath = user.Open,
                    Log = new ErrorLog(desk.Log, "Moonwell Editor"),
                    Browser = browser,
                },
                desk.Source,
                user,
                patience,
                wait)
        {
            User = user;
            Opacity = 0;
        }

        public User User { get; }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var style = base.CreateParams;
                style.ExStyle |= Desk.Aside;
                return style;
            }
        }

        public static async Task<Window> Open(Desk desk, string? map = null, int patience = 3000, int wait = 30_000)
        {
            var window = Desk.Show(new Window(desk, map, patience, wait));
            await Desk.Until(window.Page, "typeof heard === 'object' && document.readyState === 'complete'");
            await Desk.Until(async () =>
            {
                await Desk.Run(window.Page, "heard.length = 0; ask(0, 'gameData.state')");
                await Desk.Until(window.Page, "answer(0) !== undefined");
                return await Desk.Run(window.Page, "answer(0).result.loaded") == "true";
            }, "the game's data");
            return window;
        }

        public async Task OpenMap(string map)
        {
            await Desk.Run(Page, $"ask(2, 'map.open', {{ path: {JsonSerializer.Serialize(map)}, discard: false }})");
            await Desk.Until(Page, "answer(2)?.ok");
        }

        public async Task Edit()
        {
            await Desk.Run(Page, EditScript);
            await Desk.Until(Page, "answer(3)?.ok");
        }

        /// <summary>Has the page's process end until the window gives it up.</summary>
        public async Task EndPage()
        {
            for (var end = 1; end <= 3; end++)
            {
                await Desk.Until(Page, "typeof heard === 'object' && !window.before");
                await Desk.Run(Page, "window.before = true");
                _ = Page.Browser!.CallDevToolsProtocolMethodAsync("Page.crash", "{}");
            }
        }

        /// <summary>What the window answers to a message with numbers.</summary>
        public nint Send(int message, int what, int[] numbers)
        {
            var given = Marshal.AllocHGlobal(numbers.Length * sizeof(int));
            Marshal.Copy(numbers, 0, given, numbers.Length);
            var answer = SendMessage(Handle, message, what, given);
            Marshal.FreeHGlobal(given);
            return answer;
        }

        /// <summary>Has the window on a screen of another scaling, for which Windows suggests a size.</summary>
        public void ComeTo(int dpi, int width, int height) =>
            Send(0x02E0, dpi << 16 | dpi, [Left, Top, Left + width, Top + height]); // WM_DPICHANGED

        public new Task Closed() => Desk.Until(() => Task.FromResult(IsDisposed), "the close");
    }

    /// <summary>The user, who answers what the window asks as the test says.</summary>
    private sealed class User : IQuestions
    {
        /// <summary>How often the user was asked about edits that are not saved.</summary>
        public int Asked { get; private set; }

        /// <summary>What the window told the user.</summary>
        public List<string> Heard { get; } = [];

        /// <summary>What was to open in another program of the user's.</summary>
        public List<string> Opened { get; } = [];

        public Action OnOpened { get; set; } = () => { };

        public Action OnAsked { get; set; } = () => { };

        public UnsavedEdits Edits { get; set; } = UnsavedEdits.Keep;

        public Func<Task, bool> LoadAgain { get; set; } = _ => false;

        public Func<bool?> LoadGone { get; set; } = () => false;

        public void Open(string path)
        {
            Opened.Add(path);
            OnOpened();
        }

        public UnsavedEdits AskUnsaved()
        {
            Asked++;
            OnAsked();
            return Edits;
        }

        public bool AskHanging(Task answers) => LoadAgain(answers);

        public bool? AskGone(string problem)
        {
            Heard.Add(problem);
            return LoadGone();
        }

        public void Tell(string problem) => Heard.Add(problem);
    }
}
