using System.Text;
using System.Text.Json;
using MoonwellEditor.Files;

namespace MoonwellEditor.Core.Tests;

/// <summary>An AI in the map, and the trigger that starts it.</summary>
public sealed class AiInMapTests
{
    [InstallFact]
    public async Task A_trigger_starts_an_AI_of_the_map_and_follows_it()
    {
        using var files = TempMap.OfInstall(InstallMaps.LostTemple);
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        var id = (await page.Ask("ai.create", new { race = "human" })).GetString()!;

        // The trigger offers its script.
        var melee = Tree(await page.Ask("triggers.tree")).First(item => item.GetProperty("kind").GetString() == "trigger").GetProperty("id").GetInt32();
        var action = (await page.Ask("triggers.addFunction", new
        {
            trigger = melee, place = new { }, kind = "action", name = "StartMeleeAI",
        })).GetString();
        var script = new { trigger = melee, path = action + "/p1" };
        var offered = Assert.Single((await page.Ask("triggers.choices", script)).GetProperty("files").EnumerateArray().Select(file => file.GetString()));
        Assert.Equal(@"war3mapImported\NewAI.ai", offered);
        await page.Ask("triggers.setParameter", new { script.trigger, script.path, kind = "value", value = offered });
        Assert.Equal(["Melee Initialization"], await Starters(offered!));

        // It follows the AI to another path.
        Assert.Equal(@"ais\Rush.wai", (await page.Ask("ai.setPath", new { id, path = "ais/Rush" })).GetString());
        Assert.Equal(["Melee Initialization"], await Starters(@"ais\Rush.ai"));
        await page.Ask("map.save");

        var saved = MapStore.Open(files.Map);
        Assert.Contains("\"ais\\\\Rush.ai\"", Encoding.UTF8.GetString(saved.Read("war3map.j")!), StringComparison.Ordinal);
        Assert.StartsWith("//==", Encoding.UTF8.GetString(saved.ReadImport(@"ais\Rush.ai")!), StringComparison.Ordinal);
        Assert.Subset(ImportList.Paths(saved.Read(ImportList.FileName)).ToHashSet(), new HashSet<string> { @"ais\Rush.ai", @"ais\Rush.wai" });

        async Task<string[]> Starters(string path) =>
        [
            .. (await page.Ask("imports.uses", new { paths = new[] { path } }))[0].GetProperty("uses").EnumerateArray()
                .Select(use => use.GetProperty("name").GetString()!),
        ];
    }

    private static IEnumerable<JsonElement> Tree(JsonElement tree) => tree.GetProperty("items").EnumerateArray();
}
