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

    /// <summary>There is a map or a folder already where the map was to be saved as another one.</summary>
    PlaceTaken,

    /// <summary>A file outside the map that is edited with it changed on disk; nothing was written.</summary>
    OutsideChanged,

    /// <summary>A file outside the map could not be read or written; the message says why.</summary>
    OutsideFile,

    /// <summary>The save would take from the campaign the map that is open beside it; nothing was written.</summary>
    OpenBeside,
}
