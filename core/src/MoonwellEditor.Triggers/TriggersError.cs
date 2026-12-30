namespace MoonwellEditor.Triggers;

/// <summary>Why a message about the map's triggers is refused.</summary>
public enum TriggersError
{
    /// <summary>The game has no list of trigger functions.</summary>
    NoCatalog,

    /// <summary>The map's triggers cannot be edited; the message says why.</summary>
    TriggersReadOnly,

    /// <summary>The triggers have no such item, function or parameter, or the game no such function or value.</summary>
    NotThere,

    /// <summary>A name that is empty, or no variable's.</summary>
    BadName,

    /// <summary>Another item has the name, or one that is the same in the script.</summary>
    NameTaken,

    /// <summary>A value the type does not take.</summary>
    BadTriggerValue,

    /// <summary>Text a map file cannot hold.</summary>
    BadTriggerText,

    /// <summary>A place the item or function cannot go to.</summary>
    BadPlace,
}
