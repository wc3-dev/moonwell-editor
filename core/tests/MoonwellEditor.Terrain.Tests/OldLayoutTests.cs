using System.Numerics;
using MoonwellEditor.Bridge;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>
/// The files of an older map have no room for some of what a newer one holds. It is refused there, so that what the page shows
/// is what a save writes.
/// </summary>
public sealed class OldLayoutTests
{
    [Theory]
    [InlineData(MapInfoFormatVersion.v18)]
    [InlineData(MapInfoFormatVersion.v25)]
    public void Item_tables_are_in_the_file_after_a_save_or_refused(MapInfoFormatVersion layout)
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Info(layout));
        var tables = new MapTables([new ItemTable(0, "Camp", [new DropSet([new Chance("ratf", 100)])])], []);

        try
        {
            made.Terrain.Do(edit => MapTables.Set(edit, tables));
        }
        catch (RefusedException refused)
        {
            Assert.Equal((MapInfoFormatVersion.v18, TerrainError.TerrainFile), (layout, refused.Code));
            return;
        }

        Assert.Single(MapTables.Of(made.Terrain.State.Info).Items);
        made.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, MapInfo.FileName)));
        Assert.Equal("Camp", Assert.Single(reader.ReadMapInfo().RandomItemTables!).Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_skin_is_in_the_file_after_a_save_or_refused(bool skins)
    {
        using var made = Map(skins);
        var number = Assert.Single(made.Terrain.State.Things.All).Key;

        try
        {
            made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([number], new ThingValues(Skin: "Hpal"))));
        }
        catch (RefusedException refused)
        {
            Assert.Equal((false, TerrainError.TerrainFile), (skins, refused.Code));

            // Its own looks are what it has already.
            made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([number], new ThingValues(Skin: "", Health: 50))));
            Assert.Equal(("hfoo", 50), (made.Terrain.Properties(number).Skin, made.Terrain.Properties(number).Health));
            return;
        }

        Assert.Equal("Hpal", made.Terrain.Properties(number).Skin);
        made.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, MapUnits.FileName)));
        Assert.Equal("Hpal", Assert.Single(reader.ReadMapUnits().Units).SkinId.ToRawcode());
    }

    [Fact]
    public void A_thing_pasted_where_there_is_no_room_for_its_skin_is_shown_as_it_will_be_saved()
    {
        using var from = Map(skins: true);
        using var to = Map(skins: false);
        var number = Assert.Single(from.Terrain.State.Things.All).Key;
        from.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([number], new ThingValues(Skin: "Hpal"))));
        var clip = TerrainClip.Of(from.Terrain.State, new CopyThingsArgs([number]));

        var pasted = Assert.Single(to.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(0, 0, new PasteParts(false, false, false, false, true)))));

        Assert.Equal("hfoo", to.Terrain.Properties(pasted).Skin);
    }

    [Fact]
    public void A_raised_file_has_skins_where_the_map_has_them()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put(Info(MapInfoFormatVersion.v31));
        made.Put(MapUnits.FileName, Footman(skins: true));
        made.Put(new MapDoodads(MapWidgetsFormatVersion.v7, MapWidgetsSubVersion.v9, useNewFormat: false));
        var tree = made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Destructable, "LTlt", 0, [new PlaceSpot(1024, 1024)])))[0];

        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([tree], new ThingValues(Drops: [new DropSet([new Chance("ratf", 60)])]))));
        made.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, MapDoodads.FileName)));
        var saved = reader.ReadMapDoodads();
        Assert.Equal((MapWidgetsFormatVersion.v8, true), (saved.FormatVersion, saved.UseNewFormat));
    }

    // As a setting does that the info has no place for. The map is from before 1.29, where the neutral hostile player is 12.
    [Fact]
    public void What_is_placed_and_edited_once_the_info_is_raised_is_laid_out_as_that_says()
    {
        using var made = Map(skins: false);
        var info = Info(MapInfoFormatVersion.v25);
        info.EditorVersion = (EditorVersion)6059;
        made.Put(info);
        var (terrain, footman) = (made.Terrain, Assert.Single(made.Terrain.State.Things.All).Key);
        terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([footman], new ThingValues(Owner: PlayerRules.NeutralHostile))));
        made.Map.Save();
        Assert.Equal(12, Assert.Single(Saved().Units).OwnerId);

        terrain.EditInfo((_, raised) => (raised.FormatVersion, raised.EditorVersion, raised.GameVersion) =
            (MapInfoFormatVersion.v39, (EditorVersion)7003, new Version(3, 0, 1, 24371)));
        terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, "hfoo", PlayerRules.NeutralPassive, [new PlaceSpot(1024, 1024)])));
        terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([footman], new ThingValues(Skin: "Hpal"))));
        terrain.Do(edit => { MarkEdits.Set(edit, new SetCameraArgs(Name: "Look", LocalPitch: 10)); });
        made.Map.Save();

        Assert.Equal(
            [(PlayerRules.NeutralHostile, "Hpal"), (PlayerRules.NeutralPassive, "hfoo")],
            Saved().Units.Select(unit => (unit.OwnerId, unit.SkinId.ToRawcode())));
        using (var cameras = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, MapCameras.FileName))))
        {
            Assert.Equal(10, Assert.Single(cameras.ReadMapCameras().Cameras).LocalPitch);
        }

        // Back to what it was, one after the other.
        while (made.Map.Undo())
        {
        }

        made.Map.Save();
        Assert.Equal((0, false), (Assert.Single(Saved().Units).OwnerId, Saved().UseNewFormat));
        Assert.Throws<RefusedException>(
            () => terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([footman], new ThingValues(Skin: "Hpal")))));

        MapUnits Saved()
        {
            using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, MapUnits.FileName)));
            return reader.ReadMapUnits();
        }
    }

    private static MadeMap Map(bool skins)
    {
        var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put(Info(skins ? MapInfoFormatVersion.v31 : MapInfoFormatVersion.v25));
        made.Put(MapUnits.FileName, Footman(skins));
        return made;
    }

    private static MapInfo Info(MapInfoFormatVersion layout)
    {
        using var reader = new BinaryReader(File.OpenRead(Fixtures.PathOf("small-terrain/war3map.w3i")));
        var info = reader.ReadMapInfo();
        info.FormatVersion = layout;
        return info;
    }

    // A units' file with a footman, in the layout before 1.32 or since.
    private static byte[] Footman(bool skins)
    {
        var footman = new UnitData
        {
            TypeId = "hfoo".FromRawcode(), SkinId = "hfoo".FromRawcode(), Position = new Vector3(512, 512, 0), Scale = Vector3.One,
            HP = -1, MP = -1, HeroLevel = 1, TargetAcquisition = -1, MapItemTableId = -1, CustomPlayerColorId = -1,
            WaygateDestinationRegionId = -1, RandomData = new RandomUnitAny(), Flags = 2, CreationNumber = 1,
        };
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(new MapUnits(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, skins) { Units = { footman } });
        }

        return stream.ToArray();
    }
}
