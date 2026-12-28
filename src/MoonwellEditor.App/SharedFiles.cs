using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Web.WebView2.Core;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.App;

/// <summary>
/// Gives the page files of the core's in memory that both share, many at a time. A web request for each took ten times as long
/// for the thousand megabytes a map in Definitive Edition has (measured 2026-12-26). Its members are for the window's thread.
/// </summary>
/// <param name="core">The page's browser.</param>
/// <param name="share">Makes memory of a size that the page can share.</param>
/// <param name="find">Finds a file by its address; null when there is none.</param>
/// <param name="pause">
/// How long after files are tried again that could not go over, as when Windows is short of memory, in milliseconds. It gets
/// longer with each try. The page waits for them for as long as it is there.
/// </param>
internal sealed class SharedFiles(
    CoreWebView2 core, Func<ulong, CoreWebView2SharedBuffer> share, Func<string, Task<PageFile?>> find, int pause = 500, Action<string>? broke = null)
{
    // How much goes over at once. Less keeps the page waiting for the first, more keeps it busy for too long with them all.
    private const long Most = 24 << 20;

    // Where one file ends and the next begins: the page reads numbers of four bytes from some.
    private const int Even = 16;

    // How many times as long as the first pause the longest is.
    private const int LongestPause = 8;

    private readonly Channel<Found> _found = Channel.CreateUnbounded<Found>(new UnboundedChannelOptions { SingleReader = true });
    private bool _gives;
    private bool _stopped;

    /// <summary>
    /// Finds files, and gives each to the page as soon as it is there.
    /// </summary>
    /// <param name="message">What the page asked for: <c>{"files":[[7,"/assets/file?path=..."]]}</c>, each with a number.</param>
    public void Ask(string message)
    {
        JsonElement root;
        try
        {
            root = JsonSerializer.Deserialize<JsonElement>(message);
        }
        catch (JsonException)
        {
            return;
        }

        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("files", out var files)
            || files.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var file in files.EnumerateArray())
        {
            if (file.ValueKind == JsonValueKind.Array
                && file.GetArrayLength() >= 2
                && file[0].TryGetInt64(out var number)
                && file[1].ValueKind == JsonValueKind.String
                && file[1].GetString() is { } address)
            {
                Find(number, address);
            }
        }

        Give();
    }

    /// <summary>Gives nothing more, and lets go of what was found: the page is gone.</summary>
    public void Stop()
    {
        _stopped = true;
        _found.Writer.TryComplete();
        while (_found.Reader.TryRead(out _))
        {
            // Nobody takes it.
        }
    }

    private async void Find(long number, string address)
    {
        byte[]? bytes;
        try
        {
            bytes = (await find(address).ConfigureAwait(false))?.Bytes;
        }
        catch (Exception exception)
        {
            // One that cannot be read is as good as none.
            broke?.Invoke($"shared file request failed ({address}): {exception}");
            bytes = null;
        }

        _found.Writer.TryWrite(new Found(number, bytes));
    }

    private async void Give()
    {
        if (_gives)
        {
            return;
        }

        _gives = true;
        while (await _found.Reader.WaitToReadAsync())
        {
            var files = new List<Found>();
            long size = 0;
            while (size < Most && _found.Reader.TryRead(out var next))
            {
                files.Add(next);
                size += Room(next);
            }

            for (var longer = 1; !_stopped && !await Gave(files, size); longer = Math.Min(longer * 2, LongestPause))
            {
                await Task.Delay(longer * pause);
            }
        }
    }

    // False when it did not work. The browser may have ended, and its files with it: the next page has another, and asks anew. This is
    // stopped then.
    private async Task<bool> Gave(List<Found> files, long size)
    {
        try
        {
            using var shared = share((ulong)Math.Max(size, Even));
            var memory = shared.Buffer;
            await Task.Run(() => Copy(files, memory));
            if (!_stopped)
            {
                core.PostSharedBufferToScript(shared, CoreWebView2SharedBufferAccess.ReadOnly, Places(files));
            }

            return true;
        }
        catch (Exception exception) when (PageView.IsOfBrowser(exception))
        {
            return false;
        }
    }

    private static long Room(Found file) => ((file.Bytes?.Length ?? 0) + Even - 1) / Even * Even;

    private static unsafe void Copy(List<Found> files, nint memory)
    {
        var to = (byte*)memory;
        foreach (var file in files)
        {
            file.Bytes?.CopyTo(new Span<byte>(to, file.Bytes.Length));
            to += Room(file);
        }
    }

    // Where each file is, by its number, and how long: [[7,0,1024]], with -1 for one that is not there.
    private static string Places(List<Found> files)
    {
        long at = 0;
        var places = new List<long[]>();
        foreach (var file in files)
        {
            places.Add([file.Number, at, file.Bytes?.Length ?? -1]);
            at += Room(file);
        }

        return JsonSerializer.Serialize(places);
    }

    private sealed record Found(long Number, byte[]? Bytes);
}
