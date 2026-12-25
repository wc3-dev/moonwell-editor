using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The cameras' file, <c>war3map.w3c</c>. World Editor 1.31 gave a camera a local pitch, yaw and roll. Until 3.0 the file did not
/// say whether its cameras have them: that goes by the layout of the map's info, of which 28 came with 1.31.
/// </summary>
public static class CamerasFile
{
    /// <summary>Whether the cameras of a map have a local pitch, yaw and roll in their file.</summary>
    /// <param name="info">The map's info; null without one that can be read.</param>
    public static bool HasLocalAngles(MapInfo? info) => info == null || info.FormatVersion >= MapInfoFormatVersion.v28;

    /// <summary>
    /// Reads the file in the layout the map's info says, or else in the other one. War3Net tries the newer one first, in which a
    /// file in the older one can be read too when all of its names are long: with the first 12 letters of each as the angles.
    /// </summary>
    /// <param name="reader">Reads the file.</param>
    /// <param name="info">The map's info; null without one that can be read.</param>
    public static MapCameras Read(BinaryReader reader, MapInfo? info)
    {
        var start = reader.BaseStream.Position;
        if (!HasLocalAngles(info))
        {
            try
            {
                return WithoutLocalAngles(reader);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // War3Net throws whatever a file in another layout makes it throw.
                reader.BaseStream.Position = start;
            }
        }

        return reader.ReadMapCameras();
    }

    private static MapCameras WithoutLocalAngles(BinaryReader reader)
    {
        var file = new MapCameras((MapCamerasFormatVersion)reader.ReadInt32(), useNewFormat: false);
        for (var left = reader.ReadInt32(); left > 0; left--)
        {
            file.Cameras.Add(reader.ReadCamera(file.FormatVersion, file.UseNewFormat));
        }

        return file.FormatVersion == MapCamerasFormatVersion.v0 && reader.BaseStream.Position == reader.BaseStream.Length
            ? file
            : throw new InvalidDataException();
    }
}
