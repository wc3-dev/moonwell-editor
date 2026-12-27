namespace MoonwellEditor.Settings;

/// <summary>A folder whose JSON files are watched.</summary>
/// <param name="Path">Its path.</param>
/// <param name="FileOf">What a file in it is called, by its name; null for one that nobody asks about.</param>
internal sealed record WatchedFolder(string Path, Func<string, string?> FileOf);

/// <summary>Says which files in some folders were saved or deleted, by any program.</summary>
/// <param name="settled">
/// Takes what a file is called, once it has been quiet for a moment, on a thread of its own: an editor saves in several steps.
/// </param>
internal sealed class FolderWatch(Action<string> settled) : IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(150);

    private readonly Lock _lock = new();

    // Held while a file is told of, so that what is read of one later is also told later.
    private readonly Lock _telling = new();
    private readonly List<FileSystemWatcher> _watchers = [];

    // The latest event each file was heard with, so only the last one of a burst is acted on.
    private readonly Dictionary<string, long> _pending = [];
    private long _heard;
    private bool _disposed;

    /// <summary>
    /// Starts to watch, once. The folders are made if they are not there. When one cannot be made or watched, none is.
    /// </summary>
    public void Start(IReadOnlyList<WatchedFolder> folders)
    {
        FileSystemWatcher[] failed = [];
        lock (_lock)
        {
            if (_disposed || _watchers.Count > 0)
            {
                return;
            }

            try
            {
                foreach (var folder in folders)
                {
                    Directory.CreateDirectory(folder.Path);
                    _watchers.Add(Watch(folder));
                }
            }
            catch (Exception exception) when (DiskText.IsOfTheDisk(exception) || DiskText.IsOfThePath(exception))
            {
                failed = [.. _watchers];
                _watchers.Clear();
            }
        }

        foreach (var watcher in failed)
        {
            watcher.Dispose();
        }
    }

    /// <summary>Stops watching. Nothing is told once it returns.</summary>
    public void Dispose()
    {
        FileSystemWatcher[] watchers;
        lock (_lock)
        {
            _disposed = true;
            _pending.Clear();
            watchers = [.. _watchers];
            _watchers.Clear();
        }

        // Outside the lock: it waits for an event that is being heard.
        foreach (var watcher in watchers)
        {
            watcher.Dispose();
        }

        lock (_telling)
        {
            // What was being told has been.
        }
    }

    // A temporary file (a name ending in .tmp, or an editor's own) is not heard.
    private FileSystemWatcher Watch(WatchedFolder folder)
    {
        var watcher = new FileSystemWatcher(folder.Path, "*.json")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        void Hear(string? name)
        {
            if (name != null && folder.FileOf(name) is { } file)
            {
                Heard(file);
            }
        }

        watcher.Created += (_, e) => Hear(e.Name);
        watcher.Changed += (_, e) => Hear(e.Name);
        watcher.Deleted += (_, e) => Hear(e.Name);
        watcher.Renamed += (_, e) =>
        {
            Hear(e.OldName);
            Hear(e.Name);
        };
        try
        {
            watcher.EnableRaisingEvents = true;
        }
        catch
        {
            watcher.Dispose();
            throw;
        }

        return watcher;
    }

    private void Heard(string file)
    {
        long mine;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            mine = _pending[file] = ++_heard;
        }

        _ = Task.Delay(Quiet).ContinueWith(_ => Settle(file, mine), TaskScheduler.Default);
    }

    // Runs once the quiet is over, but only for the last event of a burst.
    private void Settle(string file, long heard)
    {
        lock (_telling)
        {
            lock (_lock)
            {
                if (_disposed || !_pending.TryGetValue(file, out var latest) || latest != heard)
                {
                    return;
                }

                _pending.Remove(file);
            }

            settled(file);
        }
    }
}
