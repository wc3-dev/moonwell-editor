namespace MoonwellEditor.Sounds;

/// <summary>Why a message about the map's sounds is refused.</summary>
public enum SoundError
{
    /// <summary>The map's file of sounds cannot be read, or not written back as it was, so it stays as it is.</summary>
    SoundFile,

    /// <summary>The map has no such sound any more.</summary>
    NoSound,

    /// <summary>Neither the game nor the map has a sound at the path.</summary>
    NoSoundFile,

    /// <summary>Another sound of the map has the name.</summary>
    SoundNameTaken,

    /// <summary>The name has no letter or digit, or is too long.</summary>
    NotAName,

    /// <summary>The game has no values for the sound to go back to.</summary>
    NoGameValues,
}
