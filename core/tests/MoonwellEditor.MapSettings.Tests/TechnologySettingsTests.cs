namespace MoonwellEditor.MapSettings.Tests;

/// <summary>What players do not have of the technology, or have from the start.</summary>
public sealed class TechnologySettingsTests : IDisposable
{
    private readonly SettingsMap _map = new();

    public TechnologySettingsTests() =>
        _map.Players.Set([new PlayerChange(1, Controller: MapPlayerController.User), new PlayerChange(4, Controller: MapPlayerController.User)]);

    public void Dispose() => _map.Dispose();

    [Fact]
    public void Units_and_abilities_go_from_players_and_come_back()
    {
        _map.Technology.Set(new SetTechArgs(TechnologyKind.Techtree, ["hfoo", "Hpal"], [0, 4], Available: false));
        _map.Technology.Set(new SetTechArgs(TechnologyKind.Techtree, ["hfoo"], [0], Available: true));
        _map.Save();

        var view = _map.Technology.View();
        Assert.Equal([TechnologyKind.Techtree], view.Custom);
        Assert.Equal([0, 1, 4], view.Players);
        Assert.Equal(("hfoo", "Hpal"), (view.Unavailable[0].Id, view.Unavailable[1].Id));
        Assert.Equal([4], view.Unavailable[0].Players);
        Assert.Equal([0, 4], view.Unavailable[1].Players);
        Assert.Contains("SetPlayerTechMaxAllowed( Player(4), 'hfoo', 0 )", _map.Text("war3map.j"), StringComparison.Ordinal);

        _map.Technology.Use(new UseTechnologyArgs(TechnologyKind.Abilities, false));
        Assert.Equal(2, _map.Technology.View().Unavailable.Count);
        _map.Technology.Use(new UseTechnologyArgs(TechnologyKind.Techtree, false));
        Assert.Empty(_map.Technology.View().Unavailable);
        Assert.Empty(_map.Technology.View().Custom);
    }

    [Fact]
    public void Abilities_come_before_the_rest()
    {
        _map.Technology.Set(new SetTechArgs(TechnologyKind.Techtree, ["hfoo"], [0], Available: false));
        _map.Technology.Set(new SetTechArgs(TechnologyKind.Abilities, ["AHhb"], [0], Available: false));
        _map.Technology.Set(new SetTechArgs(TechnologyKind.Techtree, ["Hpal"], [0], Available: false));

        Assert.Equal(["AHhb", "hfoo", "Hpal"], _map.Technology.View().Unavailable.Select(tech => tech.Id));
    }

    [InstallFact]
    public void The_levels_of_an_upgrade_go_along_with_one_another()
    {
        using var map = new SettingsMap(install: true);
        void Set(int? level, UpgradeState state) => map.Technology.Set(new SetUpgradesArgs([new UpgradePlace("Rhme", level)], [0], state));
        (int, UpgradeState)[] Levels() => [.. map.Technology.View().Upgrades.Select(each => (each.Level, each.State)).Order()];

        Assert.Equal(3, map.Technology.View().Levels["Rhme"]);
        Assert.All(map.Technology.View().Levels.Values, levels => Assert.True(levels > 1));
        Set(2, UpgradeState.Unavailable);
        Assert.Equal([(2, UpgradeState.Unavailable), (3, UpgradeState.Unavailable)], Levels());

        Set(2, UpgradeState.Researched);
        Assert.Equal([(1, UpgradeState.Researched), (2, UpgradeState.Researched), (3, UpgradeState.Unavailable)], Levels());

        Set(1, UpgradeState.Available);
        Assert.Equal([(3, UpgradeState.Unavailable)], Levels());

        Set(3, UpgradeState.Available);
        Assert.Empty(Levels());

        Set(null, UpgradeState.Researched);
        map.Save();
        Assert.Contains("SetPlayerTechResearched( Player(0), 'Rhme', 3 )", map.Text("war3map.j"), StringComparison.Ordinal);
        Assert.Equal(MapSettingsError.NoSetting, Assert.Throws<RefusedException>(() => Set(4, UpgradeState.Researched)).Code);
    }

    [Fact]
    public void What_the_game_or_the_map_has_not_is_refused()
    {
        Assert.Equal(MapSettingsError.NoSetting, Assert.Throws<RefusedException>(() =>
            _map.Technology.Set(new SetTechArgs(TechnologyKind.Techtree, ["xxxx"], [0], false))).Code);
        Assert.Equal(MapSettingsError.NoSetting, Assert.Throws<RefusedException>(() =>
            _map.Technology.Set(new SetTechArgs(TechnologyKind.Techtree, ["hfoo"], [2], false))).Code);
    }
}
