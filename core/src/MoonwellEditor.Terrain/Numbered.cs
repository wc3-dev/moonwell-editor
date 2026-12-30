namespace MoonwellEditor.Terrain;

/// <summary>
/// What is placed on the map, by numbers that stay the same while it is open: none is given twice, and what an undo brings back
/// has its own again. Things of one file are in its order by their numbers.
/// </summary>
internal sealed class Numbered<T>
    where T : class
{
    private readonly SortedDictionary<int, T> _all = [];
    private int _last;

    /// <summary>Numbers what the map's file has from 1, in its order.</summary>
    public Numbered(IEnumerable<T> all)
    {
        foreach (var each in all)
        {
            _all[++_last] = each;
        }
    }

    /// <summary>All there are now, by their numbers.</summary>
    public IReadOnlyDictionary<int, T> All => _all;

    /// <summary>The one with a number; null when there is none now.</summary>
    public T? Find(int number) => _all.GetValueOrDefault(number);

    /// <summary>A number for a new one.</summary>
    public int Next() => ++_last;

    /// <summary>Puts one at its number, or takes it away.</summary>
    public void Set(int number, T? value)
    {
        if (value == null)
        {
            _all.Remove(number);
        }
        else
        {
            _all[number] = value;
        }
    }
}
