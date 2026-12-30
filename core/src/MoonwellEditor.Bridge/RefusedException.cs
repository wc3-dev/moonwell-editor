namespace MoonwellEditor.Bridge;

/// <summary>
/// A message the core refuses for a reason the page can act on. It changed nothing. The page gets the code's name and the
/// message, so it can tell a refusal from a bug.
/// </summary>
/// <param name="code">Why, as a value of an enum the subject lists in <see cref="Subject.Errors"/>.</param>
/// <param name="message">Why, in words for the user.</param>
/// <param name="inner">The failure behind it.</param>
public sealed class RefusedException(Enum code, string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Why.</summary>
    public Enum Code { get; } = code;
}

/// <summary>What any message can fail with, whatever its subject.</summary>
public enum MessageError
{
    /// <summary>The core has no such message.</summary>
    UnknownMessage,

    /// <summary>The message or its arguments are not what the core takes: a bug in the page.</summary>
    BadRequest,

    /// <summary>It failed for a reason the page cannot act on; the message says what.</summary>
    Failed,
}
