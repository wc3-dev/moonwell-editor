using MoonwellEditor.Files;

namespace MoonwellEditor.TestSupport;

/// <summary>
/// A save of a folder map that breaks off part way and cannot put the files back, as other programs hold them: it leaves those that
/// it writes before one of them as it has them, and that one and the rest as they were.
/// </summary>
public static class HalfSave
{
    /// <summary>Runs a save that fails at a file.</summary>
    /// <param name="map">The map, as it is open.</param>
    /// <param name="at">The name of the file. Where the map has none, a folder stands in its place meanwhile.</param>
    /// <param name="save">Saves it, and takes what that throws.</param>
    public static void Run(IMapStore map, string at, Action save)
    {
        var folder = (MapFolder)map;
        var place = Path.Combine(map.Path, at);
        var inTheWay = File.Exists(place) ? null : Directory.CreateDirectory(place);
        var held = new List<FileStream>();
        if (inTheWay == null)
        {
            held.Add(Hold(place));
        }

        folder.BeforePuttingBack = () => held.AddRange(Directory.GetFiles(map.Path, "*", SearchOption.AllDirectories).Select(Hold));
        try
        {
            save();
        }
        finally
        {
            folder.BeforePuttingBack = null;
            held.ForEach(file => file.Dispose());
            inTheWay?.Delete();
        }
    }

    /// <summary>Holds a file as another program does that only reads it: it can be read, and neither replaced nor deleted.</summary>
    public static FileStream Hold(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
}
