using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using MoonwellEditor.Core;

namespace MoonwellEditor.DevHost;

/// <summary>
/// One page's WebSocket: each text it sends is a message, each text it gets a reply to one of its own or something the core
/// tells every page.
/// </summary>
internal sealed class PageConnection(EditorCore core, WebSocket socket)
{
    private readonly Channel<string> _outgoing =
        Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>Runs until the page closes, or <paramref name="stop"/>.</summary>
    public async Task Run(CancellationToken stop)
    {
        core.Told += Post;
        var sending = Send();
        try
        {
            while (await Receive(stop) is { } message)
            {
                core.Receive(message, Post);
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // The page went away without closing, or the host stops.
        }
        finally
        {
            core.Told -= Post;
            _outgoing.Writer.TryComplete();
            await sending;
        }
    }

    private void Post(string text) => _outgoing.Writer.TryWrite(text);

    private async Task Send()
    {
        try
        {
            await foreach (var text in _outgoing.Reader.ReadAllAsync())
            {
                await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);
            }

            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            }
        }
        catch (WebSocketException)
        {
            // The page is gone; what is left has nowhere to go.
        }
    }

    // The next whole message; null once the page closes.
    private async Task<string?> Receive(CancellationToken stop)
    {
        var text = new MemoryStream();
        var part = new byte[16 * 1024];
        while (true)
        {
            var received = await socket.ReceiveAsync(part, stop);
            if (received.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            text.Write(part, 0, received.Count);
            if (received.EndOfMessage)
            {
                return Encoding.UTF8.GetString(text.GetBuffer(), 0, (int)text.Length);
            }
        }
    }
}
