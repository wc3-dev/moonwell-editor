namespace MoonwellEditor.MapScript;

/// <summary>What World Editor takes for a value that <c>war3map.w3s</c> leaves out of a sound.</summary>
public static class SoundNumbers
{
    /// <summary>What stands in the file for a number that is left out: a whole number of all ones, read as another kind.</summary>
    public const float Unset = 4294967296f;

    /// <summary>The volume, which is the loudest.</summary>
    public const int Volume = 127;

    /// <summary>The pitch.</summary>
    public const float Pitch = 1;

    /// <summary>The largest distance.</summary>
    public const float MaxDistance = 10000;

    /// <summary>From where on it is not heard.</summary>
    public const float DistanceCutoff = 3000;

    /// <summary>A number of the file, or another one when it is left out.</summary>
    public static float Or(float value, float other) => value == Unset ? other : value;
}
