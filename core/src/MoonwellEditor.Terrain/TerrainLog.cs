namespace MoonwellEditor.Terrain;

/// <summary>
/// The steps that changed the terrain since the map was opened, by an edit, an undo or a redo, in the order they were made. A
/// page that drew the map after one of them can so catch up on the later ones alone.
/// </summary>
internal sealed class TerrainLog
{
    // A page asks after every change, so it is never far behind.
    private const int Kept = 1000;

    private readonly Queue<TerrainStep> _steps = [];

    /// <summary>How many there were.</summary>
    public int Number { get; private set; }

    /// <summary>Adds one.</summary>
    public void Add(TerrainStep step)
    {
        Number++;
        _steps.Enqueue(step);
        if (_steps.Count > Kept)
        {
            _steps.Dequeue();
        }
    }

    /// <summary>Those after the one with a number; null when they are not all known any more.</summary>
    public IReadOnlyList<TerrainStep>? Since(int number) =>
        number < 0 || number > Number || Number - number > _steps.Count ? null : [.. _steps.TakeLast(Number - number)];
}
