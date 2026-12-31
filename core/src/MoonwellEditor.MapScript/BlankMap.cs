using War3Net.IO.Mpq;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The two maps with nothing in them that World Editor 3.0.1 saved, one with a script in each language. A new map is made from one, and so
/// is the script of a map that gets the other language.
/// </summary>
public static class BlankMap
{
    /// <summary>The name that it has, which its script says at the top too.</summary>
    public const string Name = "Just another Warcraft III map";

    /// <summary>The name of who made it.</summary>
    public const string Author = "Unknown";

    /// <summary>The map's archive.</summary>
    /// <param name="lua">Whether its script is Lua, else JASS.</param>
    public static byte[] Bytes(bool lua)
    {
        using var stream = typeof(BlankMap).Assembly.GetManifestResourceStream(lua ? "blank-lua.w3x" : "blank-jass.w3x")!;
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    /// <summary>Its files by their names, those of some.</summary>
    /// <param name="lua">Whether its script is Lua, else JASS.</param>
    /// <param name="names">The names. One that it does not have has null.</param>
    public static IReadOnlyDictionary<string, byte[]?> Files(bool lua, IEnumerable<string> names)
    {
        using var archive = MpqArchive.Open(new MemoryStream(Bytes(lua)));
        return names.ToDictionary(name => name, Read, StringComparer.OrdinalIgnoreCase);

        byte[]? Read(string name)
        {
            if (!archive.FileExists(name))
            {
                return null;
            }

            using var file = archive.OpenFile(name);
            using var bytes = new MemoryStream();
            file.CopyTo(bytes);
            return bytes.ToArray();
        }
    }
}
