using System.Diagnostics;
using System.Numerics;
using MoonwellEditor.Bridge;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>What follows from a change of the map's settings, on a map of 32 by 32 tiles.</summary>
public sealed class InfoEditsTests : IDisposable
{
    private const int Across = 32;

    private readonly MadeMap _map = new(TestGame.Export) { GameFiles = new NoGameFiles() };

    public InfoEditsTests() => PutFlat(_map, Across);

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
        Assert.True(Vector2.Distance(places[0], places[1]) >= 1024);
        Assert.Equal(places, TownRoom.Among(Terrain.State, places));

        Assert.True(_map.Map.Undo());
        Assert.Empty(Terrain.State.Things.All);
        Assert.Empty(Terrain.Info!.Players);
    }

    [Fact]
    public void New_players_without_room_for_a_town_get_places_of_their_own_near_the_middle()
    {
        Add([.. Enumerable.Range(0, 24)]);

        var places = StartsOn(Terrain);
        Assert.Equal(24, places.Distinct().Count());
        Assert.All(places, place => Assert.InRange(Vector2.Distance(place, places[0]), 0, 1536));

        Assert.True(_map.Map.Undo());
        Assert.Empty(Terrain.State.Things.All);
    }

    // The trees leave no room between them, so all places up to those beside them are looked at.
    [InstallFact]
    public void New_players_come_to_the_largest_map_in_time_though_it_is_full_of_trees()
    {
        const int Side = 245;
        using var map = new MadeMap();
        PutFlat(map, 480);
        map.Put([.. Enumerable.Range(0, Side * Side).Select(at => new DoodadData
        {
            TypeId = "LTlt".FromRawcode(),
            Position = new Vector3(4096 + (at % Side * 192), 4096 + (at / Side * 192), 0),
            Scale = Vector3.One,
            Life = 100,
        })]);
        Assert.Empty(StartsOn(map.Terrain));

        var clock = Stopwatch.StartNew();
        Add(map.Terrain, [.. Enumerable.Range(0, 24)]);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 10);

        var places = StartsOn(map.Terrain);
        Assert.Equal(24, places.Distinct().Count());
        Assert.Equal(places, TownRoom.Among(map.Terrain.State, places));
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
        Assert.Equal(new Vector2(640, 1280), Terrain.Info!.Players[0].StartPosition);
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

    public static TheoryData<string> OfTheTerrain => ["bounds", "tables", "tileset", "start"];

    [Theory]
    [MemberData(nameof(OfTheTerrain))]
    public void What_the_info_has_of_the_terrain_is_none_of_the_maps_settings(string what)
    {
        Add(0, 1, 2);
        _map.Map.Save();
        Assert.Equal((0, false), (Terrain.Changes(), Terrain.SettingsDiffer));

        Terrain.Do(edit => Change(edit, what));
        Assert.Equal((1, false), (Terrain.Changes(), Terrain.SettingsDiffer));

        Terrain.EditInfo((_, info) => info.MapName = "Another");
        Assert.Equal((1, true), (Terrain.Changes(), Terrain.SettingsDiffer));
        Assert.True(_map.Map.Undo());
        Assert.True(_map.Map.Undo());
        Assert.Equal((0, false), (Terrain.Changes(), Terrain.SettingsDiffer));

        Terrain.EditInfo((_, info) => info.MapName = "Another");
        Assert.Equal((0, true), (Terrain.Changes(), Terrain.SettingsDiffer));
        _map.Map.Save();
        Assert.Equal((0, false), (Terrain.Changes(), Terrain.SettingsDiffer));
    }

    private void Change(TerrainEdit edit, string what)
    {
        switch (what)
        {
            case "bounds":
                MapSize.Set(edit, new SetBoundsArgs(0, 0, 0, 0, 5, 5, 5, 5));
                break;
            case "tables":
                MapTables.Set(edit, new MapTables([new ItemTable(0, "Table", [])], [new RandomGroup(0, "Group", [], [])]));
                break;
            case "tileset":
                edit.SetInfo(info => info.Tileset = Tileset.Ashenvale);
                break;
            default:
                ThingEdits.Move(edit, new MoveArgs([new ThingSpot(StartOf(0), 640, 1280)]));
                break;
        }
    }

    private static void PutFlat(MadeMap map, int across)
    {
        map.Put(Grids.Flat(across + 1, across + 1));
        map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = (uint)across * 4, Height = (uint)across * 4, Cells = [.. Enumerable.Repeat((PathingType)0x40, across * across * 16)],
        });
        map.Put(new MapInfo(MapInfoFormatVersion.v31)
        {
            GameVersion = new Version(1, 32, 0, 0),
            GameDataVersion = GameDataVersion.TFT,
            CameraBounds = new Quadrilateral(0, 0, 0, 0),
            CameraBoundsComplements = new RectangleMargins(4, 4, 4, 4),
            MapName = "Name",
        });
    }

    private static List<Vector2> StartsOn(TerrainPart terrain) =>
        [.. terrain.State.Things.All.Values.Where(thing => thing.IsStart()).Select(ThingEdits.PlaceOf)];

    private void Add(params int[] players) => Add(Terrain, players);

    private static void Add(TerrainPart terrain, int[] players) => terrain.EditInfo((_, info) => info.Players.AddRange(players.Select(player => new PlayerData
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
