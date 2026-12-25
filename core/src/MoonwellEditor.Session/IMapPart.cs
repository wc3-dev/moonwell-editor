namespace MoonwellEditor.Session;

/// <summary>
/// A subject's part of the open map, such as its objects: it reads its files with <see cref="OpenMap.Read"/>, changes what
/// they hold through <see cref="OpenMap.Do"/>, and puts them into a save.
/// </summary>
public interface IMapPart
{
    /// <summary>The name its version goes by in what the page is told.</summary>
    string Name { get; }

    /// <summary>What was wrong with its files when they were read, for the user.</summary>
    IReadOnlyList<string> Problems { get; }

    /// <summary>
    /// How many of its things differ from the map as it was opened or last saved. An edit that was undone or changed back
    /// counts for nothing. It is asked again only when the part or the map's strings were changed, and after a save.
    /// </summary>
    int Changes();

    /// <summary>
    /// Puts its files into a save, each as it is now; one that equals the map's is not written. The parts before it in the
    /// map's list have put theirs.
    /// </summary>
    void Write(SaveFiles save);

    /// <summary>Everything was saved: what it holds now is what is on disk.</summary>
    void Saved();

    /// <summary>
    /// One of its files as it is now, with the edits that are not saved, for another part that shows something of it. Null for
    /// a file that is not its own or that it has not changed.
    /// </summary>
    byte[]? Now(string name) => null;

    /// <summary>
    /// Follows, in an edit of another part, things on the map that got other names in the script (<c>gg_rct_Camp</c>).
    /// </summary>
    /// <param name="edit">The edit, which takes its steps.</param>
    /// <param name="names">The names now, by those before.</param>
    void Follow(Edit edit, IReadOnlyDictionary<string, string> names)
    {
    }
}
