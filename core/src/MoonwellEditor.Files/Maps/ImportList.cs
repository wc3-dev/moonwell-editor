using War3Net.Build.Extensions;
using War3Net.Build.Import;

namespace MoonwellEditor.Files;

/// <summary>
/// A map's list of the files it has besides its own (<c>war3map.imp</c>). World Editor's save drops a file that is not in it. The
/// game does not read it, so a list that cannot be written back as it was stays as it is.
/// </summary>
public static class ImportList
{
    /// <summary>The list's file name.</summary>
    public const string FileName = ImportedFiles.MapFileName;

    /// <summary>The folder World Editor puts an imported file in, unless the user says otherwise.</summary>
    public const string Folder = @"war3mapImported\";

    // What World Editor's list says of a file it has just imported: 21, and 29 from its next save on.
    private const ImportedFileFlags Imported = ImportedFileFlags.UNK1 | ImportedFileFlags.UNK4 | ImportedFileFlags.UNK16;

    /// <summary>A path as the map has it: with backslashes, and none in front.</summary>
    public static string Normal(string path) => path.Trim().Replace('/', '\\').TrimStart('\\');

    /// <summary>Whether a map's list can be read, and written back as it was. A map can have none.</summary>
    public static bool IsKnown(byte[]? list) => list == null || Read(list) != null;

    /// <summary>The paths of the files in a list, as the map has them (<see cref="Normal"/>); none when it cannot be read.</summary>
    /// <param name="list">The list; null for none.</param>
    /// <param name="folder">The usual folder (<see cref="IMapStore.ImportFolder"/>).</param>
    public static IReadOnlyList<string> Paths(byte[]? list, string folder = Folder) =>
        list == null || Read(list) is not { } files ? [] : [.. files.Files.Select(file => PathOf(file, folder))];

    /// <summary>The list with a file in it; null when it has it already or cannot be written.</summary>
    /// <param name="list">The map's list; null when it has none.</param>
    /// <param name="path">The file's path in the map.</param>
    /// <param name="flags">What World Editor's list says of such a file.</param>
    public static byte[]? With(byte[]? list, string path, ImportedFileFlags flags) => Changed(list, [], [path], flags);

    /// <summary>The list without a file; null when it does not have it or cannot be written.</summary>
    public static byte[]? Without(byte[]? list, string path) => list == null ? null : Changed(list, [path], []);

    /// <summary>The list without some files and with others; null when that is what it is or it cannot be written.</summary>
    /// <param name="list">The map's list; null when it has none.</param>
    /// <param name="without">The paths of the files that go.</param>
    /// <param name="with">
    /// The paths of the files that are in it then. One that is there already keeps its place, and one that no archive can have is left out,
    /// as the list cannot be written with it.
    /// </param>
    /// <param name="folder">The usual folder (<see cref="IMapStore.ImportFolder"/>).</param>
    public static byte[]? Changed(
        byte[]? list, IReadOnlyCollection<string> without, IReadOnlyCollection<string> with, string folder = Folder) =>
        Changed(list, without, with, Imported, folder);

    private static byte[]? Changed(
        byte[]? list, IReadOnlyCollection<string> without, IReadOnlyCollection<string> with, ImportedFileFlags flags,
        string folder = Folder)
    {
        var files = list == null ? new ImportedFiles(ImportedFilesFormatVersion.v1) : Read(list);
        if (files == null)
        {
            return null;
        }

        var gone = without.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changed = files.Files.RemoveAll(file => gone.Contains(PathOf(file, folder))) > 0;
        var there = files.Files.Select(file => PathOf(file, folder)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var path in with.Where(MissingFiles.CanArchiveHold).Where(there.Add))
        {
            files.Files.Add(new ImportedFile { Flags = flags, FullPath = path });
            changed = true;
        }

        return changed ? Bytes(files) : null;
    }

    // Editors from before 1.32 leave the usual folder out of a path, and say so with a 5 or an 8: the path was not typed. (Seen on
    // 260 maps; one that has the folder all the same is as it says.)
    private static string PathOf(ImportedFile file, string folder)
    {
        var path = Normal(file.FullPath);
        const ImportedFileFlags typed = ImportedFileFlags.UNK1 | ImportedFileFlags.UNK2;
        var usual = (file.Flags & typed) == 0 || file.Flags == (ImportedFileFlags.UNK1 | ImportedFileFlags.UNK4);
        return usual && !path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ? folder + path : path;
    }

    // Null for one that War3Net would not write back to the same bytes.
    private static ImportedFiles? Read(byte[] bytes)
    {
        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            var files = reader.ReadImportedFiles();
            return Bytes(files).AsSpan().SequenceEqual(bytes) ? files : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static byte[] Bytes(ImportedFiles files)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(files);
        }

        return stream.ToArray();
    }
}
