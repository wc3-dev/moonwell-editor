using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>
/// What counts as a file that a map does not have, though its list of imports or its data name it: one by a name that no file of such a
/// map can have, and, for whoever can do without it, one that cannot be read. One such file never keeps the others from being
/// shown, saved or packed.
/// <para>
/// A map's store goes by the names itself (<see cref="IMapStore.Read"/>). It throws for a file that cannot be read: only who asks
/// knows whether that is as good as none (<see cref="OrNull"/>, <see cref="IMapStore.ReadReadable"/>), or would lose what is in it.
/// </para>
/// </summary>
public static class MissingFiles
{
    // War3Net has no hash for a letter from here on, neither as it is written nor as the capital that it makes of it.
    private const char FirstUnknown = '\u0200';

    /// <summary>What a map's file has in it, for whoever can do without it: null for one that cannot be read too.</summary>
    /// <param name="read">Reads it from the map.</param>
    public static byte[]? OrNull(Func<byte[]?> read) => TryRead(read, out var bytes) ? bytes : null;

    /// <summary>Reads what a map's file has in it; false for one that cannot be read, which is not the same as none.</summary>
    /// <param name="read">Reads it from the map.</param>
    /// <param name="bytes">What is in it; null when the map does not have it.</param>
    public static bool TryRead(Func<byte[]?> read, out byte[]? bytes)
    {
        try
        {
            bytes = read();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            bytes = null;
            return false;
        }
    }

    /// <summary>
    /// Whether the game finds a file by a name in an archive. It hashes the bytes of a name, and War3Net the letters, so for one that
    /// is not ASCII the two differ.
    /// </summary>
    internal static bool CanArchiveHold(string name) => name.All(char.IsAscii);

    /// <summary>
    /// Whether War3Net can look for a file by a name. An archive that War3Net wrote can have some by names that the game does not find
    /// (<see cref="CanArchiveHold"/>), and those can still be read.
    /// </summary>
    internal static bool HasHash(string name) =>
        !name.Any(letter => letter >= FirstUnknown) && !name.ToUpperInvariant().Any(letter => letter >= FirstUnknown);

    /// <summary>What an archive has a file's name as; null for a name that none in it can have.</summary>
    internal static ulong? HashOf(string name) => HasHash(name) ? MpqHash.GetHashedFileName(name) : null;

    /// <summary>The full path of a file below a folder; null for a name that no file there can have, or that leads out of it.</summary>
    internal static string? PathIn(string folder, string name)
    {
        var parts = name.Split('\\');
        return parts.All(part => part.Length > 0 && part is not ("." or "..") && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
            ? Path.Combine([folder, .. parts])
            : null;
    }
}
