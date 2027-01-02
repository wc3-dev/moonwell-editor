namespace MoonwellEditor.Files;

/// <summary>
/// A map in a campaign's archive, by a path that goes on from that of the campaign: <c>Saga.w3n\Chapter1.w3x</c>. What is read and written
/// is a copy of it outside the campaign, and each save puts that back into it.
/// </summary>
public sealed class MapInCampaign : IMapStore
{
    private readonly MapArchive _campaign;
    private readonly string _name;
    private readonly MapArchive _copy;

    // The campaign's stamp when the copy was last like the map in it.
    private string _stamp;

    private MapInCampaign(MapArchive campaign, string name, MapArchive copy, string stamp)
    {
        (_campaign, _name, _copy, _stamp) = (campaign, name, copy, stamp);
        Campaign = new CampaignStore(campaign);
        CampaignObjects = CampaignObjects.Read(Campaign);
    }

    /// <inheritdoc/>
    public string Path => PathOf(_campaign.Path, _name);

    /// <inheritdoc/>
    public bool IsArchive => true;

    /// <inheritdoc/>
    public IMapStore Campaign { get; }

    /// <inheritdoc/>
    public CampaignObjects CampaignObjects { get; }

    /// <inheritdoc/>
    public bool HasOlderObjects => !CampaignObjects.IsSame(CampaignObjects.Read(Campaign));

    /// <inheritdoc/>
    public string OnDisk => Now().Path;

    /// <inheritdoc/>
    public bool IsThere => File.Exists(_campaign.Path) && MissingFiles.TryRead(() => _campaign.Has(_name) ? [] : null, out var there) && there != null;

    /// <summary>For tests: runs when the copy has the save, just before the campaign gets it.</summary>
    internal Action? BeforePutBack { get; set; }

    /// <summary>The path of a map in a campaign.</summary>
    public static string PathOf(string campaign, string map) => $@"{campaign}\{map}";

    /// <summary>The campaign and the map in it that a path leads to; null for any other path.</summary>
    public static (string Campaign, string Map)? Parted(string path)
    {
        for (var at = path.Length; (at = path.LastIndexOf('\\', at - 1)) > 0;)
        {
            if (CampaignStore.IsAt(path[..at]) && File.Exists(path[..at]))
            {
                return (path[..at], path[(at + 1)..]);
            }
        }

        return null;
    }

    /// <summary>Opens a map of a campaign.</summary>
    /// <param name="campaign">The campaign's archive.</param>
    /// <param name="map">The map's name in it.</param>
    /// <exception cref="FileNotFoundException">The campaign has no such map.</exception>
    /// <exception cref="MapArchiveException">The campaign or the map cannot be read.</exception>
    public static MapInCampaign Open(string campaign, string map)
    {
        var archive = MapArchive.Open(campaign);
        var stamp = archive.Stamp(map);
        var bytes = Need(archive, map);
        var path = System.IO.Path.Combine(CampaignCopies.NewFolder(), System.IO.Path.GetFileName(map));
        File.WriteAllBytes(path, bytes);
        return new MapInCampaign(archive, map, MapArchive.Open(path), stamp);
    }

