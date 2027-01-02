using MoonwellEditor.MapScript;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>Which objects make a map one that needs the expansion, as in the maps that World Editor saves (3.0.1).</summary>
public sealed class ExpansionTests : IDisposable
{
    private readonly TempMap _files = TempMap.Of(null);
    private readonly OpenMap _map;

    public ExpansionTests()
    {
        File.WriteAllBytes(Location, BlankMap.Bytes(lua: false));
        _map = MadeMap.Open(MapStore.Open(Location), TestGame.Export, new NoGameFiles());
    }

    private string Location => Path.Combine(_files.Folder, "map.w3x");

    private ObjectsPart Objects => _map.Part<ObjectsPart>();

    public void Dispose() => _files.Dispose();

    [Theory]
    [InlineData(ObjectKind.Ability, "AHhb", true)]
    [InlineData(ObjectKind.Buff, "BHbd", true)]
    [InlineData(ObjectKind.Upgrade, "Rhme", true)]
    [InlineData(ObjectKind.Unit, "hfoo", false)]
    [InlineData(ObjectKind.Item, "ratf", false)]
    [InlineData(ObjectKind.Destructable, "LTlt", false)]
    [InlineData(ObjectKind.Doodad, "ZPlp", false)]
    public void Custom_abilities_buffs_and_upgrades_do_and_the_others_do_not(ObjectKind kind, string type, bool needs)
    {
        Assert.Equal((false, MapWidgetsSubVersion.v9), Saved());

        Objects.Create(kind, type);
        Assert.False(_map.Part<TerrainPart>().SettingsDiffer);
        Assert.Equal(needs ? (true, MapWidgetsSubVersion.v11) : (false, MapWidgetsSubVersion.v9), Saved());

        Assert.True(_map.Undo());
        Assert.Equal((false, MapWidgetsSubVersion.v9), Saved());
        Assert.True(_map.Redo());
        Assert.Equal(needs, Saved().Marked);
    }

    [Fact]
    public void So_does_a_standard_ability_that_is_changed()
    {
        Objects.Set(ObjectKind.Ability, "AHhb", [new NewValue("anam", 0, "Another")]);

        Assert.Equal((true, MapWidgetsSubVersion.v11), Saved());
    }

    // The editor made such maps until 0.5. One whose info cannot be written back can be edited as before.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_map_that_has_them_without_the_mark_gets_it_with_any_edit_of_the_terrain_when_it_can(bool can)
    {
        Objects.Create(ObjectKind.Ability, "AHhb");
        _map.Save();
        var info = Info();
        info.MapFlags &= ~MapFlags.RequiresExpansion;
        var bytes = TerrainOutputs.Bytes(writer => writer.Write(info));
        if (!can)
        {
            bytes[bytes.AsSpan().IndexOf("TRIGSTR"u8)] = 0xFF; // no UTF-8
        }

        MapStore.Open(Location).Write([(MapInfo.FileName, bytes)]);
        var terrain = MadeMap.Open(MapStore.Open(Location), TestGame.Export, new NoGameFiles()).Part<TerrainPart>();

        terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(null, -256, -256, 256, 256, "Region")));

        Assert.Single(terrain.State.Regions.All);
        Assert.Equal(can, terrain.Info!.MapFlags.HasFlag(MapFlags.RequiresExpansion));
    }

    private (bool Marked, MapWidgetsSubVersion Units) Saved()
    {
        _map.Save();
        using var reader = new BinaryReader(new MemoryStream(MapStore.Open(Location).Read(MapUnits.FileName)!));
        return (Info().MapFlags.HasFlag(MapFlags.RequiresExpansion), reader.ReadMapUnits().SubVersion);
    }

    private MapInfo Info()
    {
        using var reader = new BinaryReader(new MemoryStream(MapStore.Open(Location).Read(MapInfo.FileName)!));
        return reader.ReadMapInfo();
    }
}
