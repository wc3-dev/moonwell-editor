using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.MapScript;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings.Tests;

/// <summary>
/// What is placed on a map from an older World Editor, when a setting gives its info the latest format: how the files of the placed things
/// and the cameras are laid out goes by the info alone.
/// </summary>
public sealed class OlderMapTests : IDisposable
{
    // Long enough to be read as the three angles that a newer file has before the name.
    private const string CameraName = "The camera of the first scene";

    private readonly SettingsMap _map = new();

    public void Dispose() => _map.Dispose();

    // The last World Editors of 1.28, of 1.30 and of 1.31, and the first one with skins, each with the format of its info. The neutral players
    // come right after the 12 or 24 that it knows.
    [Theory]
    [InlineData(6059, MapInfoFormatVersion.v18, MapWidgetsFormatVersion.v7, MapWidgetsSubVersion.v9)]
    [InlineData(6059, MapInfoFormatVersion.v25, MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11)]
    [InlineData(6061, MapInfoFormatVersion.v25, MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11)]
    [InlineData(6072, MapInfoFormatVersion.v28, MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v9)]
    [InlineData(6092, MapInfoFormatVersion.v31, MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11)]
    public void What_is_placed_stays_what_it_is_when_a_setting_raises_the_info(
        int editor, MapInfoFormatVersion format, MapWidgetsFormatVersion layout, MapWidgetsSubVersion sub)
    {
        Older(editor, format, layout, sub);
        string[] files = [MapInfo.FileName, MapUnits.FileName, MapDoodads.FileName, MapCameras.FileName];
        var before = files.Select(Bytes).ToList();

        Raise();
        _map.Map.Save();
        IsRaised();

        // Undone and made again over saves, and with an edit after it.
        Assert.True(_map.Map.Undo());
        _map.Map.Save();
        Assert.Equal(before, files.Select(Bytes));
        Assert.True(_map.Map.Redo());
        _map.Map.Save();
        IsRaised();
        _map.Set(SettingSheet.Water, "waterEdge", "50");
        _map.Save();
        IsRaised();

        // And once it was opened anew.
        _map.Set(SettingSheet.Water, "waterEdge", "60");
        _map.Save();
        IsRaised();
    }

    [Fact]
    public void A_raise_that_is_undone_before_a_save_leaves_nothing_to_save()
    {
        Older(6059, MapInfoFormatVersion.v25);

        Raise();
        Assert.True(_map.Map.Undo());

        Assert.False(_map.Map.State().Dirty);
        Assert.Empty(_map.Map.Save().Written);
    }

    [Fact]
    public void A_setting_that_an_older_info_has_a_place_for_leaves_the_other_files()
    {
        Older(6059, MapInfoFormatVersion.v25);

        _map.Set(SettingSheet.Options, "maskedAreas", "0");

        Assert.DoesNotContain(
            _map.Map.Save().Written, name => name is MapUnits.FileName or MapDoodads.FileName or MapCameras.FileName);
        Assert.Equal(12, UnitOwner.Of(Units().Units.Single(unit => !IsStart(unit))));
    }

    // Each has one more byte than War3Net would write back, or is none that it can read.
    [Theory]
    [InlineData(MapUnits.FileName, false)]
    [InlineData(MapUnits.FileName, true)]
    [InlineData(MapDoodads.FileName, false)]
    [InlineData(MapCameras.FileName, false)]
    [InlineData(MapCameras.FileName, true)]
    public void A_setting_that_needs_a_file_written_that_cannot_be_is_refused(string name, bool broken)
    {
        Older(6059, MapInfoFormatVersion.v25);
        _map.Put(name, broken ? [1, 2, 3] : [.. Bytes(name), 0]);
        string[] files = [MapInfo.FileName, MapUnits.FileName, MapDoodads.FileName, MapCameras.FileName];
        var before = files.Select(Bytes).ToList();

        var refused = Assert.Throws<RefusedException>(Raise);

        Assert.Contains(name, refused.Message, StringComparison.Ordinal);
        Assert.Equal((MapInfoFormatVersion.v25, false), (_map.Info.FormatVersion, _map.Map.State().CanUndo));

        // What the info has a place for goes on.
        _map.Set(SettingSheet.Options, "maskedAreas", "0");
        _map.Save();
        Assert.Equal(before[1..], files[1..].Select(Bytes));
    }

    // The neutral players have the numbers 12 to 15 in the units' file of such a map.
    [Fact]
    public void A_thirteenth_player_raises_the_info_of_a_map_for_12()
    {
        Older(6059, MapInfoFormatVersion.v25);

        _map.Players.Set([new PlayerChange(11, Controller: MapPlayerController.User)]);
        Assert.Equal(6059, (int)_map.Info.EditorVersion);
        _map.Players.Set([new PlayerChange(12, Controller: MapPlayerController.User)]);
        _map.Save();

        IsRaised();
        Assert.Equal([0, 11, 12], _map.Info.Players.Select(player => player.Id));
        Assert.Equal([0, 11, 12], Units().Units.Where(IsStart).Select(unit => unit.OwnerId).Order());
    }

    private void Raise() => _map.Set(SettingSheet.Water, "waterEdge", "40");

