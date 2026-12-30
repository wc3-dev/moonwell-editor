namespace MoonwellEditor.Settings;

/// <summary>A folder whose JSON files are watched.</summary>
/// <param name="Path">Its path.</param>
/// <param name="FileOf">What a file in it is called, by its name; null for one that nobody asks about.</param>
internal sealed record WatchedFolder(string Path, Func<string, string?> FileOf);

/// <summary>
/// Says which files in some folders were saved or deleted, by any program. A folder can go and be made again meanwhile, as when the
/// user clears it out, so the places of the folders are watched too.
/// </summary>
/// <param name="settled">
/// Takes what a file is called, once it has been quiet for a moment, on a thread of its own: an editor saves in several steps. It
/// gives false for one that it could not take yet, which is then told of again after a while.
/// </param>
internal sealed class FolderWatch(Func<string, bool> settled) : IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan While = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();

    // Held while a file is told of, so that what is read of one later is also told later.
    private readonly Lock _telling = new();
    private IReadOnlyList<Watched> _folders = [];

    // The latest event each file, or folder by its path, was heard with, so only the last one of a burst is acted on.
    private readonly Dictionary<string, long> _pending = [];
    private long _heard;
    private bool _disposed;

    /// <summary>
    /// Starts to watch, once. The folders are made if they are not there. One that cannot be made or watched is not heard of.
    /// </summary>
    /// <param name="folders">The folders, one that is in another after that one.</param>
    public void Start(IReadOnlyList<WatchedFolder> folders)
    {
        lock (_telling)
        {
            lock (_lock)
            {
                if (_disposed || _folders.Count > 0)
                {
                    return;
                }

                _folders = [.. folders.Select(folder => new Watched(folder))];
            }

            foreach (var each in _folders)
            {
                OnDisk(() => Directory.CreateDirectory(each.Folder.Path));
                Renew(each);
            }
        }
    }

    /// <summary>Tells of a file after a while, unless it is about to anyway. Nothing before <see cref="Start"/>.</summary>
    public void TellLater(string file)
    {
        lock (_lock)
        {
            if (_folders.Count == 0 || _pending.ContainsKey(file))
            {
                return;
            }
        }

        Heard(file, While);
    }

    /// <summary>Stops watching. Nothing is told once it returns.</summary>
    public void Dispose()
    {
        FileSystemWatcher[] watchers;
        lock (_lock)
        {
            _disposed = true;
            _pending.Clear();
            watchers = [.. _folders.SelectMany(each => each.Watchers)];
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

    // Does something that the disk may not allow, or that the folder's path does not.
    private static void OnDisk(Action act)
    {
        try
        {
            act();
        }
        catch (Exception exception) when (DiskText.IsOfTheDisk(exception) || DiskText.IsOfThePath(exception))
        {
            // Such as a folder that is not there. It is heard of when it is made.
        }
    }

    // Watches the folder that is at a path now, and the path, and gives the files that are or were there. A watcher stays with its
    // folder: with one that was deleted or moved away it hears nothing of the next one at the path.
    private IReadOnlyList<string> Renew(Watched each)
    {
        var (path, fileOf) = each.Folder;
        var watchers = new List<FileSystemWatcher>();
        OnDisk(() => watchers.Add(WatchPlace(path)));
        OnDisk(() => watchers.Add(WatchFiles(each)));
        OnDisk(() =>
        {
            foreach (var link in Directory.EnumerateFiles(path, "*.json"))
            {
                if (fileOf(Path.GetFileName(link)) is { } file)
                {
                    OnDisk(() =>
                    {
                        if (DiskText.TargetOf(link) is { } target)
                        {
                            watchers.Add(WatchTarget(target, file));
                        }
                    });
                }
            }
        });
        var files = new List<string>();
        OnDisk(() => files.AddRange(
            Directory.EnumerateFiles(path, "*.json").Select(file => fileOf(Path.GetFileName(file))).OfType<string>()));
        IReadOnlyList<FileSystemWatcher> old;
        lock (_lock)
        {
            old = _disposed ? watchers : each.Watchers;
            if (!_disposed)
            {
                each.Watchers = watchers;
            }

            each.Files.UnionWith(files);
            files = [.. each.Files];
        }

        foreach (var watcher in old)
        {
            watcher.Dispose();
        }

        return files;
    }

    private FileSystemWatcher WatchPlace(string path)
    {
        var watcher = new FileSystemWatcher(Path.GetDirectoryName(path)!, Path.GetFileName(path))
        {
            NotifyFilter = NotifyFilters.DirectoryName,
        };
        void Hear() => Heard(path, Quiet);
        watcher.Created += (_, _) => Hear();
        watcher.Deleted += (_, _) => Hear();
        watcher.Renamed += (_, _) => Hear();
        return Started(watcher);
    }

    // A temporary file (a name ending in .tmp, or an editor's own) is not heard.
    private FileSystemWatcher WatchFiles(Watched each)
    {
        var (path, fileOf) = each.Folder;
        var watcher = new FileSystemWatcher(path, "*.json")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        void Hear(string? name)
        {
            if (name != null && fileOf(name) is { } file)
            {
                lock (_lock)
                {
                    each.Files.Add(file);
                }

                Heard(file, Quiet);
            }
        }

        // The file that a new link leads to is watched as well.
        void HearNew(string? name)
        {
            Hear(name);
            OnDisk(() =>
            {
                if (name != null && fileOf(name) != null && DiskText.TargetOf(Path.Combine(path, name)) != null)
                {
                    Heard(path, Quiet);
                }
            });
        }

        watcher.Created += (_, e) => HearNew(e.Name);
        watcher.Changed += (_, e) => Hear(e.Name);
        watcher.Deleted += (_, e) => Hear(e.Name);
        watcher.Renamed += (_, e) =>
        {
            Hear(e.OldName);
            HearNew(e.Name);
        };

        // The folder is gone, or more happened than could be told.
        watcher.Error += (_, _) => Heard(path, Quiet);
        return Started(watcher);
    }

    // The folder does not hear of a file elsewhere that a symbolic link in it leads to.
    private FileSystemWatcher WatchTarget(string target, string file)
    {
        var watcher = new FileSystemWatcher(Path.GetDirectoryName(target)!, Path.GetFileName(target))
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        void Hear() => Heard(file, Quiet);
        watcher.Created += (_, _) => Hear();
        watcher.Changed += (_, _) => Hear();
        watcher.Deleted += (_, _) => Hear();
        watcher.Renamed += (_, _) => Hear();
        return Started(watcher);
    }

    private static FileSystemWatcher Started(FileSystemWatcher watcher)
    {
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

    private void Heard(string what, TimeSpan after)
    {
        long mine;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            mine = _pending[what] = ++_heard;
        }

        _ = Task.Delay(after).ContinueWith(_ => Settle(what, mine), TaskScheduler.Default);
    }

    // Runs once the quiet is over, but only for the last event of a burst.
    private void Settle(string what, long heard)
    {
        lock (_telling)
        {
            lock (_lock)
            {
                if (_disposed || !_pending.TryGetValue(what, out var latest) || latest != heard)
                {
                    return;
                }

                _pending.Remove(what);
            }

            if (_folders.Any(each => each.Folder.Path == what))
            {
                foreach (var file in _folders.Where(each => IsWithin(each.Folder.Path, what)).SelectMany(Renew).ToList())
                {
                    Heard(file, Quiet);
                }
            }
            else if (!settled(what))
            {
                TellLater(what);
            }
        }
    }

    private static bool IsWithin(string path, string folder) =>
        path == folder || path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    private sealed class Watched(WatchedFolder folder)
    {
        public WatchedFolder Folder { get; } = folder;

        public IReadOnlyList<FileSystemWatcher> Watchers { get; set; } = [];

        /// <summary>The files that are or were there, as they are called. Those of a folder that goes are gone too.</summary>
        public HashSet<string> Files { get; } = [];
    }
}
