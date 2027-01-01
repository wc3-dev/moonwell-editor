using System.Text;

namespace MoonwellEditor.Terminal;

/// <summary>
/// The shells that run, by id. Each is read on a thread of its own, and written to on another than the caller's, so one that prints a lot
/// or gets a long text holds up nothing else.
/// </summary>
/// <param name="printed">Takes what a shell prints, on another thread, in order.</param>
/// <param name="exited">Takes the end of a shell, on another thread, after all it printed.</param>
internal sealed class RunningShells(Action<TerminalOutput> printed, Action<TerminalExit> exited) : IDisposable
{
    // How long what a shell printed last may take to be read once it has ended. It never ends when something the shell started
    // stays in the console.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private readonly Dictionary<int, (IConsole Console, Task Done)> _running = [];
    private int _lastId;
    private bool _disposed;

    /// <summary>Starts a shell.</summary>
    /// <param name="start">Starts it in its console.</param>
    /// <returns>Its id.</returns>
    /// <exception cref="ObjectDisposedException">The editor is closing.</exception>
    public int Start(Func<IConsole> start)
    {
        int id;
        IConsole console;
        lock (_running)
        {
            // One that started after the others were ended would outlive the editor.
            ObjectDisposedException.ThrowIf(_disposed, this);
            console = start();
            id = ++_lastId;
            _running.Add(id, (console, Task.CompletedTask));
        }

        var reader = new Thread(() => Read(id, console)) { IsBackground = true, Name = $"Terminal {id} output" };
        reader.Start();
        new Thread(() => Follow(id, console, reader)) { IsBackground = true, Name = $"Terminal {id}" }.Start();
        return id;
    }

    /// <summary>Passes on what was typed. A shell that has ended takes nothing.</summary>
    public void Write(int id, string text) => Then(id, console =>
    {
        try
        {
            console.Input.Write(Encoding.UTF8.GetBytes(text));
            console.Input.Flush();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // It ended while this was on its way.
        }
    });

    /// <summary>Tells a shell its new size, after all that was typed before.</summary>
    public void Resize(int id, int columns, int rows) => Then(id, console => console.Resize(columns, rows));

    /// <summary>Starts to end a shell and what runs in it, without waiting for that.</summary>
    public void Close(int id)
    {
        lock (_running)
        {
            if (_running.TryGetValue(id, out var shell))
            {
                Task.Run(shell.Console.End);
            }
        }
    }

    /// <summary>Ends every shell, and returns once they have ended.</summary>
    public void CloseAll()
    {
        List<IConsole> all;
        lock (_running)
        {
            all = [.. _running.Values.Select(shell => shell.Console)];
        }

        Parallel.ForEach(all, console => console.End());
    }

    /// <summary>Ends every shell, and lets none start any more.</summary>
    public void Dispose()
    {
        lock (_running)
        {
            _disposed = true;
        }

        CloseAll();
    }

    // Does something with a shell after all that came before it, without waiting for that.
    private void Then(int id, Action<IConsole> act)
    {
        lock (_running)
        {
            if (_running.TryGetValue(id, out var shell))
            {
                _running[id] = shell with { Done = shell.Done.ContinueWith(_ => act(shell.Console), TaskScheduler.Default) };
            }
        }
    }

    private void Read(int id, IConsole console)
    {
        var bytes = new byte[16 * 1024];
        var chars = new char[bytes.Length + 1];

        // A character can be cut in two by the end of a read: the decoder keeps its first half for the next one.
        var decoder = Encoding.UTF8.GetDecoder();
        try
        {
            int read;
            while ((read = console.Output.Read(bytes)) > 0)
            {
                var count = decoder.GetChars(bytes, 0, read, chars, 0);
                if (count > 0)
                {
                    printed(new TerminalOutput(id, new string(chars, 0, count)));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // The pipe closes with the console.
        }
    }

    private void Follow(int id, IConsole console, Thread reader)
    {
        var code = console.WaitForExit();
        reader.Join(Patience);
        lock (_running)
        {
            _running.Remove(id);
        }

        console.Dispose();
        exited(new TerminalExit(id, code));
    }
}
