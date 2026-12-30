namespace MoonwellEditor.Bridge;

/// <summary>Something a subject tells the page on its own, by name.</summary>
/// <param name="name">Its name within its subject (<c>changed</c>); the page hears <c>map.changed</c>.</param>
public abstract class Event(string name)
{
    /// <summary>The event's name within its subject.</summary>
    public string Name { get; } = name;

    /// <summary>The type of what it carries.</summary>
    public abstract Type Payload { get; }

    /// <summary>Where the event goes; the runner sets it.</summary>
    internal Action<object>? Sent { get; set; }
}

/// <summary>An event that carries a <typeparamref name="T"/>.</summary>
/// <typeparam name="T">What it carries.</typeparam>
/// <param name="name">Its name within its subject.</param>
public sealed class Event<T>(string name) : Event(name)
    where T : notnull
{
    /// <inheritdoc/>
    public override Type Payload => typeof(T);

    /// <summary>
    /// Sends the event. Within a command it reaches the page before the command's answer does. It may be called on any
    /// thread.
    /// </summary>
    public void Send(T payload) => Sent?.Invoke(payload);
}
