using System.Threading.Channels;

namespace MoonwellEditor.Bridge;

/// <summary>
/// Runs what it is given one at a time, strictly in the order it came. A lock would not do: it lets a newcomer in ahead of
/// those waiting.
/// </summary>
internal sealed class OrderedLine : IDisposable
{
    private readonly Channel<Action> _waiting =
        Channel.CreateUnbounded<Action>(new UnboundedChannelOptions { SingleReader = true });

    public OrderedLine()
    {
        Ended = Task.Run(async () =>
        {
            await foreach (var work in _waiting.Reader.ReadAllAsync())
            {
                work();
            }
        });
    }

    /// <summary>Ends once the line takes no more work and all that was in it has run.</summary>
    public Task Ended { get; }

    /// <summary>Puts work at the end of the line; false when it takes no more. The work must not throw.</summary>
    public bool Add(Action work) => _waiting.Writer.TryWrite(work);

    /// <summary>Takes no more work; what is in the line still runs.</summary>
    public void Dispose() => _waiting.Writer.TryComplete();
}
