using War3Net.Build.Info;

namespace MoonwellEditor.MapScript.Tests;

public sealed class UnitOwnerTests
{
    [Theory]
    [InlineData(6059, MapInfoFormatVersion.v25, 12)]
    [InlineData(6060, MapInfoFormatVersion.v25, 24)]
    [InlineData(6059, MapInfoFormatVersion.v31, 12)]
    [InlineData(0, MapInfoFormatVersion.v15, 12)]
    [InlineData(0, MapInfoFormatVersion.v31, 24)]
    public void A_map_has_the_players_of_its_World_Editor_or_else_of_its_infos_layout(int editor, MapInfoFormatVersion layout, int players) =>
        Assert.Equal(players, UnitOwner.Players(new MapInfo(layout) { EditorVersion = (EditorVersion)editor }));
}
