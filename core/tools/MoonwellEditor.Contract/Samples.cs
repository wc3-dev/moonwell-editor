using System.Text.Json;
using System.Text.Json.Nodes;
using MoonwellEditor.Core;

namespace MoonwellEditor.Contract;

/// <summary>
/// Real conversations between a page and the core, which the page's tests answer from. They are recorded with the small
/// export of the game's data and small maps, all in <c>tests/fixtures</c>.
/// </summary>
public static class Samples
{
    /// <summary>The path the samples' map has, wherever it was when they were recorded.</summary>
    private const string MapPath = @"C:\Maps\Sample";

    /// <summary>Each conversation's text by its name.</summary>
    /// <param name="root">The repository's folder.</param>
    public static async Task<IReadOnlyDictionary<string, string>> Record(string root) => new Dictionary<string, string>
    {
        ["edit-a-unit"] = await Conversation(root, "we-heavy", async page =>
        {
            await page.Ask("gameData.state");
            await page.Ask("map.current");
            await page.Ask("map.startup");
            await page.Ask("map.ask", new { archive = false });
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await LookAtTheMap(page);
            await Look();
            await page.Ask("objects.set", new { kind = "unit", id = "hfoo", field = "uhpm", level = 0, value = "lots" });
            await page.Ask("objects.set", new { kind = "unit", id = "hfoo", field = "uhpm", level = 0, value = "500" });
            await Look();
            await page.Ask("map.ask", new { archive = false });
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await page.Ask("map.undo");
            await Look();
            await page.Ask("map.undo");
            await page.Ask("map.redo");
            await Look();
            await page.Ask("map.save");

            // What a page asks again each time the version of its part has changed.
            async Task Look()
            {
                await page.Ask("objects.tree", new { kind = "unit" });
                await page.Ask("objects.object", new { kind = "unit", id = "hfoo" });
            }
        }),
        ["look-at-a-map"] = await Conversation(root, "small-terrain", async page =>
        {
            await page.Ask("gameData.state");
            await page.Ask("map.current");
            await page.Ask("map.startup");
            await page.Ask("map.open", new { path = MapPath, discard = false });
            await LookAtTheMap(page);
            await page.Load("/terrain/pathing", "");
        }),
    };

    // What the page a map opens on asks.
    private static async Task LookAtTheMap(Page page)
    {
        await page.Ask("terrain.scene", new { mode = "de" });
        await page.Load("/terrain/ground", "?number=1");
        await page.Ask("terrain.things", new { mode = "de" });
    }

    private static async Task<string> Conversation(string root, string fixture, Func<Page, Task> talk)
    {
        var fixtures = Path.Combine(root, "tests", "fixtures");
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Contract", Guid.NewGuid().ToString("N"));
        var map = Path.Combine(folder, "Sample");
        Directory.CreateDirectory(map);
        try
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(fixtures, fixture)))
            {
                File.Copy(file, Path.Combine(map, Path.GetFileName(file)));
            }

            var export = Path.Combine(fixtures, "mini-export", "war3.w3mod");
            using var core = new EditorCore(new EditorHost { CacheFolder = folder, GameExport = export });
            var page = new Page(core, map, export);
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
    private sealed class Page(EditorCore core, string map, string export)
    {
        private readonly List<string> _lines = [];

        public void Hear(string text)
        {
            lock (_lines)
            {
                _lines.Add(text);
            }
        }

        // The commands sent have the samples' path; the core is told the real one.
        public async Task Ask(string command, object? args = null)
        {
            var sent = JsonSerializer.SerializeToNode(args ?? new { })!;
            Hear(new JsonObject { ["command"] = command, ["args"] = sent.DeepClone() }.ToJsonString());
            var message = new JsonObject { ["id"] = 0, ["command"] = command, ["args"] = sent }.ToJsonString();
            var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            core.Receive(message.Replace(Json(MapPath), Json(map)), reply.SetResult);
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
            var text = string.Join(",\n", _lines.Select(line => "  " + JsonNode.Parse(line)!.ToJsonString()))
                .Replace(Json(map), Json(MapPath))
                .Replace(Json(export), Json(@"C:\Warcraft III"));
            text = System.Text.RegularExpressions.Regex.Replace(
                text, @"\d{4}-\d{2}-\d{2} \d{2}-\d{2}-\d{2}", "2026-12-23 12-00-00");
            return $"[\n{text}\n]\n";
        }

        private static string Json(string path) => JsonSerializer.Serialize(path)[1..^1];
    }
}
