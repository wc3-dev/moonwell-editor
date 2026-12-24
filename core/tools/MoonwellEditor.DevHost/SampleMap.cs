namespace MoonwellEditor.DevHost;

/// <summary>
/// A copy of a small map World Editor saved, with the small export of the game's data that has some of its objects. Both
/// come from <c>tests/fixtures</c>, so the program must run inside the repository. The copy goes when it is disposed, and so do
/// the settings made meanwhile.
/// </summary>
internal sealed class SampleMap : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.DevHost", Guid.NewGuid().ToString("N"));

    public SampleMap()
    {
        var fixtures = Fixtures();
        GameExport = Path.Combine(fixtures, "mini-export", "war3.w3mod");
        Map = Path.Combine(_folder, "Sample");
        Directory.CreateDirectory(Map);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(fixtures, "we-heavy"), "war3map*"))
        {
            File.Copy(file, Path.Combine(Map, Path.GetFileName(file)));
        }
    }

    public string Map { get; }

    public string GameExport { get; }

    public string Settings => Path.Combine(_folder, ".moonwell");

    public void Dispose() => Directory.Delete(_folder, true);

    private static string Fixtures()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            var fixtures = Path.Combine(folder.FullName, "tests", "fixtures");
            if (Directory.Exists(fixtures))
            {
                return fixtures;
            }
        }

        throw new DirectoryNotFoundException("There is no tests/fixtures above " + AppContext.BaseDirectory);
    }
}
