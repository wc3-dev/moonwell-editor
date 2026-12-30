using Microsoft.Win32.SafeHandles;

namespace MoonwellEditor.Imports;

/// <summary>
/// Bytes kept outside the map and outside the memory: of files that are not saved yet, and of those that an undo may bring back.
/// It is one file in the computer's folder for temporary ones, made when it is needed. Windows deletes it when nothing uses it any
/// more, however the program ends. It may be read on any thread.
/// </summary>
internal sealed class Spool
{
    private readonly Lazy<SafeFileHandle> _file = new(Make);
    private long _end;

    /// <summary>Keeps bytes, and says where they are.</summary>
    /// <exception cref="IOException">There is no room for them.</exception>
    public Kept Keep(byte[] bytes)
    {
        var kept = new Kept(_end, bytes.Length);
        RandomAccess.Write(_file.Value, bytes, _end);
        _end += bytes.Length;
        return kept;
    }

    /// <summary>The bytes that are somewhere.</summary>
    public byte[] Read(Kept kept)
    {
        var bytes = new byte[kept.Length];
        for (var read = 0; read < bytes.Length;)
        {
            var more = RandomAccess.Read(_file.Value, bytes.AsSpan(read), kept.Start + read);
            read += more > 0 ? more : throw new EndOfStreamException();
        }

        return bytes;
    }

    private static SafeFileHandle Make()
    {
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor", "Imports");
        Directory.CreateDirectory(folder);
        return File.OpenHandle(
            Path.Combine(folder, Guid.NewGuid().ToString("N")),
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            FileOptions.DeleteOnClose | FileOptions.RandomAccess);
    }
}

/// <summary>Where bytes are in a <see cref="Spool"/>.</summary>
internal sealed record Kept(long Start, int Length);
