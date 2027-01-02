using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MoonwellEditor.Core;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;

namespace MoonwellEditor.Contract;

/// <summary>
/// Real conversations between a page and the core, which the page's tests answer from. They are recorded with the small
/// export of the game's data and small maps, all in <c>tests/fixtures</c>.
/// </summary>
public static class Samples
{
    /// <summary>The folder the samples' maps are in, wherever they were when they were recorded.</summary>
    private const string Maps = @"C:\Maps";
    private const string MapPath = Maps + @"\Sample";
    private const string CampaignPath = Maps + @"\Saga.w3n";
    private const string OtherMap = Maps + @"\One.w3x";

    // The same for the settings, and for a map that was opened once and is gone.
    private const string SettingsPath = @"C:\Users\name\.moonwell";
    private const string GoneMap = @"C:\Maps\Gone.w3x";

    /// <summary>Each conversation's text by its name.</summary>
    /// <param name="root">The repository's folder.</param>
    public static async Task<IReadOnlyDictionary<string, string>> Record(string root) => new Dictionary<string, string>
    {
        ["start"] = await Conversation(root, "we-heavy", "settings", Start),
        ["edit-a-unit"] = await Conversation(root, "we-heavy", null, async page =>
        {
            await Start(page);
            await page.Ask("map.ask", new { kind = "folder" });
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await LookAtTheMap(page);
            await page.Ask("gameData.choices");
            await Look();
            await page.Ask("objects.set", Life("lots"));
            await page.Ask("objects.set", Life("500"));
            await Look();
            await page.Ask("map.ask", new { kind = "folder" });
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await page.Ask("map.undo");
            await Look();
            await page.Ask("map.undo");
            await page.Ask("map.redo");
            await Look();
            await page.Ask("terrain.minimapIsOld");
            await page.Ask("map.save");

            // What a page asks again each time the version of its part has changed.
            async Task Look()
            {
                await page.Ask("objects.tree", new { kind = "unit" });
                await page.Ask("objects.object", new { kind = "unit", id = "hfoo" });
                await page.Ask("objects.usedBy", new { kind = "unit", id = "hfoo" });
                await page.Ask("objects.tree", new { kind = "ability" });
            }
        }),
        ["make-an-object"] = await Conversation(root, "we-heavy", null, async page =>
        {
            await Start(page);
            await page.Ask("map.ask", new { kind = "folder" });
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await LookAtTheMap(page);
            await page.Ask("gameData.choices");
            foreach (var kind in new[] { "unit", "item", "destructable", "doodad", "ability", "buff", "upgrade" })
            {
                await page.Ask("objects.tree", new { kind });
            }

            var paladin = new { kind = "unit", id = "Hpal" };
            await page.Ask("objects.object", paladin);
            await page.Ask("objects.usedBy", paladin);
            await page.Ask("objects.object", new { kind = "ability", id = "AHhb" });
            await page.Ask("objects.usedBy", new { kind = "ability", id = "AHhb" });
            await page.Ask("objects.nextId", paladin);
            await page.Ask("objects.create", new { kind = "unit", baseId = "Hpal", id = "hfoo" });
            var made = new { kind = "unit", id = "H00X" };
            await page.Ask("objects.create", new { made.kind, baseId = "Hpal", made.id });
            await Look();
            await page.Ask("objects.delete", made);
            await Look();

            // The page asks for the object that shows, which is the other one just before and after the change.
            async Task Look()
            {
                foreach (var kind in new[] { "unit", "ability", "upgrade" })
                {
                    await page.Ask("objects.tree", new { kind });
                }

                foreach (var hero in new[] { paladin, made })
                {
                    await page.Ask("objects.object", hero);
                    await page.Ask("objects.usedBy", hero);
                }
            }
        }),
        ["look-at-a-map"] = await Conversation(root, "small-terrain", null, async page =>
        {
            await Start(page);
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await LookAtTheMap(page);
            await page.Load("/terrain/pathing", "");
        }),
        ["edit-the-terrain"] = await Conversation(root, "small-terrain", null, async page =>
        {
            await Start(page);
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await LookAtTheMap(page);
            await page.Ask("terrain.palette", new { mode = "de" });
            await page.Ask("terrain.players");
            // Raises the ground by 64 units.
            var brush = new { shape = "circle", size = 2, strength = 5 };
            object Raise(int stroke) => new { stroke, tool = "raise", points = new[] { new { x = 0, y = 0 } }, brush };
            await page.Ask("terrain.stroke", Raise(1));
            await page.Ask("terrain.changes", new { since = 0, mode = "de" });
            await page.Ask("terrain.stroke", Raise(2));
            await page.Ask("terrain.changes", new { since = 1, mode = "de" });
            await page.Ask("terrain.stroke", new { stroke = 3, tool = "cliffUp", points = new[] { new { x = 256, y = 0 } }, brush });
            await page.Ask("terrain.changes", new { since = 2, mode = "de" });
            await page.Ask("map.undo");
            await page.Ask("terrain.changes", new { since = 3, mode = "de" });
            await page.Ask("terrain.place", new
            {
                kind = "startLocation", typeId = "sloc", owner = 1, spots = new[] { new { x = 128, y = 128 } },
            });
            await page.Ask("terrain.changes", new { since = 4, mode = "de" });
            await page.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 256, top = 128 });
            await page.Ask("terrain.changes", new { since = 5, mode = "de" });
            await page.Ask("terrain.properties", new { numbers = new[] { 999 } });
            await page.Ask("terrain.minimapIsOld");
            await page.Ask("map.save");
        }),
        ["edit-a-campaign"] = await Conversation(root, "small-terrain", null, async page =>
        {
            await Start(page);
            await page.Ask("map.ask", new { kind = "folder" });
            await page.Ask("map.open", new { path = CampaignPath, discard = false });
            await page.Ask("imports.list");
            await page.Ask("campaign.view");
            await page.Ask("campaign.addMaps", new { files = (string[]?)null });
            await page.Ask("campaign.addMaps", new { files = new[] { OtherMap } });
            await page.Ask("campaign.view");
            await page.Ask("campaign.addButton", new { map = "One.w3x" });
            await page.Ask("campaign.view");
            await page.Ask("campaign.setButton", new { button = 0, title = "The Pass" });
            await page.Ask("campaign.view");
            await page.Ask("campaign.setButton", new { button = 0, cinematic = true });
            await page.Ask("campaign.view");
            await page.Ask("map.save");
            await page.Ask("campaign.view");
        }),
        ["set-up-a-map"] = await Conversation(root, "small-terrain", null, async page =>
        {
            await Start(page);
            await page.Ask("map.ask", new { kind = "folder" });
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await LookAtTheMap(page);
            await LookAtTheTypes(page);
            await page.Ask("mapSettings.sheet", new { sheet = "description" });
            await page.Ask("mapSettings.set", new { sheet = "description", values = new[] { new { field = "name", level = 0, value = "The Pass" } } });
            await LookAgain(since: 0);
            await page.Ask("mapSettings.players");
            await page.Ask("mapSettings.setPlayers", new { players = new[] { new { number = 0, controller = "user" } } });
            await LookAgain(since: 1);
            await page.Ask("mapSettings.players");

            // The map that is drawn behind the settings is asked for too, as its tileset is one of them.
            async Task LookAgain(int since)
            {
                await page.Ask("mapSettings.sheet", new { sheet = "description" });
                await page.Ask("terrain.changes", new { since, mode = "de" });
                await page.Ask("terrain.tables");
            }
        }),
        ["join-terrain"] = await Conversation(root, "small-terrain", null, async page =>
        {
            await Start(page);
            await page.Ask("map.ask", new { kind = "folder" });
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await LookAtTheMap(page);
            await LookAtTheTypes(page);
            await page.Ask("terrain.piece");
            await page.Ask("newMap.askPieces", new { folder = false });
            await page.Ask("newMap.piece", new { path = OtherMap });
            var part = new { left = 6, bottom = 4, right = 58, top = 56 };

            // Refused, as the small export has no tables of tiles.
            await page.Ask("terrain.composite", new
            {
                pieces = new[] { new { path = OtherMap, part, left = 0, bottom = 11, turns = 0, mirrored = false, levels = 0, imports = true } },
                left = 0, bottom = 0, doodads = true, blend = 4,
            });
            await page.Ask("terrain.changes", new { since = 0, mode = "de" });
            await page.Ask("terrain.tables");
        }),
    };

    private static object Life(string value) =>
        new { kind = "unit", id = "hfoo", values = new[] { new { field = "uhpm", level = 0, value } } };

    // What a page asks before anything is open.
    private static async Task Start(Page page)
    {
        await page.Ask("settings.files");
        await page.Ask("terminal.closeAll");
        await page.Ask("window.state");
        await page.Ask("window.about");
        await page.Ask("updates.look");
        await page.Ask("gameData.state");
        await page.Ask("map.current");
        await page.Ask("settings.recentMaps");
        await page.Ask("map.startup");
        await page.Ask("play.state");
    }

    // What the page a map opens on asks.
    private static async Task LookAtTheMap(Page page)
    {
        await page.Ask("imports.list");
        await page.Ask("terrain.scene", new { mode = "de" });
        await page.Load("/terrain/ground", "?number=1");
        await page.Load("/terrain/things", "?number=1");
        await page.Ask("terrain.things", new { mode = "de" });
        await page.Ask("terrain.tables");
    }

    // What can be placed, which that page lists.
    private static async Task LookAtTheTypes(Page page)
    {
        foreach (var kind in new[] { "unit", "item", "destructable", "doodad" })
        {
            await page.Ask("objects.tree", new { kind });
        }
    }

    // The settings are a copy of a fixture's, or none at all.
    private static async Task<string> Conversation(string root, string fixture, string? settings, Func<Page, Task> talk)
    {
        var fixtures = Path.Combine(root, "tests", "fixtures");
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Contract", Guid.NewGuid().ToString("N"));
        var map = Path.Combine(folder, "Sample");
        var home = Path.Combine(folder, ".moonwell");
        Directory.CreateDirectory(map);
        try
        {
            if (settings != null)
            {
                Directory.CreateDirectory(Path.Combine(home, "themes"));
                foreach (var file in new[] { "settings.json", "hotkeys.json", "themes/mine.json" })
                {
                    File.Copy(Path.Combine(fixtures, settings, file), Path.Combine(home, file));
                }

                var state = JsonSerializer.Serialize(new { recentMaps = new[] { map, GoneMap } });
                File.WriteAllText(Path.Combine(home, "state.json"), state);
            }

            CampaignFile.Make(Path.Combine(folder, Path.GetFileName(CampaignPath)));
            File.WriteAllBytes(Path.Combine(folder, Path.GetFileName(OtherMap)), BlankMap.Bytes(lua: true));
            foreach (var file in Directory.EnumerateFiles(Path.Combine(fixtures, fixture)))
            {
                File.Copy(file, Path.Combine(map, Path.GetFileName(file)));
            }

            var export = Path.Combine(fixtures, "mini-export", "war3.w3mod");
            using var core = new EditorCore(new EditorHost
            {
                SettingsFolder = home,
                CacheFolder = folder,
                GameExport = export,
                Version = "0.1.0",
                Browser = "143.0.3650.80",
            });
            var page = new Page(core, folder, new Dictionary<string, string>
            {
                [home] = SettingsPath,
                [export] = @"C:\Warcraft III",
                [folder] = Maps,
            });
            core.Told += page.Hear;
            await core.Start();
            await talk(page);
            return page.Text();
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>The page's end of a conversation, which writes down both.</summary>
    /// <param name="core">The core.</param>
    /// <param name="folder">The real path of the samples' folder.</param>
    /// <param name="paths">The path to write in place of each real one.</param>
    private sealed class Page(EditorCore core, string folder, IReadOnlyDictionary<string, string> paths)
    {
        private readonly List<string> _lines = [];

        public void Hear(string text)
        {
            lock (_lines)
            {
                _lines.Add(text);
            }
        }

        // The commands sent have the samples' paths; the core is told the real ones.
        public async Task Ask(string command, object? args = null)
        {
            var sent = JsonSerializer.SerializeToNode(args ?? new { })!;
            Hear(new JsonObject { ["command"] = command, ["args"] = sent.DeepClone() }.ToJsonString());
            var message = new JsonObject { ["id"] = 0, ["command"] = command, ["args"] = sent }.ToJsonString();
            var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            core.Receive(message.Replace(Json(Maps), Json(folder)), reply.SetResult);
            var answer = JsonNode.Parse(await reply.Task)!.AsObject();
            answer.Remove("id");
            Hear(answer.ToJsonString());
        }

        // A file the page loads by address, its bytes in base 64.
        public async Task Load(string file, string query)
        {
            var found = await core.File(file, query) ?? throw new InvalidOperationException($"There is no {file}{query}.");
            Hear(new JsonObject
            {
                ["file"] = file,
                ["query"] = query,
                ["type"] = found.Type,
                ["bytes"] = Convert.ToBase64String(found.Bytes),
            }.ToJsonString());
        }

        /// <summary>One line for each message, in the order they came, with nothing of this computer in them.</summary>
        public string Text()
        {
            var text = string.Join(",\n", _lines.Select(line => "  " + JsonNode.Parse(line)!.ToJsonString()));
            foreach (var (real, path) in paths)
            {
                // A file's text that is JSON itself has it written twice over.
                text = text.Replace(Json(Json(real)), Json(Json(path))).Replace(Json(real), Json(path));
            }

            text = Regex.Replace(text, @"\d{4}-\d{2}-\d{2} \d{2}-\d{2}-\d{2}", "2026-12-23 12-00-00");
            text = Regex.Replace(text, "(?<=\"dotNet\":\")[^\"]+", "10.0.1");
            return $"[\n{text}\n]\n";
        }

        private static string Json(string path) => JsonSerializer.Serialize(path)[1..^1];
    }
}
