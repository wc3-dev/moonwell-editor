using MoonwellEditor.Files.Game;

namespace MoonwellEditor.TestSupport;

/// <summary>A temporary copy of the small export in the fixtures, deleted when disposed, so a test can have game data of another kind.</summary>
public sealed class ExportCopy : IDisposable
{
    private readonly TempMap _files = TempMap.Of(null);

    /// <summary>Copies the export.</summary>
    public ExportCopy()
    {
        var from = Fixtures.PathOf("mini-export/war3.w3mod");
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var to = PathOf(Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
    }

    /// <summary>The copy's folder.</summary>
    public string Folder => _files.Folder;

    /// <summary>The game data of the copy as it is now.</summary>
    public GameData Data => GameData.FromExport(Folder);

    /// <summary>Changes the text of a file, and must change it.</summary>
    /// <param name="path">The file, such as <c>units/unitskin.txt</c>.</param>
    /// <param name="change">Gives the new text.</param>
    /// <param name="to">Where it goes when not in the place of the file, such as in the folder of a balance set.</param>
    public void Change(string path, Func<string, string> change, string? to = null)
    {
        var before = File.ReadAllText(PathOf(path));
        var now = change(before);
        if (now == before)
        {
            throw new InvalidOperationException("Nothing was changed in " + path);
        }

        File.WriteAllText(PathOf(to ?? path), now);
    }

    /// <inheritdoc/>
    public void Dispose() => _files.Dispose();

    private string PathOf(string path) => Path.Combine(Folder, path);
}
