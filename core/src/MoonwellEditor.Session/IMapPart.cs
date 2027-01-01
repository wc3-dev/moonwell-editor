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
    /// counts for nothing. It is asked again only when the part, the one that it <see cref="CountsWith"/> or the map's strings were
    /// changed, and after a save.
    /// </summary>
    int Changes();

    /// <summary>Another part that holds some of what <see cref="Changes"/> counts; null for none.</summary>
    IMapPart? CountsWith => null;

    /// <summary>
    /// Puts its files into a save, each as it is now; one that equals the map's is not written. The parts before it in the
    /// map's list have put theirs.
    /// </summary>
    void Write(SaveFiles save);

    /// <summary>Everything was saved: what it holds now is what is on disk.</summary>
    void Saved();

    /// <summary>
    /// The save that <see cref="Write"/> was asked for came to nothing. The map is as it was, unless <see cref="OpenMap.PartlySaved"/>
    /// says otherwise.
    /// </summary>
    void NotSaved()
    {
    }

    /// <summary>
    /// The map was just saved from another one, which is open no longer: takes over what this part of that one knows of what the save
    /// wrote and the files do not say.
    /// </summary>
    /// <param name="from">The same part of the other map.</param>
    void TakeOver(IMapPart from)
    {
    }

    /// <summary>
    /// The map takes the place of another one in the editor, as it was read again or saved as this one: keeps open what the user has
    /// open there beside the map, such as files outside it, each as it is on disk now.
    /// </summary>
    /// <param name="from">The same part of the other map.</param>
    void KeepOpen(IMapPart from)
    {
    }

    /// <summary>
    /// What it has now that World Editor does not take a melee map to have, each named for the user (<c>triggers of its own</c>); none
    /// for a part that has nothing to do with it. Null when that cannot be told, as a file cannot be read: the map's mark then stays as
    /// it is.
    /// </summary>
    IReadOnlyList<string>? AgainstMelee() => [];

    /// <summary>Whether the last save changed what the page shows of it, as other parts put files that it shows too.</summary>
    bool ChangedBySave => false;

    /// <summary>
    /// The map's game data option is another one (<see cref="OpenMap.Options"/>), or that of before again. Gives whether it shows anything
    /// by it.
    /// </summary>
    bool OptionsChanged() => false;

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

    /// <summary>Forgets, in an edit of another part, things that are gone from the map: what named one names nothing.</summary>
    /// <param name="edit">The edit, which takes its steps.</param>
    /// <param name="names">The names they had in the script.</param>
    void Forget(Edit edit, IReadOnlySet<string> names)
    {
    }

    /// <summary>
    /// Every place in it, as it is now, that names a file by its path, whether the map has that file or not. Only looking must not
    /// keep a save from being made when a file is another one on disk by then, so what is read for it is read from the map itself.
    /// </summary>
    IEnumerable<FileUse> FileUses() => [];

    /// <summary>Another number whenever <see cref="FileUses"/> can give others though nothing in it was edited, as after a save.</summary>
    int FileUsesVersion => 0;

    /// <summary>
    /// Whether something that can name files could not be read when <see cref="FileUses"/> was asked last, and may be the next time.
    /// </summary>
    bool MissedUses => false;

    /// <summary>
    /// Follows, in an edit of another part, files of the map that got other paths, went, or have something else in them. A part that
    /// cannot be edited leaves its data as they are, and refuses nothing.
    /// </summary>
    /// <param name="edit">The edit, which takes its steps.</param>
    /// <param name="files">What became of the files.</param>
    void FollowFiles(Edit edit, FileChanges files)
    {
    }

    /// <summary>Is told that another part is about to make an edit, for what cannot be known any more after it.</summary>
    /// <param name="part">The part that makes it.</param>
    /// <param name="about">The object that it is about; null for any other edit.</param>
    void Before(IMapPart part, EditedObject? about)
    {
    }

    /// <summary>
    /// Follows an edit of another part once that has changed all it is to change. It is told only of one that did, and refuses nothing.
    /// </summary>
    /// <param name="edit">The edit, which takes its steps.</param>
    /// <param name="part">The part that made it.</param>
    /// <param name="about">The object that it is about; null for any other edit.</param>
    void After(Edit edit, IMapPart part, EditedObject? about)
    {
    }
}

/// <summary>The object that an edit of the object data makes, changes or deletes.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="Id">Its id.</param>
public sealed record EditedObject(ObjectKind Kind, string Id);
