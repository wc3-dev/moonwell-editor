namespace MoonwellEditor.Settings;

/// <summary>
/// Looks which maps are still there. Windows takes many seconds to say so of a map on a server that is off, so each is looked for on
/// a thread of its own, and nobody waits longer than they want to.
/// </summary>
/// <param name="attributes">Gives the attributes of a file or a folder, or throws when it is not there.</param>
internal sealed class MapFinder(Func<string, FileAttributes> attributes)
{
    private readonly Lock _lock = new();

    // Those looked for last. One that is still looked for is not looked for twice.
    private readonly Dictionary<string, Task<FileAttributes?>> _looks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Looks for maps. One that is not found in time counts as gone.</summary>
    public IReadOnlyList<RecentMap> Find(IReadOnlyList<string> maps, TimeSpan within)
    {
        Task<FileAttributes?>[] looks = [.. maps.Select(Look)];
        Task.WaitAll(looks, within);
        return
        [
            .. maps.Zip(looks, (map, look) =>
            {
                var found = look.IsCompleted ? look.Result : null;
                return new RecentMap(map, found != null, found is { } its && !its.HasFlag(FileAttributes.Directory));
            }),
        ];
    }

    private Task<FileAttributes?> Look(string map)
    {
        lock (_lock)
        {
            if (!_looks.TryGetValue(map, out var look) || look.IsCompleted)
            {
                _looks[map] = look = Task.Factory.StartNew(
                    () => AttributesOf(map), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }

            return look;
        }
    }

    private FileAttributes? AttributesOf(string map)
    {
        try
        {
            return attributes(map);
        }
        catch (Exception exception) when (DiskText.IsOfTheDisk(exception) || DiskText.IsOfThePath(exception))
        {
            return null;
        }
    }
}
