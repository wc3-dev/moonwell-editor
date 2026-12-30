namespace MoonwellEditor.Imports;

/// <summary>Why a message about the map's imported files is refused.</summary>
public enum ImportsError
{
    /// <summary>The map's list of imports cannot be read or written, so its files stay as they are.</summary>
    ListFile,

    /// <summary>No imported file can have the path: it is one of the map's own, or no path the game finds a file by.</summary>
    BadPath,

    /// <summary>The map has a file with the path already.</summary>
    PathTaken,

    /// <summary>The map has no such imported file.</summary>
    NoFile,

    /// <summary>A file could not be read, or not be written outside the map.</summary>
    Disk,
}
