namespace MoonwellEditor.Files.Sounds;

/// <summary>What a sound's file is, which its first bytes say: the game keeps many under the name of another kind.</summary>
public enum SoundFormat
{
    /// <summary>None that the game plays.</summary>
    Unknown,

    /// <summary>Wave.</summary>
    Wav,

    /// <summary>MP3.</summary>
    Mp3,

    /// <summary>Ogg Vorbis.</summary>
    Ogg,

    /// <summary>FLAC.</summary>
    Flac,
}
