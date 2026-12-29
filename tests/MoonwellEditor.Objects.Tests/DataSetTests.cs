using War3Net.Build.Extensions;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Objects.Tests;

/// <summary>
/// The values and objects the editor shows follow the map's Data Set and Data Version, as World Editor's do (mdlsvensson,
/// 2026-10-27). The numbers are the ones seen in the game (wc3-cs docs/game-facts.md, Object data, 10-18).
/// </summary>
public sealed class DataSetTests
{
    [InstallFact]
    public void A_map_reads_its_data_sets_values_and_objects()
    {
        Assert.Equal("350", HitPoints(null), StringComparer.Ordinal);
        Assert.Equal("260", HitPoints((GameDataSet.Custom, GameDataVersion.RoC)), StringComparer.Ordinal);
        Assert.Equal("335", HitPoints((GameDataSet.Custom, GameDataVersion.TFT)), StringComparer.Ordinal);
        Assert.Equal("355", HitPoints((GameDataSet.Melee, GameDataVersion.RoC)), StringComparer.Ordinal);

        // An object the set leaves out does not exist there, and World Editor does not list it.
        Assert.Contains(Tree(null), entry => entry.Id == "ebsh");
        Assert.DoesNotContain(Tree((GameDataSet.Custom, GameDataVersion.RoC)), entry => entry.Id == "ebsh");
        Assert.DoesNotContain(Tree((GameDataSet.Custom, GameDataVersion.TFT)), entry => entry.Id == "fapo");
    }

    // Incinerate has no fields for its data A and B, which its text names.
    [InstallFact]
    public void The_numbers_that_an_ability_has_no_field_for_are_those_of_the_set()
    {
        Assert.Equal(["2", "3", "4"], Of(null));
        Assert.Equal(["1", "2", "3"], Of((GameDataSet.Custom, GameDataVersion.TFT)));

        static IEnumerable<string> Of((GameDataSet Set, GameDataVersion Version)? option)
        {
            using var map = MapWith(option);
            var numbers = OpenedMap.Open(map.Map).Object(ObjectKind.Ability, "ANia").OtherNumbers;
            return [numbers["DataA1"], numbers["DataA2"], numbers["DataA3"]];
        }
    }

    // The Shaman's hit points under the option (null: the map has no info file, so the base tables).
    private static string HitPoints((GameDataSet Set, GameDataVersion Version)? option)
    {
        using var map = MapWith(option);
        var session = OpenedMap.Open(map.Map);
        return session.Field(ObjectKind.Unit, "oshm", "uhpm").Value;
    }

    private static IReadOnlyList<TreeEntry> Tree((GameDataSet Set, GameDataVersion Version)? option)
    {
        using var map = MapWith(option);
        return OpenedMap.Open(map.Map).Tree(ObjectKind.Unit);
    }

    // The we-3.0 map with an info file of the option (from the map-info fixture), or none.
    private static TempMap MapWith((GameDataSet Set, GameDataVersion Version)? option)
    {
        var map = TempMap.Of("we-3.0");
        if (option is { } chosen)
        {
            MapInfo info;
            using (var reader = new BinaryReader(File.OpenRead(Fixtures.PathOf("map-info/war3map.w3i"))))
            {
                info = reader.ReadMapInfo();
            }

            info.GameDataSet = chosen.Set;
            info.GameDataVersion = chosen.Version;
            using var writer = new BinaryWriter(File.Create(Path.Combine(map.Folder, "war3map.w3i")));
            writer.Write(info);
        }

        return map;
    }
}
