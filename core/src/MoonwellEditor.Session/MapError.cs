namespace MoonwellEditor.Session;

/// <summary>Why a message about the open map is refused.</summary>
public enum MapError
{
    /// <summary>No map is open.</summary>
    NoMap,

    /// <summary>The open map has unsaved edits, and the page did not say to discard them.</summary>
    Unsaved,

    /// <summary>The map's files changed on disk since they were read or last saved; nothing was written.</summary>
    ChangedOnDisk,

    /// <summary>The map's files could not be read or written; the message says why.</summary>
    MapFile,
}
