using War3Net.Build.Extensions;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Objects.Tests;

/// <summary>What uses an object is read from the tables the map's game data option names, as the objects' values are.</summary>
public sealed class UsedByInTheMapsSetTests : IDisposable
{
    private readonly TempMap _export = TempMap.Of(null);
    private readonly TempMap _files = TempMap.Of(null);

    // The game data of the fixtures, with a table in the set of Custom and Reign of Chaos that gives the Footman Holy Light in
    // place of Defend.
    public UsedByInTheMapsSetTests()
    {
        var from = Fixtures.PathOf("mini-export/war3.w3mod");
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(_export.Folder, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }

        var table = File.ReadAllText(Path.Combine(from, "units", "unitabilities.slk"));
        Assert.Contains("\"Adef,Aihn\"", table, StringComparison.Ordinal);
        File.WriteAllText(
            Path.Combine(_export.Folder, "_balance", "custom_v0.w3mod", "units", "unitabilities.slk"),
            table.Replace("\"Adef,Aihn\"", "\"AHhb,Aihn\"", StringComparison.Ordinal));
    }

    [Fact]
    public void It_agrees_with_the_values_shown()
    {
        var map = Open(GameDataSet.Custom, GameDataVersion.RoC);

        // The Footman's abilities in this map, and so the Footman uses Holy Light.
        Assert.Equal("AHhb,Aihn", map.Field(ObjectKind.Unit, "hfoo", "uabi").Value);
        Assert.Contains(map.Objects.UsedBy(ObjectKind.Ability, "AHhb"), each => each.Id == "hfoo");
    }

    [Fact]
    public void What_the_set_takes_away_is_not_used()
    {
        Assert.DoesNotContain(Open(GameDataSet.Custom, GameDataVersion.RoC).Objects.UsedBy(ObjectKind.Ability, "Adef"), each => each.Id == "hfoo");
        Assert.Contains(Open(GameDataSet.Custom, GameDataVersion.TFT).Objects.UsedBy(ObjectKind.Ability, "Adef"), each => each.Id == "hfoo");
    }

    public void Dispose()
    {
        _export.Dispose();
        _files.Dispose();
    }

    private OpenedMap Open(GameDataSet set, GameDataVersion version)
    {
        MapInfo info;
        using (var reader = new BinaryReader(File.OpenRead(Fixtures.PathOf("map-info/war3map.w3i"))))
        {
            info = reader.ReadMapInfo();
        }

        info.GameDataSet = set;
        info.GameDataVersion = version;
        using (var writer = new BinaryWriter(File.Create(Path.Combine(_files.Folder, "war3map.w3i"))))
        {
            writer.Write(info);
        }

        return OpenedMap.Open(_files.Map, GameData.FromExport(_export.Folder));
    }
}
