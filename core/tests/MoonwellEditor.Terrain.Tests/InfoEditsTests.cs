using MoonwellEditor.Bridge;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>What follows from a change of the map's settings, on a map of 32 by 32 tiles.</summary>
public sealed class InfoEditsTests : IDisposable
{
    private const int Across = 32;

    private readonly MadeMap _map = new(TestGame.Export) { GameFiles = new NoGameFiles() };

    public InfoEditsTests()
    {
        _map.Put(Grids.Flat(Across + 1, Across + 1));
        _map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = Across * 4, Height = Across * 4, Cells = [.. Enumerable.Repeat((PathingType)0x40, Across * Across * 16)],
        });
        _map.Put(new MapInfo(MapInfoFormatVersion.v31)
        {
            GameVersion = new Version(1, 32, 0, 0),
            GameDataVersion = GameDataVersion.TFT,
            CameraBounds = new Quadrilateral(0, 0, 0, 0),
            CameraBoundsComplements = new RectangleMargins(4, 4, 4, 4),
            MapName = "Name",
        });
    }

    private TerrainPart Terrain => _map.Terrain;

    private int StartOf(int player) => Terrain.State.StartOf(player) ?? -1;

    public void Dispose() => _map.Dispose();

    [Fact]
    public void An_info_that_is_left_as_it_was_is_no_edit()
    {
        Terrain.EditInfo((_, info) => info.MapName = "Name");

        Assert.False(_map.Map.State().CanUndo);
    }

    [Fact]
    public void A_new_player_gets_a_start_location_where_a_town_can_stand_apart_from_the_others()
    {
        Add(0, 1);

        var places = new[] { 0, 1 }.Select(player => ThingEdits.PlaceOf(Terrain.State.Need(StartOf(player)))).ToList();
        Assert.Equal(places, Terrain.Info!.Players.Select(player => player.StartPosition));
        Assert.True(System.Numerics.Vector2.Distance(places[0], places[1]) >= 1024);
        Assert.True(TownRoom.At(Terrain.State, places[1]));

        Assert.True(_map.Map.Undo());
        Assert.Empty(Terrain.State.Things.All);
        Assert.Empty(Terrain.Info!.Players);
    }

    [Fact]
    public void A_player_who_goes_leaves_the_start_location_and_has_it_again_when_back()
    {
        Add(3);
        var number = StartOf(3);
        Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(number, 640, 1280)])));

        Terrain.EditInfo((_, info) => info.Players.Clear());
        Assert.Equal(number, StartOf(3));

        Add(3);
        Assert.Equal(number, StartOf(3));
        Assert.Equal(new System.Numerics.Vector2(640, 1280), Terrain.Info!.Players[0].StartPosition);
    }

    [Fact]
    public void Another_data_set_gives_the_objects_its_tables_at_once()
    {
        var objects = _map.Map.Part<ObjectsPart>();
        var version = _map.Map.VersionOf(objects);

        Terrain.EditInfo((_, info) => info.GameDataSet = GameDataSet.Melee);

        Assert.Equal("base", _map.Map.Options!.Values);
        Assert.NotEqual(version, version = _map.Map.VersionOf(objects));

        Assert.True(_map.Map.Undo());
        Assert.Equal("custom_v1", _map.Map.Options!.Values);
        Assert.NotEqual(version, _map.Map.VersionOf(objects));
    }

    [Fact]
    public void The_view_is_drawn_again_for_what_it_shows_of_the_settings_alone()
    {
        var number = Terrain.Drawn(GraphicsMode.Sd).Scene.Number;

        Terrain.EditInfo((_, info) => info.MapName = "Another");
        var (changes, drawing) = Terrain.Since(number, GraphicsMode.Sd);
        Assert.Null(drawing);

        Terrain.EditInfo((_, info) =>
        {
            info.MapFlags |= MapFlags.HasTerrainFog;
            info.FogEndZ = 4000;
        });
        (changes, drawing) = Terrain.Since(changes.Number, GraphicsMode.Sd);
        Assert.Equal(4000, drawing!.Scene.Fog!.End);
        Assert.Equal(drawing.Scene, changes.Scene);
    }

    [Fact]
    public void A_change_that_is_refused_halfway_changes_nothing()
    {
        Assert.Throws<RefusedException>(() => Terrain.EditInfo((_, info) =>
        {
            info.MapName = "Another";
            throw new RefusedException(TerrainError.NoType, "");
        }));

        Assert.Equal("Name", Terrain.Info!.MapName);
        Assert.False(_map.Map.State().CanUndo);
    }

    private void Add(params int[] players) => Terrain.EditInfo((_, info) => info.Players.AddRange(players.Select(player => new PlayerData
    {
        Id = player,
        Name = "",
        Controller = PlayerController.User,
        AllyLowPriorityFlags = new Bitmask32(0),
        AllyHighPriorityFlags = new Bitmask32(0),
        EnemyLowPriorityFlags = new Bitmask32(0),
        EnemyHighPriorityFlags = new Bitmask32(0),
    })));
}
