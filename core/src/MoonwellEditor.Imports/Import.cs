using MoonwellEditor.Files;
using MoonwellEditor.Session;

namespace MoonwellEditor.Imports;

/// <summary>An imported file of the open map. It never changes: an edit makes another one.</summary>
/// <param name="Path">Its path in the map.</param>
/// <param name="Content">
/// What is in it. A file that was only moved has the very same, and one that was replaced has another.
/// </param>
internal sealed record Import(string Path, Content Content);

/// <summary>
/// What is in an imported file, wherever that is: in the map on disk until a save takes it from there, else in the
/// <see cref="Spool"/>. One that the map lists and does not have is nowhere. It may be read on any thread.
/// </summary>
internal sealed class Content
{
    private readonly IMapStore _map;
    private readonly Spool _spool;
    private volatile Place _place;

    private Content(IMapStore map, Spool spool, Place place) => (_map, _spool, _place) = (map, spool, place);

    /// <summary>What a file of the map's has in it. The map's list can name one that is not there: there is nothing in that.</summary>
    /// <param name="map">The map.</param>
    /// <param name="spool">Where it goes when the map does not have it any more.</param>
    /// <param name="path">What the map on disk calls it.</param>
    public static Content InMap(IMapStore map, Spool spool, string path) => new(map, spool, new Place(path, null));

    /// <summary>What a new file has in it.</summary>
    public static Content New(IMapStore map, Spool spool, byte[] bytes) => new(map, spool, new Place(null, spool.Keep(bytes)));

    /// <summary>What the map on disk calls it; null when it is kept elsewhere, or nowhere.</summary>
    public string? InMapAt => _place.Path;

    /// <summary>The files that it names, once somebody has looked (<see cref="FileNamesIn"/>).</summary>
    public IReadOnlyCollection<string>? Names { get; set; }

    /// <summary>How long it is; null when the map does not have it.</summary>
    /// <param name="sizes">The sizes of the map's files on disk.</param>
    public long? SizeIn(IReadOnlyDictionary<string, long> sizes)
    {
        var place = _place;
        return place.Path is not { } path ? place.Kept?.Length
            : sizes.TryGetValue(path, out var size) ? size
            : _map.Has(path) ? MissingFiles.OrNull(Read)?.Length // an archive's file whose name nobody knew
            : null;
    }

    /// <summary>The bytes; null when the map does not have it.</summary>
    public byte[]? Read()
    {
        while (true)
        {
            var place = _place;
            var bytes = place.Path is { } path ? _map.Read(path) : place.Kept is { } kept ? _spool.Read(kept) : null;

            // A save may have moved it meanwhile.
            if (bytes != null || place == _place)
            {
                return bytes;
            }
        }
    }

    /// <summary>Keeps it outside the map: a save is about to write another file over it there, or to take it away.</summary>
    /// <param name="bytes">The bytes the map has for it; null when it does not have it, so that it is nowhere from then on.</param>
    public void Keep(byte[]? bytes)
    {
        if (_place.Path != null)
        {
            _place = new Place(null, bytes == null ? null : _spool.Keep(bytes));
        }
    }

    /// <summary>Says that a save has put it in the map.</summary>
    /// <param name="path">What the map on disk calls it.</param>
    public void Saved(string path) => _place = new Place(path, null);

    private sealed record Place(string? Path, Kept? Kept);
}
