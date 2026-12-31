using System.Collections.Concurrent;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using Xunit.Abstractions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>What is written for the maps of the install, compared with the scripts World Editor wrote for them.</summary>
public sealed class InstallScriptsTests(ITestOutputHelper output)
{
    // How many of the install's 273 maps with a script each part is written back to their own script (a map with nothing of
    // the part counts), and how many have something of it. The one left is Monopoly S2 (no blank line after its drop functions'
    // locals).
    private static readonly Dictionary<Type, (int Same, int Made)> Expected = new()
    {
        [typeof(RandomGroupsPart)] = (273, 8),
        [typeof(ItemTablesPart)] = (273, 11),
        [typeof(SoundsPart)] = (273, 31),
        [typeof(UnitsPart)] = (272, 272),
        [typeof(DestructablesPart)] = (273, 6),
        [typeof(RegionsPart)] = (273, 58),
        [typeof(CamerasPart)] = (273, 11),
        [typeof(CameraBoundsPart)] = (273, 273),
        [typeof(StartLocationsPart)] = (273, 273),
        [typeof(SurroundingsPart)] = (273, 273),
        [typeof(EnvironmentPart)] = (273, 273),
        [typeof(UpgradesPart)] = (273, 4),
        [typeof(TechTreePart)] = (273, 3),
        [typeof(DescriptionPart)] = (273, 273),
        [typeof(PlayersPart)] = (273, 273),
    };

    [InstallFact]
    public void A_map_whose_files_did_not_change_gets_its_own_script_back_from_every_part()
    {
        var results = Compare(InstallMaps.All);

        Assert.All(Expected, expected =>
        {
            var part = results.Where(each => each.Part == expected.Key).ToList();
            Assert.Equal(expected.Value, (part.Count(each => each.Same), part.Count(each => each.Made)));
        });
    }

    // In some maps World Editor has regions made last in another order, declares a destructable that nothing sets, as only
    // something switched off names it, or, in OrcX02, sets a colour that is not in its files. World Editor 2.0, which wrote
    // Reforged's scripts, had another rule for the keys of a dialogue's texts: saved by 3.0.1 they are as written here.
    [InstallFact]
    public void A_campaign_map_whose_files_did_not_change_gets_its_own_script_back_from_every_part()
    {
        string[] known =
        [
            "RegionsPart Reforged/ROC/Human02", "RegionsPart Reforged/ROC/Human09", "RegionsPart Reforged/ROC/NightElf07",
            "RegionsPart Reforged/TFT/HumanX03", "RegionsPart Reforged/TFT/HumanX04",
            "DestructablesPart Classic/TFT/NightElfX03", "DestructablesPart Classic/TFT/OrcX02", "DestructablesPart Reforged/TFT/HumanX01",
            "DestructablesPart Reforged/TFT/NightElfX03", "DestructablesPart Reforged/TFT/UndeadX07b", "UnitsPart Classic/TFT/OrcX02",
            "SoundsPart Reforged/ROC/Undead04", "SoundsPart Reforged/ROC/Undead07", "SoundsPart Reforged/TFT/HumanX04",
            "SoundsPart Reforged/TFT/NightElfX04Interlude", "SoundsPart Reforged/TFT/OrcX02_02", "SoundsPart Reforged/TFT/OrcX02_05",
        ];

        var results = Compare(InstallMaps.Campaigns);

        Assert.True(results.Count > 60 * Expected.Count);
        Assert.Empty(results.Where(each => !each.Same)
            .Select(each => $"{each.Part.Name} {Path.ChangeExtension(each.Map, null)["Campaign/".Length..]}").Except(known));
    }

    // Writes every part for each map, and says how many come out as the script has them.
    private IReadOnlyCollection<(Type Part, string Map, bool Same, bool Made, string Difference)> Compare(IReadOnlyList<string> maps)
    {
        var results = new ConcurrentBag<(Type Part, string Map, bool Same, bool Made, string Difference)>();
        var sounds = new GameSounds(TestGame.Files);
        Parallel.ForEach(maps, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount / 2 }, path =>
        {
            var store = InstallMaps.Open(path);
            if (Script(store) is not var (script, info))
            {
                return;
            }

            var map = new OpenMap(store, opened => [new ObjectsPart(opened, TestGame.Install), opened.Strings]);
            var sources = new ScriptObjects(map.Part<ObjectsPart>(), sounds, new MapSoundFiles(store.ReadImport, _ => [])).With(store.Read);
            foreach (var part in PlacedPart.All)
            {
                string? difference;
                var made = false;
                try
                {
                    (made, difference, var written) = PlacedScript.Rewrite(script, sources, part);
                    difference ??= Different(script, written, info.ScriptLanguage == ScriptLanguage.Lua);
                }
                catch (Exception exception) when (exception is ArgumentException or InvalidDataException or EndOfStreamException)
                {
                    // War3Net cannot read a file the part is made from, so a save leaves its part as it is.
                    difference = "unreadable: " + exception.Message;
                }

                results.Add(
                    (part.GetType(), path, difference == null, made, $"{path} ({info.ScriptLanguage}, editor {info.EditorVersion}): {difference}"));
            }
        });

        foreach (var part in results.GroupBy(each => each.Part))
        {
            output.WriteLine($"{part.Key.Name}: {part.Count(each => each.Same)} of {part.Count()} the same, {part.Count(each => each.Made)} with something to make");
            foreach (var each in part.Where(each => !each.Same).Take(6))
            {
                output.WriteLine("    " + (each.Difference.Length > 300 ? each.Difference[..300] : each.Difference));
            }
        }

        return results;
    }

    // Where two scripts differ; null when they do not. Some community maps' Lua has its functions indented, and what is
    // written has World Editor's form of today.
    private static string? Different(string script, string? written, bool lua)
    {
        if (written == null)
        {
            return "no place for it";
        }

        var (left, right) = (script.Split('\n'), written.Split('\n'));
        for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            var (a, b) = (left.ElementAtOrDefault(i), right.ElementAtOrDefault(i));
            if (a != b && !(lua && a?.TrimStart(' ', '\t') == b?.TrimStart(' ', '\t')))
            {
                return $"line {i}: [{a?.TrimEnd()}] [{b?.TrimEnd()}]";
            }
        }

        return null;
    }

    private static (string Script, MapInfo Info)? Script(IMapStore store)
    {
        using var reader = new BinaryReader(new MemoryStream(store.Read(MapInfo.FileName)!));
        var info = reader.ReadMapInfo();
        return ScriptFile.Find(info.ScriptLanguage, store.IsArchive, store.Read) is { } name
            ? (ScriptFile.TextOf(store.Read(name)!)!, info)
            : null;
    }
}