    /// <summary>A file of the map. Its object files have the campaign's objects too.</summary>
    /// <inheritdoc/>
    public byte[]? Read(string name)
    {
        var copy = Now();
        return CampaignObjects.FileOf(name) is var (kind, skin) ? CampaignObjects.Joined(kind, skin, copy.Read) : copy.Read(name);
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, byte[]?> ReadAll(IReadOnlyCollection<string> names) => WithObjects(Now().ReadAll(names));

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, byte[]?> ReadReadable(IReadOnlyCollection<string> names) => WithObjects(Now().ReadReadable(names));

    /// <summary>A file of the map, else one of the campaign, which its maps find too.</summary>
    /// <inheritdoc/>
    public byte[]? ReadImport(string path) => Now().ReadImport(path) ?? Campaign.ReadImport(path);

    /// <inheritdoc/>
    public bool Has(string name) => Now().Has(name) || (CampaignObjects.FileOf(name) != null && Read(name) != null);

    /// <summary>The map as it is without the campaign: with that one's objects, constants and files, which it has none of itself.</summary>
    /// <inheritdoc/>
    public IReadOnlyList<(string Name, byte[]? Bytes)> InCopy(IReadOnlyList<(string Name, byte[]? Bytes)> changed)
    {
        var copy = Now();
        var files = changed.ToDictionary(file => file.Name, file => file.Bytes, StringComparer.OrdinalIgnoreCase);
        foreach (var name in MapStore.ObjectAndStringFiles.Where(name => CampaignObjects.FileOf(name) != null && !files.ContainsKey(name)))
        {
            if (Read(name) is { } joined && !joined.AsSpan().SequenceEqual(copy.Read(name)))
            {
                files[name] = joined;
            }
        }

        var come = Campaign.Sizes().Keys
            .Where(name => !Campaign.IsMap(name) && !ImportPath.IsOwn(name) && !files.ContainsKey(name) && !copy.Has(name))
            .ToList();
        var settings = CampaignStore.Settings.Where(name => !files.ContainsKey(name) && !copy.Has(name));
        foreach (var (name, bytes) in Campaign.ReadReadable([.. come, .. settings]))
        {
            if (bytes != null)
            {
                files[name] = CampaignStore.IsSetting(name) ? CampaignObjects.WrittenOut(bytes) : bytes;
            }
        }

        var list = files.TryGetValue(ImportList.FileName, out var now) ? now : MissingFiles.OrNull(() => copy.Read(ImportList.FileName));
        if (come.Count > 0 && ImportList.Changed(list, [], come) is { } listed)
        {
            files[ImportList.FileName] = listed;
        }

        return [.. files.Select(file => (file.Key, file.Value))];
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, long> Sizes() => Now().Sizes();

    /// <inheritdoc/>
    public string? WriteProblem(string name) => _copy.WriteProblem(name) ?? _campaign.WriteProblem(_name);

    /// <inheritdoc/>
    public string? RemoveProblem(string name) => _copy.RemoveProblem(name);

    /// <inheritdoc/>
    public string LeftOut(IEnumerable<string> written) => Now().LeftOut(written);

    /// <summary>The stamp of the copy, which is another one once the campaign has another map by the name.</summary>
    /// <inheritdoc/>
    public string Stamp(string name) => Now().Stamp(name);

    /// <inheritdoc/>
    public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
    {
        var copy = Now();
        var before = copy.Path + ".before";
        File.Copy(copy.Path, before, true);
        try
        {
            copy.Write(CampaignObjects.Apart(files, copy.Read), stamp);
            PutBack(copy, before);
        }
        finally
        {
            Disk.TryDelete(before);
        }

        _stamp = _campaign.Stamp(_name);
        CampaignObjects.Keep(files, copy.Read);
    }

    // Puts the copy, which was saved, into the campaign.
    private void PutBack(MapArchive copy, string before)
    {
        BeforePutBack?.Invoke();
        try
        {
            _campaign.Write([(_name, File.ReadAllBytes(copy.Path))], _stamp);
        }
        catch (MapArchiveException exception) when (exception.Saved)
        {
            _stamp = _campaign.Stamp(_name);
            throw;
        }
        catch
        {
            // The map in the campaign is as it was, and so the copy has to be.
            File.Copy(before, copy.Path, true);
            throw;
        }
    }

    private static byte[] Need(MapArchive campaign, string map) => campaign.Read(map)
        ?? throw new FileNotFoundException(Texts.Get("campaign.noMap", ("path", campaign.Path), ("map", map)), PathOf(campaign.Path, map));

    private IReadOnlyDictionary<string, byte[]?> WithObjects(IReadOnlyDictionary<string, byte[]?> files) =>
        files.ToDictionary(
            file => file.Key, file => CampaignObjects.FileOf(file.Key) == null ? file.Value : Read(file.Key), StringComparer.OrdinalIgnoreCase);

    // The copy as the map in the campaign is now. Another program can have saved that, or have cleared the folder of the copy.
    private MapArchive Now()
    {
        var stamp = _campaign.Stamp(_name);
        if (stamp != _stamp || !File.Exists(_copy.Path))
        {
            var bytes = Need(_campaign, _name);
            if (!File.Exists(_copy.Path) || !File.ReadAllBytes(_copy.Path).AsSpan().SequenceEqual(bytes))
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_copy.Path)!);
                File.WriteAllBytes(_copy.Path, bytes);
            }

            _stamp = stamp;
        }

        return _copy;
    }
}
