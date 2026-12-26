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

    /// <summary>The list with a file in it; null when it has it already or cannot be written.</summary>
    /// <param name="list">The map's list; null when it has none.</param>
    /// <param name="path">The file's path in the map.</param>
    /// <param name="flags">What World Editor's list says of such a file.</param>
    public static byte[]? With(byte[]? list, string path, ImportedFileFlags flags)
    {
        var files = list == null ? new ImportedFiles(ImportedFilesFormatVersion.v1) : Read(list);
        if (files == null || files.Files.Exists(file => Is(file, path)))
        {
            return null;
        }

        files.Files.Add(new ImportedFile { Flags = flags, FullPath = path });
        return Bytes(files);
    }

    /// <summary>The list without a file; null when it does not have it or cannot be written.</summary>
    public static byte[]? Without(byte[]? list, string path) =>
        list != null && Read(list) is { } files && files.Files.RemoveAll(file => Is(file, path)) > 0 ? Bytes(files) : null;

    private static bool Is(ImportedFile file, string path) => file.FullPath.Equals(path, StringComparison.OrdinalIgnoreCase);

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
