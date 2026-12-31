namespace MoonwellEditor.MapSettings;

/// <summary>Why a message about the map's settings is refused, besides for what a value of an object is refused for.</summary>
public enum MapSettingsError
{
    /// <summary>There is no such setting, player or force.</summary>
    NoSetting,

    /// <summary>The file that has the setting cannot be read or written, so it stays as it is.</summary>
    MapSettingsFile,

    /// <summary>The map has scripts of its own, which are in the language it has.</summary>
    OwnScript,
}
