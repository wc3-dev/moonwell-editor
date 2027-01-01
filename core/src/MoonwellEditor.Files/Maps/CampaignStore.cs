using System.Text.RegularExpressions;

namespace MoonwellEditor.Files;

/// <summary>
/// A campaign, a <c>.w3n</c>, by the names that a map has for the same files: its object data, texts, constants and list of imports are
/// <c>war3map.w3u</c> and so on here, and <c>war3campaign.w3u</c> in the archive. So what edits those of a map edits those of a campaign.
/// It has none of a map's other files. Its maps are files of it by their names, and <see cref="CampaignFile.FileName"/> says what
/// else it is.
/// </summary>
/// <param name="archive">The archive.</param>
public sealed partial class CampaignStore(IMapStore archive) : IMapStore
{
    /// <summary>The extension of a campaign's archive.</summary>
    public const string Extension = ".w3n";

    /// <summary>The archive's own name for its list of imported files.</summary>
    internal const string ImportList = "war3campaign.imp";

    /// <summary>The folder that World Editor puts a campaign's imported files in.</summary>
    internal const string Imports = @"war3campImported\";

    private const string OfMap = "war3map";
    private const string OfCampaign = "war3campaign";

    /// <summary>
    /// The files that a campaign can have by names of its own, for an archive whose list does not have them.
    /// </summary>
    internal static readonly IReadOnlyList<string> KnownNames =
    [
        CampaignFile.FileName, "war3campaignMisc.txt", "war3campaignSkin.txt", ImportList,
        .. MapStore.ObjectAndStringFiles.Select(name => OfCampaign + name[OfMap.Length..]),
    ];

    /// <inheritdoc/>
    public string Path => archive.Path;

    /// <inheritdoc/>
    public bool IsArchive => archive.IsArchive;

    /// <inheritdoc/>
    public bool IsCampaign => true;

    /// <inheritdoc/>
    public string ImportFolder => Imports;

    /// <summary>Whether a path is that of a campaign's archive, by its extension.</summary>
    public static bool IsAt(string path) => System.IO.Path.GetExtension(path).Equals(Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>The files of a map's settings that a campaign has too, which count in its maps.</summary>
    internal static readonly IReadOnlyList<string> Settings = ["war3mapMisc.txt", "war3mapSkin.txt"];

    /// <summary>Whether a file is one of those, by its name in a map.</summary>
    public static bool IsSetting(string name) => Settings.Contains(name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether a file of a campaign's archive is one of its maps, by its name.</summary>
    internal static bool IsMapName(string name) =>
        !name.Contains('\\') && System.IO.Path.GetExtension(name).ToLowerInvariant() is ".w3x" or ".w3m";

    /// <summary>What a campaign's archive calls a file that a map has by a name; null for one that a campaign does not have.</summary>
    public static string? NameInside(string name) => Shared().IsMatch(name) ? OfCampaign + name[OfMap.Length..]
        : IsOfMap(name) || Taken().IsMatch(name) ? null
        : name;

    /// <inheritdoc/>
    public bool IsMap(string name) => IsMapName(name);

    /// <inheritdoc/>
    public IReadOnlyList<(string Name, byte[]? Bytes)> InCopy(IReadOnlyList<(string Name, byte[]? Bytes)> changed) =>
    [
        .. from file in changed
           let inside = NameInside(file.Name)
           where inside != null || file.Bytes != null
           select (inside ?? throw new InvalidOperationException($"A campaign has no {file.Name}."), file.Bytes),
    ];

    /// <inheritdoc/>
    public byte[]? Read(string name) => NameInside(name) is { } inside ? archive.Read(inside) : null;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, byte[]?> ReadAll(IReadOnlyCollection<string> names) => Named(names, archive.ReadAll);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, byte[]?> ReadReadable(IReadOnlyCollection<string> names) => Named(names, archive.ReadReadable);

    /// <inheritdoc/>
    public byte[]? ReadImport(string path) => NameInside(Files.ImportList.Normal(path)) is { Length: > 0 } inside ? archive.ReadImport(inside) : null;

    /// <inheritdoc/>
    public bool Has(string name) => NameInside(name) is { } inside && archive.Has(inside);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, long> Sizes()
    {
        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var (inside, size) in archive.Sizes())
        {
            // One that a map would have, which can be in any archive, is nothing to a campaign.
            if (Taken().IsMatch(inside))
            {
                sizes[OfMap + inside[OfCampaign.Length..]] = size;
            }
            else if (!IsOfMap(inside))
            {
                sizes[inside] = size;
            }
        }

        return sizes;
    }

    /// <inheritdoc/>
    public string? WriteProblem(string name) => NameInside(name) is { } inside ? archive.WriteProblem(inside) : null;

    /// <inheritdoc/>
    public string? RemoveProblem(string name) => NameInside(name) is { } inside ? archive.RemoveProblem(inside) : null;

    /// <inheritdoc/>
    public string LeftOut(IEnumerable<string> written) => archive.LeftOut(written.Select(NameInside).OfType<string>());

    /// <inheritdoc/>
    public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null) => archive.Write(InCopy(files), stamp);

    /// <inheritdoc/>
    public string Stamp(string name) => archive.Stamp(NameInside(name) ?? name);

    private static Dictionary<string, byte[]?> Named(
        IReadOnlyCollection<string> names, Func<IReadOnlyCollection<string>, IReadOnlyDictionary<string, byte[]?>> read)
    {
        var insides = names.Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(name => name, NameInside, StringComparer.OrdinalIgnoreCase);
        var files = read([.. insides.Values.OfType<string>()]);
        var named = new Dictionary<string, byte[]?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, inside) in insides)
        {
            if (inside == null)
            {
                named[name] = null;
            }
            else if (files.TryGetValue(inside, out var bytes))
            {
                named[name] = bytes;
            }
        }

        return named;
    }

    // One that only a map has: its terrain, its script and the like.
    private static bool IsOfMap(string name) => name.StartsWith(OfMap, StringComparison.OrdinalIgnoreCase) && ImportPath.IsOwn(name);

    // The files that a map and a campaign both have, by a map's names.
    [GeneratedRegex(@"^war3map((skin)?\.w3[utbdahq]|\.(wts|imp)|(misc|skin)\.txt)$", RegexOptions.IgnoreCase)]
    private static partial Regex Shared();

    // The same by a campaign's.
    [GeneratedRegex(@"^war3campaign((skin)?\.w3[utbdahq]|\.(wts|imp)|(misc|skin)\.txt)$", RegexOptions.IgnoreCase)]
    private static partial Regex Taken();
}
