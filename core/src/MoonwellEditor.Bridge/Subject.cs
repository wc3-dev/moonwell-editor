namespace MoonwellEditor.Bridge;

/// <summary>
/// One subject of the editor, such as its objects: what the page can ask of it, what it tells the page, the files it
/// serves, and the rules both sides keep. A subject's module makes one, and the core lists them all.
/// </summary>
/// <param name="name">The subject's name, which every message of it starts with.</param>
public abstract class Subject(string name)
{
    /// <summary>The subject's name.</summary>
    public string Name { get; } = name;

    /// <summary>
    /// Whether its commands touch the open map. Those run one at a time with every other such subject's, in the order they
    /// came. Any other subject's run in a line of its own, so they never wait for the map's.
    /// </summary>
    public virtual bool TouchesMap => true;

    /// <summary>What the page can ask of it.</summary>
    public virtual IReadOnlyList<Command> Commands => [];

    /// <summary>What it tells the page.</summary>
    public virtual IReadOnlyList<Event> Events => [];

    /// <summary>The files it serves by address.</summary>
    public virtual IReadOnlyList<FileAddress> Files => [];

    /// <summary>The enums of the codes its commands are refused with.</summary>
    public virtual IReadOnlyList<Type> Errors => [];

    /// <summary>
    /// The static classes whose public properties are rules the page needs too: constants and small tables, which it gets
    /// by the same names in camelCase.
    /// </summary>
    public virtual IReadOnlyList<Type> Rules => [];
}
