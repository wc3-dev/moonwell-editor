using System.Numerics;
using War3Net.Build.Common;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

public sealed class MapModesTests
{
    /// <summary>What the game showed a map in, with its options set to each combination, in Classic, Reforged and Definitive Edition.</summary>
    [Theory]
    [InlineData(0, "Sd Hd De")]
    [InlineData(1, "Sd Sd Sd")]
    [InlineData(2, "Hd Hd Hd")]
    [InlineData(3, "Sd Hd De")]
    [InlineData(4, "De De De")]
    [InlineData(5, "Sd Sd De")]
    [InlineData(6, "Hd Hd De")]
    [InlineData(7, "Sd Hd De")]
    public void A_map_is_shown_in_the_mode_the_game_shows_it_in(int modes, string shown)
    {
        var info = new MapInfo(MapInfoFormatVersion.v31) { SupportedModes = (SupportedModes)modes };

        Assert.Equal(shown, string.Join(" ", Enum.GetValues<GraphicsMode>().Select(chosen => MapModes.Shown(info, chosen))));
    }

    [Fact]
    public void A_map_without_its_info_is_shown_in_the_mode_chosen() =>
        Assert.Equal(GraphicsMode.Hd, MapModes.Shown(null, GraphicsMode.Hd));

    [InstallFact]
    public void The_scene_and_what_stands_on_it_are_of_the_mode_the_map_is_shown_in()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        made.Put(new MapInfo(MapInfoFormatVersion.v31)
        {
            GameVersion = new Version(1, 32, 0, 0),
            CameraBounds = new Quadrilateral(0, 0, 0, 0, 0, 0, 0, 0),
            CameraBoundsComplements = new RectangleMargins(0, 0, 0, 0),
            SupportedModes = SupportedModes.DE,
        });
        var golem = "nggg".FromRawcode();
        made.Put(new UnitData { TypeId = golem, SkinId = golem, Position = new Vector3(64, 64, 0), Scale = Vector3.One });

        Assert.Equal(GraphicsMode.De, made.Terrain.Scene(TestGame.Files, GraphicsMode.Sd).Scene.Mode);
        Assert.Equal(1f, Assert.Single(made.Things(GraphicsMode.Sd)).ScaleX); // the golem's in Classic is 1.5
    }
}
