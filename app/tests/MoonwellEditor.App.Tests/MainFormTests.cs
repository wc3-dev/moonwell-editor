using System.Text.Json;
using MoonwellEditor.Core;

namespace MoonwellEditor.App.Tests;

/// <summary>The whole window with the real core, and a page of the tests' own.</summary>
public sealed class MainFormTests
{
    // A page that says nothing is given up on this soon, in milliseconds.
    private const int Hasty = 200;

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

    [WindowFact]
    public Task It_closes_when_the_page_says_so() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();

        await Desk.Run(window.Page, "ask(4, 'window.close')"); // its close button
        await window.Closed();

        Assert.Equal(0, window.Asked); // that is the page's to do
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
        Assert.Equal(0, window.Asked);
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

        Assert.Equal(0, window.Asked);
    });

    [WindowFact]
    public Task It_asks_the_user_itself_when_the_page_does_not() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk, patience: Hasty);
        await window.OpenMap(desk.CopyOfMap());
        await window.Edit();
        await Desk.Run(window.Page, "atClose = []");

        window.Close();
        await Desk.Until(() => Task.FromResult(window.Asked == 1), "the question");
        Assert.False(window.IsDisposed);

        window.MayLoseEdits = true;
        window.Close();
        await window.Closed();
        Assert.Equal(2, window.Asked);
    });

    [WindowFact]
    public Task It_closes_before_there_is_a_page() => Desk.Test(async desk =>
    {
        using var window = Desk.Show(new Window(desk));

        window.Close();
        await window.Closed();

        Assert.Equal(0, window.Asked);
    });

    /// <summary>
    /// The editor's window, which the test answers the question of. Nobody sees it, even where it is on the screen because it is
    /// maximized.
    /// </summary>
    private sealed class Window : MainForm
    {
        public const string EditScript =
            "ask(3, 'objects.set', { kind: 'unit', id: 'hfoo', values: [{ field: 'uhpm', level: 0, value: '500' }] })";

        private readonly Answer _answer;

        public Window(Desk desk, string? map = null, int patience = 3000)
            : this(desk, map, patience, new Answer())
        {
        }

        private Window(Desk desk, string? map, int patience, Answer answer)
            : base(
                new EditorHost
                {
                    SettingsFolder = desk.Settings,
                    Map = map,
                    GameExport = Path.Combine(Desk.FixtureOf("war3.w3mod"), "war3.w3mod"),
                },
                desk.Source,
                answer.Ask,
                patience)
        {
            _answer = answer;
            Opacity = 0;
        }

        public int Asked => _answer.Asked;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool MayLoseEdits
        {
            get => _answer.Yes;
            set => _answer.Yes = value;
        }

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

        public static async Task<Window> Open(Desk desk, string? map = null, int patience = 3000)
        {
            var window = Desk.Show(new Window(desk, map, patience));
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

        public new Task Closed() => Desk.Until(() => Task.FromResult(IsDisposed), "the close");
    }

    private sealed class Answer
    {
        public int Asked { get; private set; }

        public bool Yes { get; set; }

        public bool Ask()
        {
            Asked++;
            return Yes;
        }
    }
}
