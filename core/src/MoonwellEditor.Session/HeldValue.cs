namespace MoonwellEditor.Session;

/// <summary>
/// What a part has of the map's files as one value, which never changes itself: an edit puts another in its place. It is read when it
/// is first asked for, and held from the first edit on, so that a save writes it. While another program has a file of it, it is read
/// again with each question until it is held.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="part">The part that has it.</param>
/// <param name="read">Reads it from the map on disk.</param>
/// <param name="check">
/// Throws a <see cref="Bridge.RefusedException"/> when it cannot be edited: the files could not be read, or are others on disk by now.
/// </param>
/// <param name="isUnread">
/// Whether a file of it could not be read the last time only because another program had it just then; null for a part that does not
/// tell that from a broken one.
/// </param>
public sealed class HeldValue<T>(OpenMap map, IMapPart part, Func<T> read, Action check, Func<bool>? isUnread = null)
    where T : class
{
    private T? _now;
    private T? _saved;

    /// <summary>The value as it is now.</summary>
    public T Now
    {
        get
        {
            var saved = Saved;
            return _now ??= saved;
        }
    }

    /// <summary>The value as it was read, or last saved.</summary>
    public T Saved
    {
        get
        {
            if (_saved == null)
            {
                return _saved = read();
            }

            if (!IsHeld && IsUnread)
            {
                (_now, _saved) = (null, read());
                if (!IsUnread)
                {
                    map.Found(part);
                }
            }

            return _saved;
        }
    }

    /// <summary>Whether a file of it is still to be read, as another program had it.</summary>
    public bool IsUnread => isUnread?.Invoke() == true;

    /// <summary>Whether it was edited, also when an undo took that back.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Holds it from now on. A save is refused then once a file of it is another one on disk.</summary>
    public void Hold()
    {
        if (IsHeld)
        {
            return;
        }

        _ = Now;
        check();
        IsHeld = true;
    }

    /// <summary>Makes an edit of the part. One that gives the value it was given changed nothing.</summary>
    /// <param name="make">Makes the new value of the one there is.</param>
    /// <param name="joins">What it has in common with the edits it goes on with (see <see cref="OpenMap.Do"/>).</param>
    public void Do(Func<Edit, T, T> make, object? joins = null)
    {
        Hold();
        map.Do(
            part,
            edit =>
            {
                var after = make(edit, Now);
                if (!after.Equals(Now))
                {
                    Put(edit, after);
                }
            },
            joins);
    }

    /// <summary>Puts another value in its place, as a step of an edit.</summary>
    public void Put(Edit edit, T after)
    {
        var before = Now;
        _now = after;
        edit.Did(() => _now = after, () => _now = before);
    }

    /// <summary>The map was saved: what is held is on disk now.</summary>
    public void KeepSaved()
    {
        if (IsHeld)
        {
            _saved = Now;
        }
    }
}
