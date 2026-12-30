using System.Text.Json;
using MoonwellEditor.Files;

namespace MoonwellEditor.Play;

/// <summary>
/// Which maps in the folder for the copies are still the editor's to write over and delete. A list beside them says how each was when the
/// editor wrote it. One that is another file now, or that the user has opened as their map, is the user's, and so is one that nothing is
/// known of.
/// </summary>
/// <param name="folder">The folder.</param>
internal sealed class Copies(string folder)
{
    private readonly string _list = Path.Combine(folder, "copies.json");

    /// <summary>Whether a map is a copy that nobody has changed or opened since.</summary>
    /// <param name="path">Its path in the folder.</param>
    public bool Has(string path) => Of(path) is { } copy && Read().Any(copy.IsSame);

    /// <summary>Counts a map that was just written as a copy.</summary>
    /// <param name="path">Its path in the folder.</param>
    public void Add(string path) => Write([.. Read().Where(copy => !copy.IsNamed(path)), Of(path)!]);

    /// <summary>Deletes the copies. One that another program has open stays, and goes another time.</summary>
    /// <param name="but">The path of the one that stays: the next copy takes its place.</param>
    public void Clear(string but)
    {
        var copies = Read();
        foreach (var path in copies.Where(copy => !copy.IsNamed(but)).Select(copy => Path.Combine(folder, copy.Name)).Where(Has))
        {
            Disk.TryDelete(path);
        }

        Write([.. copies.Where(copy => Has(Path.Combine(folder, copy.Name)))]);
    }

    /// <summary>Counts a map as the user's from now on, if it is a copy.</summary>
    /// <param name="map">The path of any map.</param>
    public void GiveAway(string map)
    {
        // The path of the computer's folder for temporary files can have short names in it, so two that differ can be of one file.
        if (Of(map) is not { } opened || Read() is not { } copies || !copies.Any(opened.IsSame))
        {
            return;
        }

        try
        {
            Write([.. copies.Where(copy => !opened.IsSame(copy))]);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It is the user's all the same once it is saved.
        }
    }

    private static Copy? Of(string path) =>
        new FileInfo(path) is { Exists: true } file ? new Copy(file.Name, file.Length, file.LastWriteTimeUtc) : null;

    private IReadOnlyList<Copy> Read()
    {
        try
        {
            return JsonSerializer.Deserialize<List<Copy>>(File.ReadAllBytes(_list)) ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    private void Write(IReadOnlyList<Copy> copies) => File.WriteAllBytes(_list, JsonSerializer.SerializeToUtf8Bytes(copies));

    // A copy as the editor left it.
    private sealed record Copy(string Name, long Length, DateTime Written)
    {
        public bool IsNamed(string path) => Name.Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase);

        public bool IsSame(Copy other) => IsNamed(other.Name) && (Length, Written) == (other.Length, other.Written);
    }
}
