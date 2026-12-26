using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Web.WebView2.Core;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.App;

/// <summary>
/// Gives the page files of the core's in memory that both share, many at a time. A web request for each took ten times as long
/// for the thousand megabytes a map in Definitive Edition has (measured 2026-12-26). Its members are for the window's thread.
/// </summary>
internal sealed class SharedFiles(CoreWebView2 core, CoreWebView2Environment environment, Func<string, Task<PageFile?>> find)
{
    // How much goes over at once. Less keeps the page waiting for the first, more keeps it busy for too long with them all.
    private const long Most = 24 << 20;

    // Where one file ends and the next begins: the page reads numbers of four bytes from some.
    private const int Even = 16;

    private readonly Channel<Found> _found = Channel.CreateUnbounded<Found>(new UnboundedChannelOptions { SingleReader = true });
    private bool _gives;

    /// <summary>
    /// Finds files, and gives each to the page as soon as it is there.
    /// </summary>
    /// <param name="message">What the page asked for: <c>{"files":[[7,"/assets/file?path=..."]]}</c>, each with a number.</param>
    public void Ask(string message)
    {
        foreach (var file in JsonSerializer.Deserialize<JsonElement>(message).GetProperty("files").EnumerateArray())
        {
            Find(file[0].GetInt64(), file[1].GetString()!);
        }

        Give();
    }

    private async void Find(long number, string address)
    {
        byte[]? bytes;
        try
        {
            bytes = (await find(address).ConfigureAwait(false))?.Bytes;
        }
        catch (Exception)
        {
            // One that cannot be read is as good as none.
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
        try
        {
            while (await _found.Reader.WaitToReadAsync())
            {
                var files = new List<Found>();
                long size = 0;
                while (size < Most && _found.Reader.TryRead(out var next))
                {
                    files.Add(next);
                    size += Room(next);
                }

                using var shared = environment.CreateSharedBuffer((ulong)Math.Max(size, Even));
                var memory = shared.Buffer;
                await Task.Run(() => Copy(files, memory));
                core.PostSharedBufferToScript(shared, CoreWebView2SharedBufferAccess.ReadOnly, Places(files));
            }
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            // The browser ended, and its files with it: the next page has another, and asks anew.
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
