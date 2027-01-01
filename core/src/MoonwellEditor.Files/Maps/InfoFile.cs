using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.Files;

/// <summary>A map's info, <c>war3map.w3i</c>, for what can do without one that is damaged.</summary>
public static class InfoFile
{
    /// <summary>The info in a file; null when there is no file or it cannot be read.</summary>
    /// <param name="bytes">The file; null for none.</param>
    public static MapInfo? Read(byte[]? bytes)
    {
        if (bytes == null)
        {
            return null;
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            return reader.ReadMapInfo();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            return null;
        }
    }
}
