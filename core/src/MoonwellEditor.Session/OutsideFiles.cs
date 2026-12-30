using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>
/// Files outside the map that its parts edit with it, as an AI's, which World Editor keeps in a file of its own. A save of the map
/// writes them too. They are held as they were read or last saved, and one that is another on disk is not written over.
/// </summary>
public sealed class OutsideFiles
{
    private readonly Dictionary<string, byte[]> _held = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How many times a file was written.</summary>
    internal int Writes { get; private set; }

    /// <summary>A file's bytes as they were when it was read, or last saved.</summary>
    /// <param name="path">Its full path.</param>
    /// <exception cref="RefusedException"><see cref="MapError.OutsideFile"/>: it is not there or cannot be read.</exception>
    public byte[] Read(string path)
    {
        if (!_held.TryGetValue(path, out var bytes))
        {
            _held[path] = bytes = ReadNow(path);
        }

        return bytes;
    }

    /// <summary>
    /// Reads a file as it is on the disk now, which is what is held of it from then on. One that nothing can be made of leaves what is
    /// held as it was: it is none that anybody edits.
    /// </summary>
    /// <param name="path">Its full path.</param>
    /// <param name="make">Makes something of its bytes, or throws.</param>
    /// <exception cref="RefusedException"><see cref="MapError.OutsideFile"/>: it is not there or cannot be read.</exception>
    public T ReadAgain<T>(string path, Func<byte[], T> make)
    {
        var bytes = ReadNow(path);
        var made = make(bytes);
        _held[path] = bytes;
        return made;
    }

    /// <summary>A file's bytes as they are on the disk now, for whoever does not edit it there: they are not held.</summary>
    /// <inheritdoc cref="Read"/>
    public static byte[] ReadNow(string path) => OnDisk(path, () => File.ReadAllBytes(path));

    /// <summary>The full path of a file, which the others take, of one that the user or the page gives.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.OutsideFile"/>: it is no path.</exception>
    public static string FullPath(string path) => OnDisk(path, () => Path.GetFullPath(path));

    /// <summary>Writes files that a part has read, one at a time, each through a temporary file. One that is as held is left alone.</summary>
    /// <param name="files">Their paths and new bytes.</param>
    /// <returns>The paths of those it wrote.</returns>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.OutsideChanged"/>: one is another on disk; none was written. <see cref="MapError.OutsideFile"/>: one cannot be
    /// read or written; those before it were.
    /// </exception>
    internal IReadOnlyList<string> Write(IReadOnlyDictionary<string, byte[]> files)
    {
        var changed = files.Where(file => !FileBytes.Same(_held[file.Key], file.Value)).ToList();
        foreach (var (path, bytes) in changed)
        {
            // One that is gone is written again. One that has the new bytes already is no trouble.
            var now = OnDisk(path, () => File.Exists(path) ? File.ReadAllBytes(path) : null);
            if (now != null && !FileBytes.Same(now, _held[path]) && !FileBytes.Same(now, bytes))
            {
                throw new RefusedException(MapError.OutsideChanged, Texts.Get("save.outsideChanged", ("path", path)));
            }
        }

        foreach (var (path, bytes) in changed)
        {
            OnDisk(path, () => Replace(path, bytes));
            _held[path] = bytes;
            Writes++;
        }

        return [.. changed.Select(file => file.Key)];
    }

    private static bool Replace(string path, byte[] bytes)
    {
        var temporary = path + ".writing";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, true);
            return true;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static T OnDisk<T>(string path, Func<T> run)
    {
        try
        {
            return run();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new RefusedException(
                MapError.OutsideFile, Texts.Get("save.outside", ("path", path), ("error", exception.Message)), exception);
        }
    }
}
