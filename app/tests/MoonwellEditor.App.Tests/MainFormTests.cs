using System.Text.Json;
using MoonwellEditor.Core;

namespace MoonwellEditor.App.Tests;

/// <summary>The whole window with the real core, and a page of the tests' own.</summary>
public sealed class MainFormTests
{
    private const string Footman = """{ kind: "unit", id: "hfoo", field: "uhpm", level: 0, value: "500" }""";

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
    public Task It_closes_at_once_with_nothing_unsaved() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());

        window.Close();
        await window.WaitForClose(true);

        Assert.Equal(0, window.Asked);
    });

    [WindowFact]
    public Task It_asks_before_edits_are_lost() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());
        await Desk.Run(window.Page, $"ask(3, 'objects.set', {Footman})");
        await Desk.Until(window.Page, "answer(3)?.ok");

        window.Close();
        await window.WaitForClose(false);
        Assert.Equal(1, window.Asked);

        window.MayLoseEdits = true;
        window.Close();
        await window.WaitForClose(true);
        Assert.Equal(2, window.Asked);
    });

    [WindowFact]
    public Task What_is_typed_counts_as_an_edit() => Desk.Test(async desk =>
    {
        using var window = await Window.Open(desk);
        await window.OpenMap(desk.CopyOfMap());
        await Desk.Run(window.Page, $"typed = JSON.stringify({{ id: 3, command: 'objects.set', args: {Footman} }})");

        window.Close();
        window.Close();
        await window.WaitForClose(false);

        Assert.Equal(1, window.Asked);
        await Desk.Until(window.Page, "answer(3)?.ok");
    });

    /// <summary>The editor's window, which the test answers the question of.</summary>
    private sealed class Window : MainForm
    {
        private readonly Answer _answer;

        private Window(EditorHost host, PageSource source, Answer answer)
            : base(host, source, answer.Ask) => _answer = answer;

        public int Asked => _answer.Asked;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool MayLoseEdits
        {
            get => _answer.Yes;
            set => _answer.Yes = value;
        }

        protected override bool ShowWithoutActivation => true;

        public static async Task<Window> Open(Desk desk, string? map = null)
        {
            var host = new EditorHost { Map = map, GameExport = Path.Combine(Desk.FixtureOf("war3.w3mod"), "war3.w3mod") };
            var window = Desk.Show(new Window(host, desk.Source, new Answer()));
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

        /// <summary>Waits until the window has closed, or has asked and stayed.</summary>
        public Task WaitForClose(bool closed) => Desk.Until(
            () => Task.FromResult(closed ? IsDisposed : _answer.Asked > 0 && !IsDisposed), closed ? "the close" : "the question");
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
