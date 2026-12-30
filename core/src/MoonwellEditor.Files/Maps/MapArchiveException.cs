namespace MoonwellEditor.Files;

/// <summary>
/// A map archive the app cannot open (War3Net cannot read it, a damaged or protected map, or it is a protected map a
/// save would damage), or a save of one that failed and left the map as it was; or, with <see cref="Saved"/>, a save
/// that put the new archive in place but reported an error on the way. Or, with <see cref="OfFile"/>, one file of it that cannot be
/// read. The message says why.
/// </summary>
public sealed class MapArchiveException : Exception
{
    /// <summary>The archive at <paramref name="path"/> cannot be opened, for <paramref name="reason"/>.</summary>
    public MapArchiveException(string path, string reason, Exception? inner = null)
        : this(path, inner, Texts.Get("archive.cannotOpen", ("path", path), ("reason", reason)))
    {
    }

    private MapArchiveException(
        string path, Exception? inner, string message, bool saved = false, bool changedOnDisk = false, bool ofFile = false)
        : base(message, inner)
    {
        Path = path;
        Saved = saved;
        ChangedOnDisk = changedOnDisk;
        OfFile = ofFile;
    }

    /// <summary>The archive file's path.</summary>
    public string Path { get; }

    /// <summary>
    /// True only for a save whose new archive passed the check and ended up at the map's path although replacing the
    /// old one reported an error: the map is saved. False for every other failure (the map is as it was).
    /// </summary>
    public bool Saved { get; }

    /// <summary>
    /// True for a save refused because the map's stamp was not the one the caller checked once the save held the map
    /// (another program wrote it meanwhile); the map is as that program left it.
    /// </summary>
    public bool ChangedOnDisk { get; }

    /// <summary>True when only the file that was asked for cannot be read, as a damaged one, and the archive can.</summary>
    public bool OfFile { get; }

    /// <summary>A file of the archive at <paramref name="path"/> cannot be read (<see cref="OfFile"/> is true).</summary>
    public static MapArchiveException Damaged(string path, string name, string reason, Exception? inner = null) =>
        new(path, inner, Texts.Get("archive.damagedFile", ("name", name), ("path", path), ("error", reason)), ofFile: true);

    /// <summary>A save of the archive at <paramref name="path"/> failed, for <paramref name="reason"/>.</summary>
    internal static MapArchiveException NotSaved(string path, string reason, Exception? inner = null) =>
        new(path, inner, Texts.Get("archive.notSaved", ("path", path), ("reason", reason)));

    /// <summary>A save refused because the map changed on disk (<see cref="ChangedOnDisk"/> is true).</summary>
    internal static MapArchiveException Changed(string path) =>
        new(path, null, Texts.Get("archive.changed", ("path", path)), changedOnDisk: true);

    /// <summary>A save that ended otherwise, with a message that says how.</summary>
    internal static MapArchiveException WithMessage(string path, Exception inner, string message) =>
        new(path, inner, message);

    /// <summary>
    /// A save whose checked new archive is in the map's place, although replacing the old one reported an error
    /// (<see cref="Saved"/> is true).
    /// </summary>
    internal static MapArchiveException SavedWithError(string path, Exception inner, string message) =>
        new(path, inner, message, saved: true);

    /// <summary>A save failed because another program holds the archive.</summary>
    internal static MapArchiveException Locked(string path, Exception inner) =>
        new(path, inner, Texts.Get("archive.locked"));
}
