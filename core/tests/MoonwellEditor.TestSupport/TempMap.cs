namespace MoonwellEditor.TestSupport;

/// <summary>
/// A temporary copy of a fixture's folder (or an empty folder), or of a fixture's archive, deleted when disposed, so a test
/// can change the files.
/// </summary>
public sealed class TempMap : IDisposable
{
    private TempMap(string root, string folder, string map)
    {
        Root = root;
        Folder = folder;
        Map = map;
    }

    /// <summary>The temporary folder all of it is in.</summary>
    public string Root { get; }

    /// <summary>The map's folder; for an archive, the folder that holds it.</summary>
    public string Folder { get; }

    /// <summary>The map: the folder, or the archive file's path.</summary>
    public string Map { get; }

    /// <summary>
    /// Copies the fixture <paramref name="fixture"/> (<c>we-3.0</c>; null for an empty folder) into a new temporary folder,
    /// at <paramref name="inside"/> below it when given (such as <c>build/MyMap</c>).
    /// </summary>
    public static TempMap Of(string? fixture, string? inside = null)
    {
        var root = NewRoot();
        var folder = Path.Combine(root, inside ?? "map");
        Directory.CreateDirectory(folder);
        if (fixture != null)
        {
            foreach (var file in Directory.GetFiles(Fixtures.PathOf(fixture)))
            {
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            }
        }

        return new TempMap(root, folder, folder);
    }

    /// <summary>
    /// Copies the fixture's archive <paramref name="fixture"/> into a new temporary folder, at <paramref name="inside"/>
    /// below it when given (such as <c>MyMap/build</c>), keeping its file name.
    /// </summary>
    public static TempMap OfArchive(string fixture = "moonwell-sample/Sample.w3x", string? inside = null)
    {
        var root = NewRoot();
        var folder = inside == null ? root : Path.Combine(root, inside);
        Directory.CreateDirectory(folder);
        var map = Path.Combine(folder, Path.GetFileName(fixture));
        File.Copy(Fixtures.PathOf(fixture), map);
        return new TempMap(root, folder, map);
    }

    /// <summary>Copies a map of the install (<see cref="InstallMaps"/>) into a new temporary folder.</summary>
    public static TempMap OfInstall(string map)
    {
        var root = NewRoot();
        Directory.CreateDirectory(root);
        var copy = Path.Combine(root, Path.GetFileName(map));
        File.Copy(InstallMaps.PathOf(map), copy);
        return new TempMap(root, root, copy);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, true);
        }
    }

    private static string NewRoot() =>
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "maps", Guid.NewGuid().ToString("N"));
}
