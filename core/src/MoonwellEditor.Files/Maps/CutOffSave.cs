namespace MoonwellEditor.Files;

/// <summary>
/// What a save leaves beside an archive, or in a map's folder, when it is cut off, as when the editor is killed or the computer goes off.
/// None of it is a file of the map's. Who opens the map is told where it is, and opening touches nothing of it: it can be all that is
/// left of someone's work.
/// </summary>
public static class CutOffSave
{
    /// <summary>Ends the name of a new archive until it takes the map's place.</summary>
    internal const string Saving = ".saving";

    /// <summary>Ends the name of the old archive until the new one has its place.</summary>
    internal const string Replacing = ".replacing";

    /// <summary>Ends the name of a folder's new file until it takes its place. That name starts with a dot.</summary>
    internal const string Writing = ".writing";

    // But for what nobody may read, which keeps no map from being opened.
    private static readonly EnumerationOptions All = new() { AttributesToSkip = 0, IgnoreInaccessible = true };

    /// <summary>What the user should know of a map that is there, and of what a save of it left; null when none was cut off.</summary>
    /// <exception cref="IOException">The map's folder cannot be read.</exception>
    public static string? Problem(IMapStore map)
    {
        if (map.IsArchive)
        {
            // What a map of a campaign is saved into is that one's archive.
            return BesideArchive(map.Campaign?.Path ?? map.Path) is { Count: > 0 } beside ? Texts.Get("map.cutOffArchive", ("files", Named(beside))) : null;
        }

        var names = string.Join(", ", InFolder(new DirectoryInfo(map.Path), ""));
        return names.Length > 0 ? Texts.Get("map.cutOffFolder", ("names", names)) : null;
    }

    /// <summary>What the user should know when there is no map at a path: also where a save that was cut off left it.</summary>
    public static string NothingAt(string path) => BesideArchive(path) is { Count: > 0 } beside
        ? Texts.Get("map.cutOffGone", ("path", path), ("files", Named(beside)), ("name", Path.GetFileName(path)))
        : Texts.Get("map.nothingAt", ("path", path));

    /// <summary>
    /// The attributes of a map's folder or archive. An archive that is gone has those of what a cut-off save left of it, so that it still
    /// counts as there, and opening it says where it is.
    /// </summary>
    /// <exception cref="IOException">Nothing is there.</exception>
    /// <exception cref="UnauthorizedAccessException">It may not be read.</exception>
    public static FileAttributes AttributesOf(string path)
    {
        try
        {
            return File.GetAttributes(path);
        }
        catch (FileNotFoundException) when (BesideArchive(path) is { Count: > 0 })
        {
            return File.GetAttributes(BesideArchive(path)[0]);
        }
    }

    // The old one first.
    private static List<string> BesideArchive(string path) => [.. new[] { path + Replacing, path + Saving }.Where(File.Exists)];

    private static string Named(IEnumerable<string> beside) => string.Join(Texts.Get("archive.and"), beside.Select(path =>
        path.EndsWith(Replacing, StringComparison.Ordinal) ? Texts.Get("map.cutOffOld", ("path", path)) : Texts.Get("map.cutOffNew", ("path", path))));

    // By their names in the map's folder. A folder that is a link to another one can lead back to where it is.
    private static IEnumerable<string> InFolder(DirectoryInfo folder, string inside) =>
    [
        .. folder.EnumerateFiles($".?*{Writing}", All).Select(file => inside + file.Name),
        .. folder.EnumerateDirectories("*", All)
            .Where(within => within.Name[0] != '.' && !within.Attributes.HasFlag(FileAttributes.ReparsePoint))
            .SelectMany(within => InFolder(within, $"{inside}{within.Name}\\")),
    ];
}
