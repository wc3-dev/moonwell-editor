using War3Net.Build.Info;

namespace MoonwellEditor.MapSettings.Tests;

/// <summary>The map's players, forces and priorities.</summary>
public sealed class PlayerSettingsTests : IDisposable
{
    private readonly SettingsMap _map = new();

    private string Script => _map.Text("war3map.j")!;

    public void Dispose() => _map.Dispose();

    [Fact]
    public void All_players_show_and_those_the_map_has_not_as_they_would_be()
    {
        var view = _map.Players.View();

        Assert.Equal(24, view.Players.Count);
        Assert.Equal(new MapPlayer(0, "Player 1", MapPlayerController.User, MapPlayerRace.Human, false, MapPlayerSkin.Selected), view.Players[0]);
        Assert.Equal(new MapPlayer(5, "Player 6", MapPlayerController.None, MapPlayerRace.Orc, false, MapPlayerSkin.Selected), view.Players[5]);
        Assert.Equal((false, false, "Force 1"), (view.CustomForces, view.Fixed, Assert.Single(view.Forces).Name));
    }

    [Fact]
    public void A_player_comes_with_all_that_is_said_of_it_and_goes_again()
    {
        _map.Players.Set(
        [
            new PlayerChange(9, "Nine", MapPlayerController.Computer, MapPlayerRace.Undead, true, MapPlayerSkin.Forsaken),
            new PlayerChange(3, Controller: MapPlayerController.User),
        ]);
        _map.Save();

        Assert.Equal([0, 3, 9], _map.Info.Players.Select(player => player.Id));
        Assert.Equal(
            new MapPlayer(9, "Nine", MapPlayerController.Computer, MapPlayerRace.Undead, true, MapPlayerSkin.Forsaken), _map.Players.View().Players[9]);
        Assert.Equal("Player 4", _map.Players.View().Players[3].Name);
        Assert.Contains("SetPlayers( 3 )", Script, StringComparison.Ordinal);
        Assert.Contains("SetPlayerRaceSkin( Player(9), RACE_PREF_FORSAKEN )", Script, StringComparison.Ordinal);
        Assert.Equal(3, Script.Split("DefineStartLocation(").Length - 1);

        _map.Players.Set([new PlayerChange(9, Controller: MapPlayerController.None)]);

        Assert.Equal(MapPlayerController.None, _map.Players.View().Players[9].Controller);
        Assert.True(_map.Map.Undo());
        Assert.Equal("Nine", _map.Players.View().Players[9].Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_script_has_the_start_location_of_a_player_who_comes_after_the_last_one_went(bool lua)
    {
        using var map = new SettingsMap(lua: lua);
        var name = lua ? "war3map.lua" : "war3map.j";
        var blank = map.Text(name)!;
        map.Players.Set([new PlayerChange(0, Controller: MapPlayerController.None)]);
        Assert.Equal("", map.Save());
        Assert.DoesNotContain("DefineStartLocation(", map.Text(name), StringComparison.Ordinal);

        map.Players.Set([new PlayerChange(2, Controller: MapPlayerController.User), new PlayerChange(5, Controller: MapPlayerController.Computer)]);

        Assert.Equal("", map.Save());
        string[] starts =
        [
            .. map.Info.Players.Select(player => player.StartPosition)
                .Select((at, place) => FormattableString.Invariant($"{place}, {at.X:0.0}, {at.Y:0.0}"))
                .Select(start => lua ? $"DefineStartLocation({start})" : $"call DefineStartLocation( {start} )"),
        ];
        Assert.Equal(2, starts.Length);
        Assert.Equal(AroundStarts(blank), AroundStarts(map.Text(name)!));
        Assert.Equal(starts, Lines(map.Text(name)!).Where(line => line.Contains("DefineStartLocation(", StringComparison.Ordinal)).Select(line => line.Trim()));

        static string[] Lines(string script) => script.ReplaceLineEndings("\n").Split('\n');

        static (string, string) AroundStarts(string script)
        {
            var lines = Lines(script);
            bool IsStart(string line) => line.Contains("DefineStartLocation(", StringComparison.Ordinal);
            return (lines[Array.FindIndex(lines, IsStart) - 1], lines[Array.FindLastIndex(lines, IsStart) + 1]);
        }
    }

    [Theory]
    [InlineData(32)]
    [InlineData(-1)]
    public void A_player_with_a_number_that_no_force_has_room_for_does_not_keep_the_others_from_showing(int number)
    {
        _map.PutInfo(info => info.Players.Add(new PlayerData(number)
        {
            AllyLowPriorityFlags = new(1), AllyHighPriorityFlags = new(0), EnemyLowPriorityFlags = new(0), EnemyHighPriorityFlags = new(0),
        }));

        var view = _map.Players.View();
        Assert.Equal(MapPlayerController.User, view.Players[0].Controller);
        Assert.Equal([0], Assert.Single(view.Forces).Players);
        Assert.Empty(view.AllyPriorities);
        Assert.Equal([0], _map.Technology.View().Players);
    }

    [Fact]
    public void A_race_to_choose_says_so_in_the_flags_too()
    {
        _map.Players.Set([new PlayerChange(0, Race: MapPlayerRace.Selectable)]);
        Assert.True(_map.Info.Players[0].Flags.HasFlag(PlayerFlags.RaceSelectable));

        _map.Players.Set([new PlayerChange(0, Race: MapPlayerRace.Orc)]);
        Assert.False(_map.Info.Players[0].Flags.HasFlag(PlayerFlags.RaceSelectable));
    }

    [Theory]
    [InlineData(MapPlayerRace.Selectable)]
    [InlineData(MapPlayerRace.Orc)]
    public void A_player_who_gets_another_race_keeps_a_fixed_start(MapPlayerRace race)
    {
        _map.Players.Set([new PlayerChange(0, FixedStart: true)]);

        _map.Players.Set([new PlayerChange(0, Race: race)]);

        Assert.True(_map.Players.View().Players[0].FixedStart);
        _map.Save();
        Assert.Equal((race, true), (_map.Players.View().Players[0].Race, _map.Info.Players[0].Flags.HasFlag(PlayerFlags.FixedStartPosition)));
    }

    // The forces of a map can have the numbers of their own players alone.
    [Fact]
    public void A_new_player_whom_no_force_has_is_in_the_first()
    {
        _map.PutInfo(info =>
        {
            info.Forces[0].Players = new(1 << 0);
            info.Forces.Add(new ForceData { Name = "Others", Players = new(1 << 5) });
        });

        _map.Players.Set([new PlayerChange(3, Controller: MapPlayerController.User), new PlayerChange(5, Controller: MapPlayerController.User)]);
        _map.Save();

        Assert.Equal(new[] { 0b1001, 0b100000 }, _map.Info.Forces.Select(force => (int)force.Players));
        Assert.Equal(["0, 3", "5"], _map.Players.View().Forces.Select(force => string.Join(", ", force.Players)));
    }

    [Fact]
    public void Forces_come_and_go_and_take_players()
    {
        _map.Players.Set([.. Enumerable.Range(0, 4).Select(number => new PlayerChange(number, Controller: MapPlayerController.User))]);
        _map.Players.Use(new UseForcesArgs(Custom: true, Fixed: true));
        _map.Players.AddForce();
        _map.Players.Move([2, 3], 1);
        _map.Players.SetForce(new SetForceArgs(1, "Others", [MapForceShare.Allied, MapForceShare.AdvancedControl]));

        var view = _map.Players.View();
        Assert.Equal((true, true), (view.CustomForces, view.Fixed));
        Assert.Equal([0, 1], view.Forces[0].Players);
        Assert.Equal(("Others", 2), (view.Forces[1].Name, view.Forces[1].Players.Count));
        Assert.Equal(
            [MapForceShare.Allied, MapForceShare.Vision, MapForceShare.Control, MapForceShare.AdvancedControl], view.Forces[1].Shares);
        _map.Save();
        Assert.Contains("SetPlayerTeam( Player(3), 1 )", Script, StringComparison.Ordinal);
        Assert.Contains("SetPlayerAllianceStateFullControlBJ( Player(2), Player(3), true )", Script, StringComparison.Ordinal);

        _map.Players.AddForce();
        Assert.Equal(["Force 1", "Others", "Force 2"], _map.Players.View().Forces.Select(force => force.Name));
        _map.Players.RemoveForce(2);
        _map.Players.RemoveForce(1);
        Assert.Equal([0, 1, 2, 3], Assert.Single(_map.Players.View().Forces).Players);
        Assert.Equal(ObjectsError.BadValue, Assert.Throws<RefusedException>(() => _map.Players.RemoveForce(0)).Code);
        Assert.Equal(MapSettingsError.NoSetting, Assert.Throws<RefusedException>(() => _map.Players.Move([7], 0)).Code);

        _map.Players.Use(new UseForcesArgs(Custom: false));
        Assert.Equal((false, false), (_map.Players.View().CustomForces, _map.Players.View().Fixed));
        Assert.Equal(-1, (int)Assert.Single(_map.Info.Forces).Players);
    }

    [Fact]
    public void Priorities_are_low_or_high_or_none()
    {
        _map.Players.Set([.. Enumerable.Range(0, 3).Select(number => new PlayerChange(number, Controller: MapPlayerController.User))]);
        _map.Players.Set(new SetPrioritiesArgs(false, [.. _map.Players.View().AllyPriorities.Select(each => each with { Priority = MapPriority.None })]));
        _map.Players.Set(new SetPrioritiesArgs(false, [new StartPriority(0, 1, MapPriority.Low), new StartPriority(0, 2, MapPriority.High)]));
        _map.Players.Set(new SetPrioritiesArgs(true, [new StartPriority(1, 0, MapPriority.High)]));
        _map.Save();

        var view = _map.Players.View();
        Assert.Equal([new StartPriority(0, 1, MapPriority.Low), new StartPriority(0, 2, MapPriority.High)], view.AllyPriorities);
        Assert.Equal([new StartPriority(1, 0, MapPriority.High)], view.EnemyPriorities);
        Assert.Contains("SetStartLocPrio( 0, 0, 1, MAP_LOC_PRIO_LOW )", Script, StringComparison.Ordinal);
        Assert.Contains("SetEnemyStartLocPrio( 1, 0, 0, MAP_LOC_PRIO_HIGH )", Script, StringComparison.Ordinal);

        _map.Players.Set(new SetPrioritiesArgs(false, [.. view.AllyPriorities.Select(each => each with { Priority = MapPriority.None })]));
        _map.Players.Set(new SetPrioritiesArgs(true, [new StartPriority(1, 0, MapPriority.None)]));
        Assert.False(_map.Info.MapFlags.HasFlag(MapFlags.ModifyAllyPriorities));

        // World Editor leaves what was in memory where there is no player.
        _map.PutInfo(info => info.Players[0].AllyLowPriorityFlags[20] = true);
        _map.Players.Set(new SetPrioritiesArgs(false, [new StartPriority(0, 1, MapPriority.None)]));
        Assert.False(_map.Info.MapFlags.HasFlag(MapFlags.ModifyAllyPriorities));
    }

    [Fact]
    public void Users_who_are_new_are_to_start_near_one_another_where_the_map_has_no_priorities_of_its_own()
    {
        _map.Players.Set([new PlayerChange(1, Controller: MapPlayerController.User), new PlayerChange(2, Controller: MapPlayerController.Computer)]);
        _map.Save();

        Assert.Equal([new StartPriority(0, 1, MapPriority.High), new StartPriority(1, 0, MapPriority.High)], _map.Players.View().AllyPriorities);
        Assert.False(_map.Info.MapFlags.HasFlag(MapFlags.ModifyAllyPriorities));
        Assert.Contains("SetStartLocPrio( 1, 0, 0, MAP_LOC_PRIO_HIGH )", Script, StringComparison.Ordinal);
    }

    [Fact]
    public void Nobody_has_a_priority_for_a_player_who_is_new()
    {
        _map.Players.Set([.. Enumerable.Range(0, 3).Select(number => new PlayerChange(number, Controller: MapPlayerController.User))]);
        _map.Players.Set(new SetPrioritiesArgs(false, [new StartPriority(0, 1, MapPriority.Low), new StartPriority(0, 2, MapPriority.High)]));

        _map.Players.Set([new PlayerChange(2, Controller: MapPlayerController.None)]);
        _map.Players.Set([new PlayerChange(2, Controller: MapPlayerController.User)]);

        Assert.Equal([new StartPriority(0, 1, MapPriority.Low)], _map.Players.View().AllyPriorities);
    }

    [Fact]
    public void A_new_player_with_a_name_has_one_entry_in_the_strings()
    {
        _map.Players.Set([new PlayerChange(4, Name: "Fifth", Controller: MapPlayerController.Computer)]);
        _map.Save();

        Assert.Equal("Fifth", _map.Players.View().Players[4].Name);
        Assert.DoesNotContain("Player 5", _map.Text("war3map.wts"), StringComparison.Ordinal);
    }
}
