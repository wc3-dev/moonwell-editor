namespace MoonwellEditor.Session;

/// <summary>
/// One edit the user made, as the steps it took, in order. Each step was done when it was added; undo takes them back from
/// the last one, and redo does them again from the first.
/// </summary>
public sealed class Edit
{
    private readonly List<(Action Redo, Action Undo)> _steps = [];
    private readonly HashSet<IMapPart> _parts;

    internal Edit(IMapPart part) => _parts = [part];

    /// <summary>The parts of the map it changed.</summary>
    internal IReadOnlyCollection<IMapPart> Parts => _parts;

    /// <summary>True when it changed nothing.</summary>
    internal bool Empty => _steps.Count == 0;

    /// <summary>Adds a step that was just done.</summary>
    /// <param name="redo">Makes the change again, after <paramref name="undo"/>.</param>
    /// <param name="undo">Takes the change back.</param>
    public void Did(Action redo, Action undo) => _steps.Add((redo, undo));

    /// <summary>Says that the edit changed another part than the one that makes it.</summary>
    public void Touch(IMapPart part) => _parts.Add(part);

    internal void Undo()
    {
        for (var i = _steps.Count - 1; i >= 0; i--)
        {
            _steps[i].Undo();
        }
    }

    internal void Redo()
    {
        foreach (var (redo, _) in _steps)
        {
            redo();
        }
    }
}
