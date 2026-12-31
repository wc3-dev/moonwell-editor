using System.Collections.Concurrent;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using War3Net.Build.Common;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Common.Extensions;
using Xunit.Abstractions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>
/// The scripts of the install's maps as their settings are changed and changed back: World Editor wrote what they have to be in the end.
/// </summary>
public sealed class InstallSettingsTests(ITestOutputHelper output)
{
    // Each takes off what a map has, or puts in what it does not have.
    private static readonly Dictionary<string, Action<MapInfo>> Changed = new()
    {
        ["environment"] = info =>
        {
            info.MapFlags ^= MapFlags.HasTerrainFog | MapFlags.HasWaterTintingColor;
            info.GlobalWeather = info.GlobalWeather == WeatherType.None ? WeatherType.LordaeronHeavyRain : WeatherType.None;
            info.SoundEnvironment = "lake";
        },
        ["forces"] = info => info.MapFlags ^= MapFlags.UseCustomForces,
        ["one player less"] = info =>
        {
            if (info.Players.Count > 1)
            {
                info.Players.RemoveAt(info.Players.Count - 1);
            }
        },
        ["one player more"] = info =>
        {
            var free = Enumerable.Range(0, 12).FirstOrDefault(id => info.Players.TrueForAll(player => player.Id != id), -1);
            if (free >= 0)
            {
                info.Players.Add(new PlayerData
                {
                    Id = free,
                    Name = "",
                    Controller = PlayerController.Rescuable,
                    Race = PlayerRace.Orc,
                    AllyLowPriorityFlags = new Bitmask32(0),
                    AllyHighPriorityFlags = new Bitmask32(0),
                    EnemyLowPriorityFlags = new Bitmask32(0),
                    EnemyHighPriorityFlags = new Bitmask32(0),
                });
                info.Forces[0].Players[free] = true;
            }
        },
        ["no priorities"] = info =>
        {
            foreach (var player in info.Players)
            {
                player.AllyLowPriorityFlags = new Bitmask32(0);
                player.AllyHighPriorityFlags = new Bitmask32(0);
                player.EnemyLowPriorityFlags = new Bitmask32(0);
                player.EnemyHighPriorityFlags = new Bitmask32(0);
            }
        },
        ["technology"] = info =>
        {
            if (info.TechData.Count + info.UpgradeData.Count > 0)
            {
                info.TechData.Clear();
                info.UpgradeData.Clear();
                return;
            }

            info.TechData.Add(new TechData { Players = new Bitmask32(3), Id = "hfoo".FromRawcode() });
            info.TechData.Add(new TechData { Players = new Bitmask32(3), Id = "AHbz".FromRawcode() });
            info.UpgradeData.Add(new UpgradeData
            {
                Players = new Bitmask32(3), Id = "Rhme".FromRawcode(), Level = 1, Availability = UpgradeAvailability.Unavailable,
            });
        },
        ["name"] = info => (info.MapName, info.MapDescription) = ("A \"new\" name", "Two\nlines"),
    };

    [InstallFact]
    public void A_setting_that_is_changed_and_changed_back_leaves_the_script_as_it_was()
    {
        // One in sixteen: each is written fourteen times. One in four gave the same (2026-12-31).
        var maps = InstallMaps.All.Concat(InstallMaps.Campaigns).Where((_, place) => place % 16 == 0).ToList();
        var sounds = new GameSounds(TestGame.Files);
        var wrong = new ConcurrentBag<string>();
        var written = new ConcurrentBag<string>();
        Parallel.ForEach(maps, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount / 2 }, path =>
        {
            var store = InstallMaps.Open(path);
            var bytes = store.Read(MapInfo.FileName)!;
            var language = Read(bytes).ScriptLanguage;
            if (ScriptFile.Find(language, store.IsArchive, store.Read) is not { } name)
            {
                return;
            }

            var script = ScriptFile.TextOf(store.Read(name)!)!;
            var map = new OpenMap(store, opened => [new ObjectsPart(opened, TestGame.Install), opened.Strings]);
            var objects = new ScriptObjects(map.Part<ObjectsPart>(), sounds, new MapSoundFiles(store.ReadImport, _ => []));
            var files = new ConcurrentDictionary<string, byte[]?>();
            byte[]? Kept(string file) => files.GetOrAdd(file, store.Read);
            foreach (var (change, make) in Changed)
            {
                var info = Read(bytes);
                make(info);
                var other = Bytes(info);
                var before = objects.With(Kept);
                var after = objects.With(file => file == MapInfo.FileName ? other : Kept(file));
                var there = PlacedScript.Write(script, before, after, new HashSet<string> { MapInfo.FileName });
                var back = PlacedScript.Write(there.Text ?? script, after, before, new HashSet<string> { MapInfo.FileName });
                var difference = there.Notes.Concat(back.Notes).FirstOrDefault() ?? Difference(script, back.Text ?? there.Text ?? script);
                if (difference != null)
                {
                    wrong.Add($"{path}, {change}: {difference}");
                }
                else if (there.Text != null)
                {
                    written.Add(change);
                }
            }
        });

        Assert.Empty(wrong.Order(StringComparer.Ordinal));
        foreach (var change in Changed.Keys)
        {
            var count = written.Count(each => each == change);
            output.WriteLine($"{change}: {count} of {maps.Count}");
            Assert.True(count > maps.Count * 0.8, change);
        }
    }

    private static string? Difference(string script, string written)
    {
        var (left, right) = (script.Split('\n'), written.Split('\n'));
        for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            var (a, b) = (left.ElementAtOrDefault(i)?.Trim(), right.ElementAtOrDefault(i)?.Trim());
            if (a != b)
            {
                return $"line {i}: [{a}] [{b}]";
            }
        }

        return null;
    }

    private static MapInfo Read(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        return reader.ReadMapInfo();
    }

    private static byte[] Bytes(MapInfo info)
    {
        var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes))
        {
            writer.Write(info);
        }

        return bytes.ToArray();
    }
}