    // All of it as World Editor 3.0.1 reads it with such an info.
    private void IsRaised()
    {
        Assert.Equal((MapInfoFormatVersion.v39, 7003), (_map.Info.FormatVersion, (int)_map.Info.EditorVersion));
        var (units, doodads) = (Units(), Read(MapDoodads.FileName, reader => reader.ReadMapDoodads()));
        Assert.Equal((true, true), (units.UseNewFormat, doodads.UseNewFormat));
        Assert.True(units.FormatVersion >= MapWidgetsFormatVersion.v8 && doodads.FormatVersion >= MapWidgetsFormatVersion.v8);
        var creep = units.Units.Single(unit => !IsStart(unit));
        Assert.Equal((PlayerRules.NeutralHostile, "hfoo", 300), (UnitOwner.Of(creep), creep.SkinId.ToRawcode(), creep.HP));
        var tree = Assert.Single(doodads.Doodads);
        Assert.Equal(("LTlt", 90, -1), (tree.SkinId.ToRawcode(), tree.Life, tree.MapItemTableId));
        var cliff = Assert.Single(doodads.SpecialDoodads);
        Assert.Equal(("COhd", 1, new System.Drawing.Point(5, 6)), (cliff.TypeId.ToRawcode(), cliff.Variation, cliff.Position));
        Assert.Equal((CameraName, 0, 70), (Camera().Name, Camera().LocalPitch, Camera().FieldOfView));
    }

    private static bool IsStart(UnitData unit) => unit.TypeId == "sloc".FromRawcode();

    private MapUnits Units() => Read(MapUnits.FileName, reader => reader.ReadMapUnits());

    // As World Editor does: by the info alone.
    private Camera Camera() => Assert.Single(Read(MapCameras.FileName, reader =>
    {
        var file = new MapCameras((MapCamerasFormatVersion)reader.ReadInt32(), CamerasFile.HasLocalAngles(_map.Info));
        for (var left = reader.ReadInt32(); left > 0; left--)
        {
            file.Cameras.Add(reader.ReadCamera(file.FormatVersion, file.UseNewFormat));
        }

        Assert.Equal(reader.BaseStream.Length, reader.BaseStream.Position);
        return file.Cameras;
    }));

    private byte[] Bytes(string name) => MapStore.Open(_map.Location).Read(name)!;

    private T Read<T>(string name, Func<BinaryReader, T> read)
    {
        using var reader = new BinaryReader(new MemoryStream(Bytes(name)));
        return read(reader);
    }

    private void Older(
        int editor,
        MapInfoFormatVersion format,
        MapWidgetsFormatVersion layout = MapWidgetsFormatVersion.v8,
        MapWidgetsSubVersion sub = MapWidgetsSubVersion.v11) => Older(_map, editor, format, layout, sub);

    // Gives a map the files that such a World Editor wrote: a creep, a tree and a camera.
    private static void Older(SettingsMap map, int editor, MapInfoFormatVersion format, MapWidgetsFormatVersion layout, MapWidgetsSubVersion sub)
    {
        var skins = editor >= 6092;
        var creep = new UnitData
        {
            TypeId = "hfoo".FromRawcode(), SkinId = "hfoo".FromRawcode(), Position = new Vector3(512, 512, 0), Scale = Vector3.One,
            HP = 300, MP = -1, HeroLevel = 1, TargetAcquisition = -1, MapItemTableId = -1, CustomPlayerColorId = -1,
            WaygateDestinationRegionId = -1, RandomData = new RandomUnitAny(), Flags = 2, CreationNumber = 1,
            OwnerId = editor >= 6060 ? PlayerRules.NeutralHostile : 12,
        };
        var start = new UnitData
        {
            TypeId = "sloc".FromRawcode(), SkinId = "sloc".FromRawcode(), Scale = Vector3.One, HP = -1, MP = -1, HeroLevel = 1,
            TargetAcquisition = -1, MapItemTableId = -1, CustomPlayerColorId = -1, WaygateDestinationRegionId = -1,
            RandomData = new RandomUnitAny(), Flags = 2,
        };
        var tree = new DoodadData
        {
            TypeId = "LTlt".FromRawcode(), SkinId = "LTlt".FromRawcode(), Position = new Vector3(-512, 512, 0), Scale = Vector3.One,
            State = DoodadState.Normal, Life = 90, CreationNumber = 1,
        };
        var cliff = new SpecialDoodadData { TypeId = "COhd".FromRawcode(), Variation = 1, Position = new System.Drawing.Point(5, 6) };
        var camera = new Camera { Name = CameraName, TargetDistance = 1650, FieldOfView = 70, AngleOfAttack = 304, FarClippingPlane = 5000 };
        map.PutInfo(info =>
        {
            info.EditorVersion = (EditorVersion)editor;
            info.FormatVersion = format;
        });
        map.Put(MapUnits.FileName, Written(writer => writer.Write(new MapUnits(layout, sub, skins) { Units = { start, creep } })));
        map.Put(MapDoodads.FileName, Written(writer => writer.Write(new MapDoodads(layout, MapWidgetsSubVersion.v11, skins)
        {
            Doodads = { tree },
            SpecialDoodads = { cliff },
        })));
        map.Put(MapCameras.FileName, Written(writer => writer.Write(
            new MapCameras(MapCamerasFormatVersion.v0, format >= MapInfoFormatVersion.v28) { Cameras = { camera } })));
    }

    private static byte[] Written(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            write(writer);
        }

        return stream.ToArray();
    }
}
