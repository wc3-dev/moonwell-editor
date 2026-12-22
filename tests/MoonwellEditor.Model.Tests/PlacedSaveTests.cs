using System.Text;
using Moonwell.GameData;
using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using Xunit.Abstractions;

namespace MoonwellEditor.Model.Tests;

[Collection(GameDataCollection.Name)]
public sealed class PlacedSaveTests(GameDataFixture game, ITestOutputHelper output)
{
    // The install's maps, as paths in its storage, each written once to a temp file kept between runs; empty without an
    // install.
    private IEnumerable<(string Path, IMapStore Store)> InstallMaps()
    {
        if (game.Data == null || GameInstall.Find() is not { } folder)
        {
            output.WriteLine(game.Reason);
            yield break;
        }

        using var files = GameFiles.Open(folder);
        foreach (var path in files.List("Maps/", "sd", ".w3x", ".w3m"))
        {
            var target = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Model.Tests", "maps", path.Replace('/', '_'));
            if (!File.Exists(target))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target + ".part", files.Read(path, "sd")!);
                File.Move(target + ".part", target, true);
            }

            yield return (path, MapStore.Open(target));
        }

        // Lua maps World Editor 3.0.1 saved from the install's JASS maps, in a folder named by MOONWELL_LUA_MAPS, when set.
        if (Environment.GetEnvironmentVariable("MOONWELL_LUA_MAPS") is { Length: > 0 } lua)
        {
            foreach (var file in Directory.GetFiles(lua).Where(file => file.EndsWith(".w3x", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".w3m", StringComparison.OrdinalIgnoreCase)))
            {
                yield return (file, MapStore.Open(file));
            }
        }
    }

    private static MapInfo Info(IMapStore store)
    {
        using var reader = new BinaryReader(new MemoryStream(store.Read(MapInfo.FileName)!));
        return reader.ReadMapInfo();
    }

    private static string? Script(IMapStore store, MapInfo info) =>
        (info.ScriptLanguage == ScriptLanguage.Lua
            ? store.Read("war3map.lua") ?? store.Read(@"scripts\war3map.lua")
            : store.Read("war3map.j") ?? store.Read(@"scripts\war3map.j")) is { } bytes
            ? Encoding.UTF8.GetString(bytes)
            : null;

    // How many of the install's 273 maps with a script each part is written back to their own script (a map with nothing
    // of the part counts), and how many have something of it. The rest have a file War3Net cannot read (Roundabout's
    // units, SilverpineSprint's destructables, DustwallowKeys' terrain), or are GnollWood S2 (random items with
    // ChooseRandomItemExWithFilter), Monopoly S2 (no blank line after its drop functions' locals) and, for the light,
    // SilverpineSprint again (a model of the map's own).
    private static readonly Dictionary<PlacedPart, (int Same, int Made)> Expected = new()
    {
        [PlacedPart.RandomGroups] = (273, 8),
        [PlacedPart.ItemTables] = (273, 11),
        [PlacedPart.Units] = (270, 271),
        [PlacedPart.Destructables] = (272, 6),
        [PlacedPart.Regions] = (273, 58),
        [PlacedPart.Cameras] = (273, 11),
        [PlacedPart.CameraBounds] = (272, 272),
        [PlacedPart.StartLocations] = (272, 272),
        [PlacedPart.Surroundings] = (272, 273),
    };

    [Fact]
    public void A_map_whose_files_did_not_change_gets_its_own_script_back_from_every_part()
    {
        var parts = Enum.GetValues<PlacedPart>();
        var maps = parts.ToDictionary(part => part, _ => 0);
        var same = parts.ToDictionary(part => part, _ => 0);
        var made = parts.ToDictionary(part => part, _ => 0);
        var differences = parts.ToDictionary(part => part, _ => new List<string>());
        foreach (var (path, store) in InstallMaps())
        {
            var info = Info(store);
            var script = Script(store, info);
            if (script == null)
            {
                continue;
            }

            var session = Session.Open(store, game.Data!);
            var files = session.PlacedSources();
            foreach (var part in parts)
            {
                string? built;
                string difference;
                var makes = false;
                try
                {
                    built = PlacedScript.Rewrite(script, files, part);
                    makes = PlacedScript.Makes(script, files, part);
                    difference = built == null ? PlacedScript.FirstDifference(script, files, part) ?? "no place for it" : "";
                }
                catch (Exception exception) when (exception is ArgumentException or InvalidDataException or EndOfStreamException)
                {
                    // War3Net cannot read a file the part is made from, so a save leaves its part as it is.
                    built = null;
                    difference = "unreadable: " + exception.Message;
                }

                maps[part]++;
                made[part] += makes ? 1 : 0;
                // Some community maps' Lua has its functions indented; the parts written come out as World Editor's do now.
                static string Flat(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"(?m)^[ \t]+", "");
                if (built == script || (built != null && info.ScriptLanguage == ScriptLanguage.Lua && Flat(built) == Flat(script)))
                {
                    same[part]++;
                    continue;
                }

                if (difference.Length == 0)
                {
                    var (left, right) = (script.Split('\n'), built!.Split('\n'));
                    var at = Enumerable.Range(0, Math.Min(left.Length, right.Length)).FirstOrDefault(i => left[i] != right[i]);
                    difference = $"bytes, line {at}: [{left[at].TrimEnd()}] [{right[at].TrimEnd()}]";
                }

                difference = difference.Length > 300 ? difference[..300] : difference;
                differences[part].Add($"{path} ({info.ScriptLanguage}, editor {info.EditorVersion}): {difference}");
            }
        }

        foreach (var part in parts)
        {
            output.WriteLine($"{part}: {same[part]} of {maps[part]} the same, {made[part]} with something to make");
            foreach (var difference in differences[part].Take(6))
            {
                output.WriteLine("    " + difference);
            }
        }

        // Without an install there is nothing to compare; the maps of MOONWELL_LUA_MAPS only add to the counts.
        if (game.Data == null || maps[PlacedPart.Units] == 0)
        {
            return;
        }

        var more = Environment.GetEnvironmentVariable("MOONWELL_LUA_MAPS") is { Length: > 0 };
        Assert.All(parts, part =>
        {
            var (expected, something) = Expected[part];
            Assert.True(
                more ? same[part] >= expected : same[part] == expected && made[part] == something,
                $"{part}: {same[part]} the same, {made[part]} with something to make");
        });
    }

    [Fact]
    public void A_script_whose_units_were_changed_by_hand_is_left_as_it_is_and_says_why()
    {
        var found = InstallMaps().FirstOrDefault(map => map.Path == "Maps/FrozenThrone/(4)LostTemple.w3x");
        if (found.Store is not { } store)
        {
            return;
        }

        var info = Info(store);
        var units = store.Read(MapUnits.FileName)!;
        var script = Script(store, info)!.Replace("'nfor', -809.6, 6474.4", "'nfor', -809.6, 6000.0", StringComparison.Ordinal);
        var session = Session.Open(store, game.Data!);

        var built = session.PlacedScriptFor(script, units, units, out var problem);

        Assert.Null(built);
        Assert.Equal(Texts.Get("app.triggers.unitsCut"), problem);
    }
}
