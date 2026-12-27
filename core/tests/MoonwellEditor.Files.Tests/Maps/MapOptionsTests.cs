using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.Files.Tests;

public sealed class MapOptionsTests
{
    [Theory]
    [InlineData(GameDataSet.Default, GameDataVersion.TFT, "Default", "Frozen Throne", "custom_v1", "custom_v1")]
    [InlineData(GameDataSet.Custom, GameDataVersion.RoC, "Custom", "Reign of Chaos", "custom_v0", "custom_v0")]
    [InlineData(GameDataSet.Melee, GameDataVersion.RoC, "Melee", "Reign of Chaos", "melee_v0", "melee_v0")]
    [InlineData(GameDataSet.Melee, GameDataVersion.TFT, "Melee", "Frozen Throne", "base", "custom_v1")]
    [InlineData(GameDataSet.Custom, GameDataVersion.ForsakenKingdom, "Custom", "Forsaken Kingdom", "base", "base")]
    public void Name_the_option_and_the_tables_the_game_reads(
        GameDataSet set, GameDataVersion version, string setName, string versionName, string values, string objects)
    {
        Assert.Equal(new MapOptions(setName, versionName, values, objects), MapOptions.Of(set, version));
    }

    [Theory]
    [InlineData(GameDataSet.Default, "Default", "base")]
    [InlineData(GameDataSet.Custom, "Custom", "custom_v1")]
    public void On_a_melee_map_the_game_reads_Default_as_Melee(GameDataSet set, string name, string values)
    {
        Assert.Equal(new MapOptions(name, "Frozen Throne", values, "custom_v1"), MapOptions.Of(set, GameDataVersion.TFT, melee: true));
    }

    [Theory]
    [InlineData("map", MapInfoFormatVersion.v18, "Reign of Chaos")]
    [InlineData("map", MapInfoFormatVersion.v25, "Frozen Throne")]
    [InlineData("map", MapInfoFormatVersion.v28, "Frozen Throne")]
    [InlineData("map", MapInfoFormatVersion.v31, "Forsaken Kingdom")]
    [InlineData("Map.w3m", MapInfoFormatVersion.v18, "Reign of Chaos")]
    [InlineData("Map.w3x", MapInfoFormatVersion.v28, "Frozen Throne")]
    public void An_info_file_that_does_not_say_its_data_version_has_that_of_its_game(string name, MapInfoFormatVersion format, string version)
    {
        using var files = TempMap.Of(null);
        MapInfo info;
        using (var reader = new BinaryReader(new MemoryStream(Fixtures.Bytes("map-info/war3map.w3i"))))
        {
            info = reader.ReadMapInfo();
        }

        info.FormatVersion = format;
        info.GameDataVersion = GameDataVersion.ForsakenKingdom;
        using (var writer = new BinaryWriter(File.Create(Path.Combine(files.Folder, "war3map.w3i"))))
        {
            writer.Write(info);
        }

        var path = files.Map;
        if (name != "map")
        {
            path = Path.Combine(files.Root, name);
            MapCopy.Write(MapStore.Open(files.Map), [], new MapPlace(path, Folder: false));
        }

        var map = MapStore.Open(path);
        Assert.Equal(version, MapOptions.Read(map)!.DataVersion);
        Assert.Equal(version != "Reign of Chaos", MapOptions.Header(map)!.Value.Expansion);
    }

    [Fact]
    public void Read_the_info_file_of_a_map_folder()
    {
        var folder = Directory.CreateTempSubdirectory("moonwell-editor-options").FullName;
        try
        {
            Assert.Null(MapOptions.Read(MapFolder.Open(folder)));

            MapInfo info;
            using (var reader = new BinaryReader(File.OpenRead(Path.Combine(Fixtures.Root, "map-info", "war3map.w3i"))))
            {
                info = reader.ReadMapInfo();
            }

            info.GameDataSet = GameDataSet.Default;
            info.GameDataVersion = GameDataVersion.RoC;
            info.MapFlags |= MapFlags.MeleeMap;
            using (var writer = new BinaryWriter(File.Create(Path.Combine(folder, "war3map.w3i"))))
            {
                writer.Write(info);
            }

            Assert.Equal(new MapOptions("Default", "Reign of Chaos", "melee_v0", "melee_v0"), MapOptions.Read(MapFolder.Open(folder)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
