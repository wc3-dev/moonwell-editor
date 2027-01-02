using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>
/// A map that another program has changed since, as it was when it was opened or last saved, for a copy of it to be made of. Only the
/// map's own files were kept then (<see cref="MapFiles.Remember"/>): those imported are as they are on disk now. It is only read.
/// </summary>
/// <param name="disk">The map on disk.</param>
/// <param name="own">The map's own files as they were. One that could not be read then is as it is on disk.</param>
internal sealed class MapAsOpened(IMapStore disk, IReadOnlyDictionary<string, FileRead> own) : IMapStore
{
    /// <inheritdoc/>
    public string Path => disk.Path;

    /// <inheritdoc/>
    public bool IsArchive => disk.IsArchive;

    /// <summary>Whether a file is one of the map's own. The list of an archive's files and its like are the archive's.</summary>
    public static bool IsOwn(string name) => ImportPath.IsOwn(name) && !name.StartsWith('(');

    /// <inheritdoc/>
    public byte[]? Read(string name) => IsOnDisk(name) ? disk.Read(name) : own.GetValueOrDefault(name)?.Bytes;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, byte[]?> ReadAll(IReadOnlyCollection<string> names) => With(names, disk.ReadAll);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, byte[]?> ReadReadable(IReadOnlyCollection<string> names) => With(names, disk.ReadReadable);

    /// <inheritdoc/>
    public byte[]? ReadImport(string path) => ImportList.Normal(path) is var name && IsOnDisk(name) ? disk.ReadImport(path) : Read(name);

    /// <inheritdoc/>
    public bool Has(string name) => IsOnDisk(name) ? disk.Has(name) : Read(name) != null;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, long> Sizes() => disk.Sizes().Where(file => IsOnDisk(file.Key))
        .Concat(from file in own where file.Value.Bytes != null select KeyValuePair.Create(file.Key, (long)file.Value.Bytes!.Length))
        .ToDictionary(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public string? WriteProblem(string name) => disk.WriteProblem(name);

    /// <inheritdoc/>
    public string? RemoveProblem(string name) => disk.RemoveProblem(name);

    /// <inheritdoc/>
    public string LeftOut(IEnumerable<string> written) => disk.LeftOut(written);

    /// <summary>The stamp that the file had then, so that what is read of it here is another one than on disk by now.</summary>
    /// <inheritdoc/>
    public string Stamp(string name) => IsOnDisk(name) ? disk.Stamp(name) : own.GetValueOrDefault(name)?.Stamp ?? "";

    /// <inheritdoc/>
    public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null) => throw new NotSupportedException();

    private bool IsOnDisk(string name) => !IsOwn(name) || own.GetValueOrDefault(name)?.Damaged == true;

    private Dictionary<string, byte[]?> With(
        IReadOnlyCollection<string> names, Func<IReadOnlyCollection<string>, IReadOnlyDictionary<string, byte[]?>> read)
    {
        var there = names.Distinct(StringComparer.OrdinalIgnoreCase).ToLookup(IsOnDisk);
        return read([.. there[true]]).Concat(there[false].Select(name => KeyValuePair.Create(name, Read(name))))
            .ToDictionary(StringComparer.OrdinalIgnoreCase);
    }
}
