namespace MoonwellEditor.Light;

/// <summary>Why a message about the map's lights is refused.</summary>
public enum LightError
{
    /// <summary>The map's file of lights, or a light's own, cannot be read or written, so it stays as it is.</summary>
    LightFile,

    /// <summary>The game's files have no such light.</summary>
    NoStock,

    /// <summary>The map does not have a light of its own there: it has to be turned on first.</summary>
    Off,

    /// <summary>The light has no such value or point.</summary>
    NoPoint,

    /// <summary>The first point of the day cannot be taken away, as the day starts from it.</summary>
    FirstPoint,

    /// <summary>The file is no model with a light, or is not there.</summary>
    NotALight,

    /// <summary>The light could not be written to the file.</summary>
    NotExported,
}
