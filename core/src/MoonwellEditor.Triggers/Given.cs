namespace MoonwellEditor.Triggers;

/// <summary>What a parameter is to hold, with what is in it.</summary>
/// <param name="Kind">What it holds.</param>
/// <param name="Value">The key of a named value, the name of a variable or function, or what was typed.</param>
/// <param name="Inside">
/// What the parameters of a function hold, in their order, each null for the game's own value; or the index of an array. Null for
/// all as the game has them.
/// </param>
public sealed record GivenValue(ParameterKind Kind, string Value, IReadOnlyList<GivenValue?>? Inside);

/// <summary>A function with what its parameters are to hold.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Values">What they hold, in their order; null for one that has the game's own value.</param>
public sealed record GivenFunction(string Name, IReadOnlyList<GivenValue?> Values);

/// <summary>Where a value that is ready to use comes from.</summary>
public enum ReadyFrom
{
    /// <summary>What the trigger's event tells, such as the unit that died.</summary>
    Event,

    /// <summary>What an action before it made.</summary>
    Action,

    /// <summary>What the loop or the condition that it is in goes over.</summary>
    Loop,

    /// <summary>A region of the map.</summary>
    Region,

    /// <summary>A variable of another type.</summary>
    Variable,
}

/// <summary>A value made of what there is where it stands: <c>Owner of (Killing unit)</c>.</summary>
/// <param name="Value">The value.</param>
/// <param name="Text">What it says.</param>
/// <param name="From">Where it comes from.</param>
/// <param name="Rare">Whether it is seldom meant, so that it is to be asked for.</param>
public sealed record ReadyValue(GivenValue Value, string Text, ReadyFrom From, bool Rare);

/// <summary>What a click on the map gives a parameter.</summary>
/// <param name="What">What is clicked.</param>
/// <param name="Value">
/// The value, whose innermost one has an empty text: the thing's name in the script goes there, or for a typed value the id of its
/// type. Null for a point of the ground (<c>setPoint</c>).
/// </param>
/// <param name="Text">What it says, with <c>{name}</c> for what the thing is called.</param>
public sealed record MapClick(MapPick What, GivenValue? Value, string Text);
