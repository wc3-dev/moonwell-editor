using System.Numerics;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>Near whom each player starts where teams are placed together, as World Editor works it out from where the start locations stand.</summary>
public sealed class StartPrioritiesTests : IDisposable
{
    // Around the first, whose nearest one is 1,024 away: one a quarter farther, one not half farther, and one farther than that.
    private static readonly Vector2[] Places = [new(2048, 2048), new(3072, 2048), new(2048, 3328), new(2048, 576), new(416, 2048)];

    private const int Computer = 9;

    private readonly MadeMap _map = new(TestGame.Export) { GameFiles = new NoGameFiles() };

    public void Dispose() => _map.Dispose();

    [InstallFact]
    public void The_games_own_maps_have_them()
    {
        var (maps, pairs, differ) = (0, 0, new List<string>());
        foreach (var map in InstallMaps.All.Concat(InstallMaps.Campaigns))
        {
            using var reader = new BinaryReader(new MemoryStream(InstallMaps.Open(map).Read(MapInfo.FileName)!));
            var info = reader.ReadMapInfo();
            var before = info.Players.Select(PrioritiesOf).ToList();
            if (StartPriorities.AreOwn(info))
            {
                continue;
            }

            StartPriorities.WorkOut(info);
            maps++;
            pairs += StartPriorities.Starts(info).Count() is var users ? users * (users - 1) : 0;
            differ.AddRange(before.SequenceEqual(info.Players.Select(PrioritiesOf)) ? [] : [map]);
        }

        Assert.Empty(differ);
        Assert.True(maps > 290, $"Only {maps} maps");
        Assert.True(pairs > 2000, $"Only {pairs} pairs");
    }

    [Fact]
    public void They_follow_a_start_location_that_is_moved()
    {
        Put();
        _map.Terrain.EditInfo((_, info) => info.MapName = "Another");
        Assert.Equal((0, 0), Ally(0));

        Move(1, new Vector2(3840, 2048));
        Assert.Equal((Mask(2, 3), Mask(1, 4)), Ally(0));
        Assert.Equal((Mask(0), Mask(2, 3)), Ally(4));
        Assert.Equal((Mask(5, 6), Mask(0, 7)), Ally(Computer));

        Move(1, Places[1]);
        Assert.Equal((Mask(1, 2), Mask(3)), Ally(0));

        _map.Map.Undo();
        _map.Map.Undo();
        Assert.Equal((0, 0), Ally(0));
    }

    [Fact]
    public void They_follow_the_users_who_come_and_go()
    {
        Put();
        _map.Terrain.EditInfo((_, info) => info.Players.RemoveAll(player => player.Id == 1));
        Assert.Equal((Mask(2, 3), Mask(4)), Ally(0));

        _map.Terrain.EditInfo((_, info) => info.Players.Single(player => player.Id == 2).Controller = PlayerController.Computer);
        Assert.Equal((Mask(3, 4), 0), Ally(0));

        _map.Terrain.EditInfo((_, info) => info.Players.Single(player => player.Id == Computer).Controller = PlayerController.User);
        Assert.Equal((Mask(Computer), 0), Ally(0));
    }

    [Fact]
    public void A_maps_own_stay()
    {
        Put(MapFlags.ModifyAllyPriorities);

        Move(1, new Vector2(3840, 2048));

        Assert.Equal((0, 0), Ally(0));
    }

    private static int Mask(params int[] players) => players.Aggregate(0, (mask, player) => mask | (1 << player));

    private static (int High, int Low, int EnemyHigh, int EnemyLow) PrioritiesOf(PlayerData player) => (
        player.AllyHighPriorityFlags, player.AllyLowPriorityFlags, player.EnemyHighPriorityFlags ?? new Bitmask32(0), player.EnemyLowPriorityFlags ?? new Bitmask32(0));

    private (int High, int Low) Ally(int player) =>
        PrioritiesOf(_map.Terrain.Info!.Players.Single(each => each.Id == player)) is var all ? (all.High, all.Low) : default;

    private void Move(int player, Vector2 to) => _map.Terrain.Do(edit =>
        ThingEdits.Move(edit, new MoveArgs([new ThingSpot(edit.State.StartOf(player)!.Value, to.X, to.Y)])));

    // A map that says of no user near whom it starts, and of a player of the computer, who stands nearest to the first, what was in memory.
    private void Put(MapFlags flags = 0)
    {
        List<(int Player, Vector2 At)> starts = [.. Places.Select((at, player) => (player, at)), (Computer, new Vector2(2048, 2304))];
        var info = new MapInfo(MapInfoFormatVersion.v31)
        {
            GameVersion = new Version(1, 32, 0, 0),
            GameDataVersion = GameDataVersion.TFT,
            CameraBounds = new Quadrilateral(0, 0, 0, 0),
            CameraBoundsComplements = new RectangleMargins(4, 4, 4, 4),
            MapName = "Name",
            MapFlags = flags,
        };
        info.Players.AddRange(starts.Select(start => new PlayerData
        {
            Id = start.Player,
            Name = "",
            Controller = start.Player == Computer ? PlayerController.Computer : PlayerController.User,
            StartPosition = start.At,
            AllyLowPriorityFlags = new Bitmask32(start.Player == Computer ? Mask(0, 7) : 0),
            AllyHighPriorityFlags = new Bitmask32(start.Player == Computer ? Mask(5, 6) : 0),
            EnemyLowPriorityFlags = new Bitmask32(0),
            EnemyHighPriorityFlags = new Bitmask32(0),
        }));
        _map.Put(Grids.Flat(33, 33));
        _map.Put(info);
        _map.Put([.. starts.Select(start => new UnitData
        {
            TypeId = ThingRules.StartLocation.FromRawcode(), OwnerId = start.Player, Position = new Vector3(start.At, 0), Scale = Vector3.One,
        })]);
    }
}
