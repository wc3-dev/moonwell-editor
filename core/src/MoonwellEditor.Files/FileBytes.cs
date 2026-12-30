namespace MoonwellEditor.Files;

/// <summary>What files hold, as their bytes; null for a file that is not there.</summary>
public static class FileBytes
{
    /// <summary>Whether two files hold the same, or neither is there.</summary>
    public static bool Same(byte[]? one, byte[]? other) =>
        one == null || other == null ? one == other : one.AsSpan().SequenceEqual(other);
}
