namespace MoonwellEditor.Session;

/// <summary>
/// The edits made since the map was opened, whatever their subject. Undo walks back one edit at a time; a new edit drops
/// the edits that were undone, so they can no longer be redone.
/// </summary>
internal sealed class History
{
    private readonly List<Edit> _edits = [];

    // How many edits of the list are done; the ones after it were undone.
    private int _done;

    // How many edits were done when the files were last saved (0 when opened); -1 when that state is gone.
    private int _saved;

    /// <summary>True when the edits done are not those the files were opened or last saved with.</summary>
    public bool Dirty => _done != _saved;

    public bool CanUndo => _done > 0;

    public bool CanRedo => _done < _edits.Count;

    /// <summary>
    /// Adds an edit that was just made: to the last one, when it goes on with that and nothing was undone or saved since.
    /// </summary>
    public void Add(Edit edit)
    {
        if (edit.Joins != null && CanUndo && !CanRedo && _saved != _done && edit.Joins.Equals(_edits[^1].Joins))
        {
            _edits[^1].Join(edit);
            return;
        }

        _edits.RemoveRange(_done, _edits.Count - _done);
        if (_saved > _done)
        {
            _saved = -1;
        }

        _edits.Add(edit);
        _done++;
    }

    /// <summary>Undoes the last edit and returns it; null when there is none.</summary>
    public Edit? Undo()
    {
        if (!CanUndo)
        {
            return null;
        }

        _done--;
        _edits[_done].Undo();
        return _edits[_done];
    }

    /// <summary>Makes the last undone edit again and returns it; null when there is none.</summary>
    public Edit? Redo()
    {
        if (!CanRedo)
        {
            return null;
        }

        _edits[_done].Redo();
        _done++;
        return _edits[_done - 1];
    }

    /// <summary>Marks the current state as the one on disk (after a save).</summary>
    public void Saved() => _saved = _done;
}
