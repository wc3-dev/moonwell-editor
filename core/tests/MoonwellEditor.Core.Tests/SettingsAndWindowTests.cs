using System.Text.Json;
using MoonwellEditor.Settings;

namespace MoonwellEditor.Core.Tests;

/// <summary>What the settings and the window change in the core, by the messages a page sends.</summary>
public sealed class SettingsAndWindowTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(20);

    [Fact]
    public async Task The_settings_answer_while_the_map_waits_for_the_game()
    {
        using var page = new Page();   // the game's data is not loaded yet

        Assert.Equal(JsonValueKind.Null, (await page.Ask("settings.files")).GetProperty("settings").ValueKind);
        Assert.False(page.Core.Subjects.Single(subject => subject.Name == "settings").TouchesMap);
        Assert.False(page.Core.Subjects.Single(subject => subject.Name == "window").TouchesMap);
    }

    [Fact]
    public async Task An_opened_map_is_remembered_and_opens_first_when_the_user_wants_that()
    {
        using var older = TempMap.Of("we-3.0");
        using var newer = TempMap.Of("we-3.0");
        var host = Page.OfExport;
        using var page = new Page(host);
        await page.Core.Start();
        Assert.Equal(JsonValueKind.Null, (await page.Ask("map.startup")).ValueKind);
        await page.Ask("map.open", new { path = older.Map });
        await page.Ask("map.open", new { path = newer.Map });
        Assert.Equal([newer.Map, older.Map], await RecentMaps(page));

        Assert.Null(await First(host));
        await page.Ask("settings.write", new { file = "settings.json", text = "{ \"editor.reopenLastMap\": true }" });
        Assert.Equal(newer.Map, await First(host));
        Assert.Equal(older.Map, await First(host with { Map = older.Map }));   // the one it was started with comes before

        // Only the last one, and only while it is there.
        Directory.Delete(newer.Map, true);
        Assert.Null(await First(host));
    }

    // So that it is opened from the list, which says where it is, and not taken off as one that is gone.
    [Fact]
    public async Task A_map_counts_as_there_while_a_cut_off_save_has_it_under_another_name()
    {
        using var files = TempMap.OfArchive();
        var host = Page.OfExport;
        using var page = new Page(host);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("settings.write", new { file = "settings.json", text = "{ \"editor.reopenLastMap\": true }" });
        File.Move(files.Map, files.Map + ".replacing");

        var recent = Assert.Single((await page.Ask("settings.recentMaps")).EnumerateArray());
        Assert.True(recent.GetProperty("found").GetBoolean());
        Assert.True(recent.GetProperty("archive").GetBoolean());
        Assert.Equal(files.Map, await First(host));

        File.Delete(files.Map + ".replacing");
        Assert.False(Assert.Single((await page.Ask("settings.recentMaps")).EnumerateArray()).GetProperty("found").GetBoolean());
    }

    [Fact]
    public async Task A_map_opens_when_it_cannot_be_remembered()
    {
        using var files = TempMap.Of("we-3.0");
        var host = Page.OfExport;
        Directory.CreateDirectory(host.SettingsFolder);
        var state = Path.Combine(host.SettingsFolder, "state.json");
        File.WriteAllText(state, "{}");
        using var page = new Page(host);
        await page.Core.Start();
        using (new FileStream(state, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await page.Ask("map.open", new { path = files.Map });
        }

        Assert.Empty(await RecentMaps(page));
    }

    [Fact]
    public async Task The_game_is_loaded_from_the_folder_in_the_settings_and_again_when_that_changes()
    {
        using var first = TempMap.Of(null);
        using var second = TempMap.Of(null);
        var host = Page.OfInstall;
        Put(host, "settings.json", $$"""{ "game.folder": {{JsonSerializer.Serialize(first.Folder)}} }""");
        using var page = new Page(host);
        await page.Core.Start();
        Assert.Equal(first.Folder, await GameFolder(page));   // it has no game, which the page is told

        Put(host, "settings.json", $$"""{ "game.folder": {{JsonSerializer.Serialize(second.Folder + "\\")}} }""");

        // The version goes up when a load starts and again when it ends.
        await Until(async () => await GameFolder(page) == second.Folder + "\\" && await HasFailed(page));
        var version = await Version(page);

        // The same folder in other letters is no other folder.
        Put(host, "settings.json", $$"""{ "game.folder": {{JsonSerializer.Serialize(second.Folder.ToUpperInvariant())}} }""");
        await Task.Delay(500);
        Assert.Equal(version, await Version(page));
    }

    [Fact]
    public async Task A_folder_without_the_game_takes_nothing_from_the_open_map()
    {
        using var files = TempMap.Of("we-3.0");
        using var wrong = TempMap.Of(null);
        using var page = new Page(Page.OfExport with { Dialogs = new Answers(wrong.Folder) });
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var good = await GameFolder(page);

        // It says at once which folder loads, and goes on with the data that it has.
        var asked = await page.Ask("gameData.choose");
        Assert.Equal((good, wrong.Folder), (asked.GetProperty("folder").GetString(), asked.GetProperty("next").GetString()));
        await Until(() => HasFailed(page));

        var state = await page.Ask("gameData.state");
        Assert.True(state.GetProperty("loaded").GetBoolean());
        Assert.Equal((good, wrong.Folder), (state.GetProperty("folder").GetString(), state.GetProperty("next").GetString()));
        await page.Ask("gameData.choices");
        Assert.Empty(page.Heard("map.otherGame"));
        var copy = Path.Combine(files.Root, "Copy");
        Assert.Equal(copy, (await page.Ask("map.saveAs", new { path = copy })).GetProperty("map").GetProperty("path").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_open_map_is_read_again_for_the_game_that_was_chosen(bool dirty)
    {
        // In the other game the Footman has another name.
        using var other = TempMap.Of(null);
        var from = Fixtures.PathOf("mini-export/war3.w3mod");
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(other.Folder, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }

        var names = Path.Combine(other.Folder, "_locales/enus.w3mod/units/humanunitstrings.txt");
        File.WriteAllText(names, File.ReadAllText(names).Replace("Name=Footman", "Name=Recruit"));
        using var files = TempMap.Of("we-3.0");
        using var page = new Page(Page.OfExport with { Dialogs = new Answers(other.Folder) });
        await page.Core.Start();
        var campaign = Path.Combine(files.Root, "Saga.w3n");
        await page.Ask("newMap.campaign", new { path = campaign });
        await page.Ask("map.open", new { path = campaign });
        await page.Ask("map.open", new { path = files.Map });
        if (dirty)
        {
            await page.Ask("objects.set", new { kind = "unit", id = "hfoo", values = new[] { new { field = "uhpm", level = 0, value = "9" } } });
        }

        await page.Ask("gameData.choose");
        List<JsonElement> heard = [];
        await Until(() => Task.FromResult((heard = page.Heard("map.otherGame")).Count > 0));
        Assert.Equal(other.Folder, await GameFolder(page));

        // One with edits goes on as it was until the page has it read again.
        var told = Assert.Single(heard).GetProperty("map");
        Assert.Equal(dirty ? "Footman" : "Recruit", await Footman());
        if (dirty)
        {
            Assert.Equal(JsonValueKind.Null, told.ValueKind);
            Assert.True((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
            await page.Ask("map.save");
            await page.Ask("map.reload");
            Assert.Equal("Recruit", await Footman());
        }
        else
        {
            var now = await page.Ask("map.current");
            Assert.Equal(now.GetProperty("map").GetRawText(), told.GetProperty("map").GetRawText());
            Assert.Equal(now.GetProperty("state").GetRawText(), told.GetProperty("state").GetRawText());
        }

        // The campaign beside it is read again once it shows.
        var shown = await page.Ask("map.show", new { campaign = true });
        Assert.Equal(campaign, shown.GetProperty("readAgain").GetProperty("map").GetProperty("path").GetString());
        Assert.Equal("Recruit", await Footman());

        async Task<string?> Footman() =>
            (await page.Ask("objects.object", new { kind = "unit", id = "hfoo" })).GetProperty("name").GetString();
    }

    [Fact]
    public async Task A_folder_with_a_slash_at_its_end_is_the_same_recent_map()
    {
        using var files = TempMap.Of("we-3.0");
        using var page = new Page();
        await page.Core.Start();

        await page.Ask("map.open", new { path = files.Map });
        await page.Ask("map.open", new { path = files.Map + Path.DirectorySeparatorChar });

        Assert.Equal([files.Map], await RecentMaps(page));
    }

    [Fact]
    public async Task A_game_folder_the_program_gave_comes_before_the_settings()
    {
        using var given = TempMap.Of(null);
        using var other = TempMap.Of(null);
        var host = Page.OfInstall with { GameFolder = given.Folder };
        Put(host, "settings.json", $$"""{ "game.folder": {{JsonSerializer.Serialize(other.Folder)}} }""");
        using var page = new Page(host);
        await page.Core.Start();

        Put(host, "settings.json", "{}");
        await Task.Delay(500);

        Assert.Equal(given.Folder, await GameFolder(page));
    }

    [Fact]
    public void The_window_starts_as_the_page_looked_last()
    {
        var host = Page.OfExport;
        using (var first = new Page(host))
        {
            Assert.Equal(new WindowLook(SettingsRules.DefaultColors, 100), first.Core.LastLook);
            Put(host, "settings.json", """{ "appearance.uiScale": 120 }""");
            Put(host, "state.json", """
                { "lastTheme": { "vars": { "--background-gutter": "#e1e1e1", "--border-normal": "#d1d1d1" } } }
                """);

            Assert.Equal(new WindowLook(new("#e1e1e1", "#d1d1d1"), 120), first.Core.LastLook);
        }
    }

    [Fact]
    public async Task The_page_works_the_window()
    {
        var window = new FakeWindow();
        using var page = new Page(Page.OfExport with { Window = window });
        Assert.False((await page.Ask("window.state")).GetProperty("maximized").GetBoolean());

        await page.Ask("window.painted");
        await page.Ask("window.maximize");
        Assert.True(Assert.Single(page.Heard("window.changed")).GetProperty("maximized").GetBoolean());
        await page.Ask("window.minimize");
        await page.Ask("window.scale", new { percent = 120 });
        await page.Ask("window.colors", new { gutter = "#e1e1e1", border = "#d1d1d1" });
        await page.Ask("window.close");
        Assert.Equal("{}", Assert.Single(page.Heard("window.closing")).GetRawText());
        await page.Ask("window.hold");
        await page.Ask("window.closeNow");

        Assert.Equal(
            ["show", "maximize", "minimize", "120%", "#e1e1e1 #d1d1d1", "close", "hold", "closeNow"], window.Did);
    }

    [Fact]
    public async Task A_size_or_colour_that_no_window_can_have_does_not_reach_it()
    {
        var window = new FakeWindow();
        using var page = new Page(Page.OfExport with { Window = window });

        Assert.Equal("failed", await page.Refused("window.scale", new { percent = 0 }));
        Assert.Equal("failed", await page.Refused("window.colors", new { gutter = "red", border = "#d1d1d1" }));

        Assert.Empty(window.Did);
    }

    [Fact]
    public async Task Without_a_window_there_is_no_state_and_the_program_says_what_it_is()
    {
        using var page = new Page(Page.OfExport with { Version = "1.2.3", Browser = "143.0.1" });

        Assert.Equal(JsonValueKind.Null, (await page.Ask("window.state")).ValueKind);
        await page.Ask("window.minimize");
        var about = await page.Ask("window.about");
        Assert.Equal("1.2.3", about.GetProperty("version").GetString());
        Assert.Equal("143.0.1", about.GetProperty("browser").GetString());
        Assert.Equal(Environment.Version.ToString(), about.GetProperty("dotNet").GetString());
    }

    private static void Put(EditorHost host, string file, string text)
    {
        Directory.CreateDirectory(host.SettingsFolder);
        File.WriteAllText(Path.Combine(host.SettingsFolder, file), text);
    }

    // The map a core started on the host's folder opens first.
    private static async Task<string?> First(EditorHost host)
    {
        using var core = new EditorCore(host);
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        core.Receive("""{"id":1,"command":"map.startup"}""", reply.SetResult);
        return JsonDocument.Parse(await reply.Task.WaitAsync(Soon)).RootElement.GetProperty("result").GetString();
    }

    private static async Task<List<string?>> RecentMaps(Page page) =>
        [.. (await page.Ask("settings.recentMaps")).EnumerateArray().Select(map => map.GetProperty("path").GetString())];

    private static async Task<string?> GameFolder(Page page) =>
        (await page.Ask("gameData.state")).GetProperty("folder").GetString();

    private static async Task<bool> HasFailed(Page page) =>
        (await page.Ask("gameData.state")).GetProperty("error").ValueKind == JsonValueKind.String;

    private static async Task<int> Version(Page page) => (await page.Ask("gameData.state")).GetProperty("version").GetInt32();

    private static async Task Until(Func<Task<bool>> holds)
    {
        for (var late = DateTime.UtcNow + Soon; !await holds(); await Task.Delay(20))
        {
            Assert.True(DateTime.UtcNow < late, "It did not happen in time.");
        }
    }

    /// <summary>A window that writes down what it is told.</summary>
    private sealed class FakeWindow : IWindow
    {
        public event Action? Changed;

        public event Action? Closing;

        public List<string> Did { get; } = [];

        public bool Maximized { get; private set; }

        public void ShowPage() => Did.Add("show");

        public void Minimize() => Did.Add("minimize");

        public void ToggleMaximized()
        {
            Did.Add("maximize");
            Maximized = !Maximized;
            Changed?.Invoke();
        }

        public void Close()
        {
            Did.Add("close");
            Closing?.Invoke();
        }

        public void SetScale(int percent) => Did.Add($"{percent}%");

        public void SetColors(WindowColors colors) => Did.Add($"{colors.Gutter} {colors.Border}");

        public bool Hold()
        {
            Did.Add("hold");
            return true;
        }

        public void CloseNow() => Did.Add("closeNow");
    }
}
