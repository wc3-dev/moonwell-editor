using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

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

        _map.Technology.Reset(TechnologyKind.Abilities);
        Assert.Equal(2, _map.Technology.View().Unavailable.Count);
        _map.Technology.Reset(TechnologyKind.Techtree);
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

    [InstallFact]
    public void Many_upgrades_with_many_levels_are_set_for_everybody_at_once()
    {
        using var map = new SettingsMap(install: true);
        var objects = map.Map.Part<ObjectsPart>();
        string[] ids = [.. Enumerable.Range(0, 40).Select(_ => objects.Create(ObjectKind.Upgrade, "Rhme"))];
        foreach (var id in ids)
        {
            objects.Set(ObjectKind.Upgrade, id, [new NewValue("glvl", 0, "100")]);
        }

        int[] players = [.. Enumerable.Range(0, 24)];
        map.Players.Set([.. players.Skip(1).Select(player => new PlayerChange(player, Controller: MapPlayerController.User))]);
        void Set(UpgradeState state) => map.Technology.Set(new SetUpgradesArgs([.. ids.Select(id => new UpgradePlace(id, null))], players, state));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        Set(UpgradeState.Unavailable);
        Set(UpgradeState.Researched);

        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 5);
        Assert.Equal(40 * 100, map.Technology.View().Upgrades.Count);
        Assert.All(map.Technology.View().Upgrades, each => Assert.Equal((UpgradeState.Researched, 24), (each.State, each.Players.Count)));
    }

    // A protector ends the info after the forces.
    [Fact]
    public void It_is_read_only_in_a_protected_map_whose_info_has_no_room_for_it()
    {
        _map.PutInfo(info => info.MapFlags |= MapFlags.UseCustomTechtree);
        var info = MapStore.Open(_map.Location).Read(MapInfo.FileName)!;
        _map.Put(MapInfo.FileName, [.. info[..^16], 0xFF]); // without its four empty lists

        Assert.Equal(Texts.Get("mapSettings.cut"), _map.Technology.View().ReadOnly);
        Assert.Null(_map.Sheets.View(SettingSheet.Description).ReadOnly);
        Action[] edits =
        [
            () => _map.Technology.Set(new SetTechArgs(TechnologyKind.Techtree, ["hfoo"], [0], false)),
            () => _map.Technology.Set(new SetUpgradesArgs([new UpgradePlace("Rhme")], [0], UpgradeState.Researched)),
            () => _map.Technology.Reset(TechnologyKind.Techtree),
        ];
        Assert.All(edits, edit => Assert.Equal(MapSettingsError.MapSettingsFile, Assert.Throws<RefusedException>(edit).Code));
        Assert.False(_map.Map.State().Dirty);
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
