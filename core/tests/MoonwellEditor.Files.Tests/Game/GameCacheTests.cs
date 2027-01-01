using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Moonwell.GameData;
using MoonwellEditor.Files.Game;
using Xunit.Abstractions;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>The cache the game data is read from after its first build.</summary>
public sealed class GameCacheTests
{
    [InstallFact]
    public void Cache_is_used_second_time()
    {
        var data = FreshGame.Data;
        // A build writes the cache's file again, so a load that used the cache leaves the file as it was.
        var file = Directory.GetFiles(FreshGame.Cache, "*.json").Single();
        var written = File.GetLastWriteTimeUtc(file);
        var cached = GameData.Load(FreshGame.Folder, FreshGame.Cache);
        Assert.Equal(written, File.GetLastWriteTimeUtc(file));
        Assert.Equal(Snapshot(data), Snapshot(cached));
    }

    [InstallFact]
    public async Task Cache_of_other_code_or_stamp_is_rebuilt()
    {
        // Each copy of the cache gives the footman 999 hit points: a load that uses it says 999, a build says 420.
        // Left otherwise as written, the copy is used, so the test tells using a cache from building again.
        var loads = await Task.WhenAll(
            Task.Run(() => FootmanHitPoints(_ => { })),
            Task.Run(() => FootmanHitPoints(cache => cache["Code"] = Guid.NewGuid().ToString("N"))),
            Task.Run(() => FootmanHitPoints(cache => cache["Stamp"] = "build 00000000000000000000000000000000")));

        Assert.Equal(["999", "420", "420"], loads);
    }

    // As changed in the Battle.net app: the same build of the game, with other text.
    [Fact]
    public void Cache_of_another_language_is_not_used()
    {
        var english = new GameBuild("3.0.1.24371", "0123456789abcdef0123456789abcdef", "enUS");
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata-tests", Guid.NewGuid().ToString("N"));
        var data = TestGame.Export;
        var path = Cache.PathOf(data.Source, folder);
        try
        {
            Cache.Write(path, data, Cache.Stamp(english));

            Assert.NotNull(Cache.Read(path, data.Source, Cache.Stamp(english)));
            Assert.Null(Cache.Read(path, data.Source, Cache.Stamp(english with { Locale = "deDE" })));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // It is JSON still, but something in it is gone.
    [Theory]
    [InlineData("unit")]
    [InlineData("unit", "Fields")]
    [InlineData("unit", "Objects")]
    [InlineData("upgrade", "Effects")]
    public void A_damaged_cache_is_not_used(string kind, string? part = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata-tests", Guid.NewGuid().ToString("N"));
        var data = TestGame.Export;
        var path = Cache.PathOf(data.Source, folder);
        try
        {
            Cache.Write(path, data, "stamp");
            var cache = JsonNode.Parse(File.ReadAllText(path))!;
            var kinds = cache["Kinds"]!;
            (part == null ? kinds : kinds[kind]!)[part ?? kind] = null;
            File.WriteAllText(path, cache.ToJsonString());

            Assert.Null(Cache.Read(path, data.Source, "stamp"));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // Those of other builds of the editor, of which only so many stay, and of another install, which all do.
    [Fact]
    public void Each_build_of_the_editor_has_a_file_and_those_used_last_stay()
    {
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata-tests", Guid.NewGuid().ToString("N"));
        var data = TestGame.Export;
        var own = Cache.PathOf(data.Source, folder);
        var install = Path.GetFileName(own).Split('-')[0];
        Directory.CreateDirectory(folder);
        try
        {
            string Put(string name, int daysAgo)
            {
                var path = Path.Combine(folder, name);
                File.WriteAllText(path, "{}");
                File.SetLastAccessTimeUtc(path, DateTime.UtcNow.AddDays(-daysAgo));
                return path;
            }

            var others = Enumerable.Range(1, 9).Select(day => Put($"{install}-{day}.json", day)).ToList();
            var before = Put($"{install}.json", 20);
            var another = Put("0123456789abcdef-1.json", 30);

            Cache.Write(own, data, "stamp");
            Assert.Equivalent(new[] { another, own }.Concat(others.Take(7)), Directory.GetFiles(folder), strict: true);

            // Used again, it is the last of them.
            File.SetLastAccessTimeUtc(own, DateTime.UtcNow.AddDays(-40));
            Assert.NotNull(Cache.Read(own, data.Source, "stamp"));
            Assert.True(File.GetLastAccessTimeUtc(own) > DateTime.UtcNow.AddMinutes(-5));
            Assert.False(File.Exists(before));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    /// The footman's hit points after a load from a copy of the cache with the footman's hit points set to
    /// 999 and <paramref name="change"/> made to it.
    /// </summary>
    private string FootmanHitPoints(Action<JsonObject> change)
    {
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var source = Directory.GetFiles(FreshGame.Cache, "*.json").Single();
            var cache = JsonNode.Parse(File.ReadAllText(source))!.AsObject();
            var units = cache["Kinds"]!["unit"]!["Objects"]!.AsArray();
            var footman = units.Single(unit => (string?)unit!["Id"] == "hfoo")!;
            footman["Values"]!["uhpm"] = "999";
            change(cache);
            File.WriteAllText(Path.Combine(folder, Path.GetFileName(source)), cache.ToJsonString());
            return GameData.Load(FreshGame.Folder, folder).Kind(ObjectKind.Unit).Object("hfoo")!.Values["uhpm"];
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>The data as JSON, with the folder it was read from unless <paramref name="source"/> is false.</summary>
    internal static string Snapshot(GameData data, bool source = true)
    {
        var kinds = Enum.GetValues<ObjectKind>().Select(kind => new
        {
            Kind = Kinds.Key(kind),
            data.Kind(kind).LevelField,
            data.Kind(kind).Fields,
            data.Kind(kind).Objects,
            data.Kind(kind).Effects,
        });
        return source
            ? JsonSerializer.Serialize(new { data.Source, data.GameVersion, data.Choices, data.Settings, Kinds = kinds })
            : JsonSerializer.Serialize(new { data.Choices, data.Settings, Kinds = kinds });
    }
}

/// <summary>Runs alone, after the tests that run beside each other: it compares times.</summary>
[Collection(Alone)]
public sealed class GameCacheSpeedTests(ITestOutputHelper output)
{
    internal const string Alone = "Alone";

    [InstallFact]
    public void Cached_load_is_fast()
    {
        // Timed against opening the storage just before and just after it, so other work on the computer slows both
        // sides; a limit in seconds failed whenever something else was busy.
        var clock = Stopwatch.StartNew();
        using var files = GameFiles.Open(FreshGame.Folder);
        var open = clock.Elapsed;
        clock.Restart();
        GameData.Load(files, FreshGame.Cache);
        var read = clock.Elapsed;
        clock.Restart();
        GameFiles.Open(FreshGame.Folder).Dispose();
        var openAgain = clock.Elapsed;
        var times = $"opening {open.TotalMilliseconds:F0} and {openAgain.TotalMilliseconds:F0} ms, cached read {read.TotalMilliseconds:F0} ms";
        output.WriteLine(times);
        Assert.True(read < open + openAgain, times);
    }
}

/// <summary>The tests that run one at a time, with no other beside them.</summary>
[CollectionDefinition(GameCacheSpeedTests.Alone, DisableParallelization = true)]
public sealed class AloneCollection;
