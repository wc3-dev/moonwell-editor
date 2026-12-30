using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>What the other parts of the map are told when things on it get other names in the script.</summary>
public sealed class RenamedTests : IDisposable
{
    private readonly MadeMap _files = new(TestGame.Export);
    private readonly Follower _follower = new();
    private OpenMap? _map;

    private TerrainPart Terrain => (_map ??= new OpenMap(MapStore.Open(_files.Folder), map =>
        [new ObjectsPart(map, TestGame.Export), map.Strings, new TerrainPart(map, new NoGameFiles()), _follower])).Part<TerrainPart>();

    [Fact]
    public void A_renamed_region_or_camera_is_told_by_its_name_in_the_script()
    {
        var region = Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64, Name: "Old")));
        var camera = Terrain.Do(edit => MarkEdits.Set(edit, new SetCameraArgs(X: 0, Y: 0, Name: "Old")));
        Assert.Empty(_follower.Told);

        Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(region, Right: 128, Name: "Spawn Point")));
        Terrain.Do(edit => MarkEdits.Set(edit, new SetCameraArgs(camera, Name: "Close Up")));

        Assert.Equal([("gg_rct_Old", "gg_rct_Spawn_Point"), ("gg_cam_Old", "gg_cam_Close_Up")], _follower.Told);
    }

    [Fact]
    public void What_changes_no_name_in_the_script_is_not_told()
    {
        var region = Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64, Name: "Spawn Point")));

        Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(region, Right: 128)));
        Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(region, Name: "Spawn_Point")));
        Terrain.Do(edit => MarkEdits.Remove(edit, new MarksArgs([region], [])));

        Assert.Empty(_follower.Told);
    }

    // As another program can make them. The triggers cannot tell which of the two they name, and the script has the other one still.
    [Fact]
    public void A_name_that_another_region_has_too_stays_that_ones()
    {
        var file = new MapRegions(MapRegionsFormatVersion.v5);
        file.Regions.AddRange([New("Old"), New("Old")]);
        _files.Put(file);

        Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(1, Name: "First")));
        Assert.Empty(_follower.Told);
        Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(2, Name: "Second")));

        Assert.Equal([("gg_rct_Old", "gg_rct_Second")], _follower.Told);

        static Region New(string name) => new() { Name = name, Right = 64, Top = 64, AmbientSound = "" };
    }

    // Its type is in its name.
    [Fact]
    public void A_unit_of_another_type_is_told_by_its_new_name()
    {
        _files.Put([.. new[] { "hfoo", "Hpal", "hfoo" }.Select(id =>
            new UnitData { TypeId = id.FromRawcode(), SkinId = id.FromRawcode(), HeroLevel = 1 })]);

        Terrain.Do(edit => ThingEdits.Replace(edit, new ReplaceThingsArgs(ThingKind.Unit, "hfoo", "Hpal", true, false)));

        Assert.Equal(
            [("gg_unit_Hpal_0002", "gg_unit_hfoo_0002"), ("gg_unit_hfoo_0001", "gg_unit_Hpal_0001"), ("gg_unit_hfoo_0003", "gg_unit_Hpal_0003")],
            _follower.Told.OrderBy(told => told.Before, StringComparer.Ordinal));
    }

    public void Dispose() => _files.Dispose();

    // Another part of the map.
    private sealed class Follower : IMapPart
    {
        public List<(string Before, string Now)> Told { get; } = [];

        public string Name => "follower";

        public IReadOnlyList<string> Problems => [];

        public int Changes() => 0;

        public void Write(SaveFiles save)
        {
        }

        public void Saved()
        {
        }

        public void Follow(Edit edit, IReadOnlyDictionary<string, string> names) =>
            Told.AddRange(names.Select(name => (name.Key, name.Value)));
    }
}
