using MoonwellEditor.Files;
using MoonwellEditor.Model;

namespace MoonwellEditor.Map.Tests;

/// <summary>A copy of one of the install's maps, with a session and a terrain editor over it.</summary>
public sealed record EditedMap(TempFolder Folder, IMapStore Store, Session Session, TerrainEditor Editor)
{
    /// <summary>A copy of <paramref name="map"/>; null, with a note in the test's output, without an install.</summary>
    public static EditedMap? Open(string map, ITestOutputHelper output)
    {
        var files = InstallGameFiles.Open();
        var install = InstallMaps.Open(map);
        if (files == null || install == null || TestGameData.Data == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return null;
        }

        var folder = new TempFolder();
        var path = Path.Combine(folder.Path, Path.GetFileName(install.Path));
        File.Copy(install.Path, path);
        var store = MapStore.Open(path);
        var session = TestGameData.Open(store)!;
        return new EditedMap(folder, store, session, TerrainEditor.Open(session, store, files)!);
    }

    /// <summary>A point of open ground (pathing 40 all round) away from the edges, on flat land without water.</summary>
    public static (float X, float Y) OpenGround(TerrainEditor editor)
    {
        var terrain = editor.Terrain;
        var columns = (int)terrain.Width + 1;
        var width = (int)terrain.Width * 4;
        var at = Enumerable.Range(0, terrain.TerrainTiles.Count).First(index =>
        {
            var (column, row) = (index % columns, index / columns);
            return column > 30 && row > 30 && column < terrain.Width - 30 && row < terrain.Height - 30
                && Enumerable.Range(-12, 25).All(dy => Enumerable.Range(-12, 25).All(dx =>
                    editor.Cells[((row * 4) + dy) * width + (column * 4) + dx] == 0x40));
        });
        return (terrain.Left + (at % columns * 128f), terrain.Bottom + (at / columns * 128f));
    }

    /// <summary>What a saved file of the map holds now.</summary>
    public T Saved<T>(string name, Func<BinaryReader, T> read)
    {
        using var reader = new BinaryReader(new MemoryStream(MapStore.Open(Store.Path).Read(name)!));
        return read(reader);
    }
}
