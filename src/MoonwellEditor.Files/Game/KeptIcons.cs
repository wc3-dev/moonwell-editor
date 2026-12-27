namespace MoonwellEditor.Files.Game;

/// <summary>
/// The icons decoded lately, as PNG: the tree asks for the same few hundred again and again. The page of the map's files shows whole
/// textures by them, a PNG of which has some megabytes, so they are kept by how much room they take. Null is kept for a path with none.
/// </summary>
/// <param name="room">How many bytes are kept.</param>
internal sealed class KeptIcons(long room = 100_000_000)
{
    // What an icon takes besides its bytes, about: a path without one takes room too.
    private const int Beside = 200;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, byte[]?> _icons = new(StringComparer.OrdinalIgnoreCase);
    private long _taken;

    /// <summary>Finds what is kept for a key, by mode and path as asked; false when nothing is.</summary>
    public bool TryGet(string key, out byte[]? png)
    {
        lock (_lock)
        {
            return _icons.TryGetValue(key, out png);
        }
    }

    /// <summary>Keeps an icon, and forgets all the others where there is no room for it.</summary>
    public void Keep(string key, byte[]? png)
    {
        var size = Beside + (png?.Length ?? 0);
        lock (_lock)
        {
            if (_taken + size > room)
            {
                _icons.Clear();
                _taken = 0;
            }

            if (size <= room && _icons.TryAdd(key, png))
            {
                _taken += size;
            }
        }
    }
}
