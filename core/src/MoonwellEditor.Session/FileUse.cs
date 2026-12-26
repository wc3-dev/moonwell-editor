using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>What names a file by its path.</summary>
public enum FileUser
{
    /// <summary>An object, in one of its fields.</summary>
    Object,

    /// <summary>A trigger, in a value or in a text of its own.</summary>
    Trigger,

    /// <summary>A variable of the triggers, which starts with it.</summary>
    Variable,

    /// <summary>The map's own script, which goes with its triggers.</summary>
    Script,

    /// <summary>A sound or a piece of music.</summary>
    Sound,

    /// <summary>A light of the map's own.</summary>
    Light,

    /// <summary>A picture or a model that the players see before the game.</summary>
    Screen,

    /// <summary>Another file of the map: a model with a texture, or a text that says how the game looks.</summary>
    File,
}

/// <summary>One place in the open map that names a file.</summary>
/// <param name="User">What names it.</param>
/// <param name="File">The path as it is there.</param>
/// <param name="Name">What names it, for the user: an object's or a trigger's name, or another file's path.</param>
/// <param name="Field">Where in that, for the user; empty when there is no more to say.</param>
/// <param name="Kind">An object's kind.</param>
/// <param name="Id">An object's id, or the number of a trigger or a variable.</param>
public sealed record FileUse(FileUser User, string File, string Name, string Field = "", ObjectKind? Kind = null, string? Id = null)
{
    /// <summary>
    /// Whether what names the file follows it to another path (<see cref="IMapPart.FollowFiles"/>). A text that the user wrote, and a
    /// file that no part edits, stay as they are.
    /// </summary>
    public bool Follows { get; init; } = true;
}
