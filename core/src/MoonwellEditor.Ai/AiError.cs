namespace MoonwellEditor.Ai;

/// <summary>Why a message about an AI is refused.</summary>
public enum AiError
{
    /// <summary>No AI of this id is open or in the map.</summary>
    NoAi,

    /// <summary>The file is no AI that the editor can read and write back as it is.</summary>
    AiUnreadable,

    /// <summary>The AI has edits that are not saved, and the page did not say to drop them.</summary>
    AiUnsaved,

    /// <summary>The file that was to be written is open as an AI of its own.</summary>
    AiOpen,

    /// <summary>The file could not be written; the message says why.</summary>
    AiNotWritten,

    /// <summary>No script can be made of the AI; the message says why.</summary>
    NoScript,

    /// <summary>The list has no such line.</summary>
    NoLine,

    /// <summary>The AI cannot have such a value.</summary>
    BadAiValue,
}
