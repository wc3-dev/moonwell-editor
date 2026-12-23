using MoonwellEditor.Files;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The map's files that hold its terrain and what is placed on it, as War3Net reads them. A file the map does not have is
/// null and means none of that kind; one that cannot be read is null too, and <paramref name="Problems"/> says why.
/// </summary>
/// <param name="Terrain">The ground, <c>war3map.w3e</c>.</param>
/// <param name="Doodads">The doodads and destructables, <c>war3map.doo</c>.</param>
/// <param name="Units">The units, items and start locations, <c>war3mapUnits.doo</c>.</param>
/// <param name="Regions">The regions, <c>war3map.w3r</c>.</param>
/// <param name="Cameras">The cameras, <c>war3map.w3c</c>.</param>
/// <param name="Info">The map's info, <c>war3map.w3i</c>: its bounds, its fog and its water's tint.</param>
/// <param name="Pathing">Where units can walk, fly and build, <c>war3map.wpm</c>.</param>
/// <param name="Shadows">
/// The shadows World Editor bakes for Classic, <c>war3map.shd</c>, as they are: a byte a quarter tile, 255 in shadow.
/// </param>
/// <param name="Problems">The files that could not be read, each with its reason.</param>
internal sealed record TerrainFiles(
    MapEnvironment? Terrain,
    MapDoodads? Doodads,
    MapUnits? Units,
    MapRegions? Regions,
    MapCameras? Cameras,
    MapInfo? Info,
    MapPathingMap? Pathing,
    byte[]? Shadows,
    IReadOnlyList<string> Problems)
{
    /// <summary>Reads the files of a map.</summary>
    public static TerrainFiles Read(IMapStore store)
    {
        var problems = new List<string>();
        return new TerrainFiles(
            Read(store, MapEnvironment.FileName, problems, reader => reader.ReadMapEnvironment()),
            Read(store, MapDoodads.FileName, problems, reader => reader.ReadMapDoodads()),
            Read(store, MapUnits.FileName, problems, reader => reader.ReadMapUnits()),
            Read(store, MapRegions.FileName, problems, reader => reader.ReadMapRegions()),
            Read(store, MapCameras.FileName, problems, reader => reader.ReadMapCameras()),
            Read(store, MapInfo.FileName, problems, reader => reader.ReadMapInfo()),
            Read(store, MapPathingMap.FileName, problems, reader => reader.ReadMapPathingMap()),
            Read(store, "war3map.shd", problems, reader => reader.ReadBytes((int)reader.BaseStream.Length)),
            problems);
    }

    // The archive may not give a file it lists (a protected map's bogus entry), and War3Net throws whatever a broken one
    // makes it throw.
    private static T? Read<T>(IMapStore store, string name, List<string> problems, Func<BinaryReader, T> read)
        where T : class
    {
        try
        {
            if (store.Read(name) is not { } bytes)
            {
                return null;
            }

            using var reader = new BinaryReader(new MemoryStream(bytes));
            return read(reader);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            problems.Add(Texts.Get("terrain.unreadable", ("name", name), ("reason", exception.Message)));
            return null;
        }
    }
}
