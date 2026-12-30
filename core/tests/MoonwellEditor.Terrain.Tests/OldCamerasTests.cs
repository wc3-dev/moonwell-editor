using MoonwellEditor.Bridge;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>
/// The cameras' file has had room for a local pitch, yaw and roll since 1.31, and does not say so itself: it has the layout
/// the map's World Editor reads.
/// </summary>
public sealed class OldCamerasTests
{
    // 25 is the info file's layout of The Frozen Throne, 31 that of 1.32.
    [Theory]
    [InlineData(MapInfoFormatVersion.v25, false)]
    [InlineData(MapInfoFormatVersion.v25, true)]
    [InlineData(MapInfoFormatVersion.v31, false)]
    [InlineData(MapInfoFormatVersion.v31, true)]
    public void The_first_camera_is_in_the_layout_of_the_map(MapInfoFormatVersion layout, bool empty)
    {
        using var made = Made(layout);
        if (empty)
        {
            made.Put(MapCameras.FileName, new byte[8]);
        }

        made.Terrain.Do(edit => { MarkEdits.Set(edit, new SetCameraArgs(X: 64, Y: 128, Name: "Look")); });
        made.Map.Save();

        // The version, how many there are, ten numbers, three more since 1.31, and the name with the NUL that ends it.
        var expected = 4 + 4 + (10 * 4) + (layout == MapInfoFormatVersion.v31 ? 3 * 4 : 0) + "Look".Length + 1;
        Assert.Equal(expected, File.ReadAllBytes(Path.Combine(made.Folder, MapCameras.FileName)).Length);
    }

    [Theory]
    [InlineData(MapInfoFormatVersion.v25)]
    [InlineData(MapInfoFormatVersion.v31)]
    public void Local_angles_are_in_the_file_after_a_save_or_refused(MapInfoFormatVersion layout)
    {
        using var made = Made(layout);
        made.Put(MapCameras.FileName, OneCamera(layout == MapInfoFormatVersion.v31));
        var number = Assert.Single(made.Terrain.State.Cameras.All).Key;

        try
        {
            made.Terrain.Do(edit => { MarkEdits.Set(edit, new SetCameraArgs(number, LocalPitch: 10, LocalYaw: 20, LocalRoll: 30)); });
        }
        catch (RefusedException refused)
        {
            Assert.Equal((MapInfoFormatVersion.v25, TerrainError.TerrainFile), (layout, refused.Code));

            // The page may send them with the others, as they are.
            made.Terrain.Do(edit => { MarkEdits.Set(edit, new SetCameraArgs(number, Roll: 5, LocalPitch: 0, LocalYaw: 0, LocalRoll: 0)); });
            Assert.Equal(5, made.Terrain.State.Cameras.Find(number)!.Roll);
            return;
        }

        made.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, MapCameras.FileName)));
        var saved = Assert.Single(reader.ReadMapCameras().Cameras);
        Assert.Equal((10, 20, 30), (saved.LocalPitch, saved.LocalYaw, saved.LocalRoll));
    }

    // Thirteen letters are enough to be read as three angles and a name of one letter. The third is an older map whose first
    // camera was written in the newer layout.
    [Theory]
    [InlineData(MapInfoFormatVersion.v25, false, "Camera 001")]
    [InlineData(MapInfoFormatVersion.v25, false, "Intro Camera 01")]
    [InlineData(MapInfoFormatVersion.v25, true, "Intro Camera 01")]
    [InlineData(MapInfoFormatVersion.v31, true, "Intro Camera 01")]
    public void A_name_is_read_whole(MapInfoFormatVersion layout, bool localAngles, string name)
    {
        using var made = Made(layout);
        made.Put(MapCameras.FileName, OneCamera(localAngles, name));

        var camera = Assert.Single(made.Terrain.State.Cameras.All).Value;

        Assert.Equal((name, 0, 0, 0), (camera.Name, camera.LocalPitch, camera.LocalYaw, camera.LocalRoll));
    }

    private static MadeMap Made(MapInfoFormatVersion layout)
    {
        var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        using var reader = new BinaryReader(File.OpenRead(Fixtures.PathOf("small-terrain/war3map.w3i")));
        var info = reader.ReadMapInfo();
        info.FormatVersion = layout;
        made.Put(info);
        return made;
    }

    private static byte[] OneCamera(bool localAngles, string name = "Look")
    {
        var camera = new Camera { Name = name, TargetDistance = 1650, FieldOfView = 70, FarClippingPlane = 5000, NearClippingPlane = 16 };
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(new MapCameras(MapCamerasFormatVersion.v0, localAngles) { Cameras = { camera } });
        }

        return stream.ToArray();
    }
}
