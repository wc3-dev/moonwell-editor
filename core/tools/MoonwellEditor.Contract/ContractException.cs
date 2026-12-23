namespace MoonwellEditor.Contract;

/// <summary>A type the page has no words for, or two it could not tell apart.</summary>
/// <param name="message">What is wrong, with the path to the type.</param>
public sealed class ContractException(string message) : Exception(message);
