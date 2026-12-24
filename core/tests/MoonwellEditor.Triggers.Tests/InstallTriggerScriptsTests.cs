using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Info;
using Xunit.Abstractions;

namespace MoonwellEditor.Triggers.Tests;

/// <summary>What is written for the triggers of the install's maps, compared with the scripts World Editor wrote for them.</summary>
public sealed partial class InstallTriggerScriptsTests(ITestOutputHelper output)
{
    // Skibi's Castle TD has an action with hidden children left from a function it was changed from: World Editor writes a
    // helper for them that nothing uses.
    [InstallFact]
    public void A_jass_map_that_was_not_edited_gets_its_own_script_back()
    {
        var (maps, differ) = Compare(InstallMaps.All.Select(map => (map, InstallMaps.Open(map))), ScriptLanguage.Jass);

        Assert.True(maps > 200);
        Assert.Equal(["Maps/FrozenThrone/Scenario/(10)Skibi'sCastleTD.w3x"], differ);
    }

    // The maps with the most triggers there are, from World Editor 1.32 to 3.0. The Reforged ones that differ have helpers as
    // in Skibi's Castle TD. Of the others Orc01 has a comment without a text, which World Editor writes as "ERROR", Undead06 an
    // ability the game has another of now, and OrcX02 names destructables, which nothing here knows.
    [InstallFact]
    public void A_campaign_map_that_was_not_edited_gets_its_own_script_back()
    {
        string[] known =
        [
            "Classic/ROC/Orc01", "Classic/ROC/Undead06", "Classic/TFT/OrcX02", "Reforged/ROC/Undead02", "Reforged/TFT/NightElfX02",
            "Reforged/TFT/NightElfX05", "Reforged/TFT/NightElfX07", "Reforged/TFT/NightElfX08", "Reforged/TFT/UndeadX03",
            "Reforged/TFT/UndeadX04", "Reforged/TFT/UndeadX05", "Reforged/TFT/UndeadX06",
        ];

        var (maps, differ) = Compare(InstallMaps.Campaigns.Select(map => (map, InstallMaps.Open(map))), ScriptLanguage.Jass);

        Assert.True(maps > 60);
        Assert.Empty(differ.Select(map => Path.ChangeExtension(map, null)["Campaign/".Length..]).Except(known));
    }

    // The install's Lua maps use few of the functions. A folder named by MOONWELL_LUA_MAPS has more to compare: maps with many
    // triggers, saved as Lua by World Editor.
    [InstallFact]
    public void A_lua_map_that_was_not_edited_gets_its_own_script_back()
    {
        var more = Environment.GetEnvironmentVariable("MOONWELL_LUA_MAPS") is { Length: > 0 } folder
            ? Directory.GetFiles(folder, "*.w3?").Select(file => (file, MapStore.Open(file)))
            : [];

        var (maps, differ) = Compare(InstallMaps.All.Select(map => (map, InstallMaps.Open(map))).Concat(more), ScriptLanguage.Lua);

        Assert.True(maps >= 49);
        Assert.Empty(differ);
    }

    private (int Maps, IReadOnlyList<string> Differ) Compare(IEnumerable<(string Name, IMapStore Store)> maps, ScriptLanguage language)
    {
        var compared = 0;
        var differ = new ConcurrentBag<string>();
        Parallel.ForEach(maps, map =>
        {
            var trial = new Trial(map.Store);
            if (trial.Info.ScriptLanguage != language || ScriptFile.Find(language, archive: true, map.Store.Read) == null)
            {
                return;
            }

            Interlocked.Increment(ref compared);
            var (script, problem) = trial.WriteScript();
            var (left, right) = (Lines(trial.Script), Lines(script));
            if (problem != null || !left.SequenceEqual(right))
            {
                differ.Add(map.Name);
                var line = left.Zip(right).TakeWhile(pair => pair.First == pair.Second).Count();
                output.WriteLine($"{map.Name}: {problem ?? $"line {line}"}");
                output.WriteLine("    World Editor: " + string.Join(" ~ ", left.Skip(Math.Max(0, line - 3)).Take(7)));
                output.WriteLine("    written:      " + string.Join(" ~ ", right.Skip(Math.Max(0, line - 3)).Take(7)));
            }
        });
        return (compared, [.. differ]);

        // Some community maps' Lua has its functions indented; what is written has World Editor's form of today.
        string[] Lines(string script)
        {
            script = script.Replace("\r\n", "\n", StringComparison.Ordinal);
            var indented = script.Contains("\nfunction main()\n    ", StringComparison.Ordinal);
            return (indented ? Indents().Replace(script, "") : script).Split('\n');
        }
    }

    [GeneratedRegex(@"(?m)^[ \t]+")]
    private static partial Regex Indents();
}
