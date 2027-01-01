using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;

namespace MoonwellEditor.Terminal.Tests;

/// <summary>A console in which the test is the shell.</summary>
internal sealed class FakeConsole : IConsole
{
    private readonly AnonymousPipeServerStream _prints = new(PipeDirection.Out);
    private readonly TaskCompletionSource<int> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentQueue<string> _heard = new();

    public FakeConsole(string commandLine, string folder, int columns, int rows)
    {
        Started = (commandLine, folder, columns, rows);
        Input = new Typed(_heard, Reads);
        Output = new AnonymousPipeClientStream(PipeDirection.In, _prints.ClientSafePipeHandle);
    }

    public (string CommandLine, string Folder, int Columns, int Rows) Started { get; }

    /// <summary>Whether the shell reads what is typed. One that is busy lets a long text wait.</summary>
    public ManualResetEventSlim Reads { get; } = new(true);

    public Stream Input { get; }

    public Stream Output { get; }

    /// <summary>What was typed and the sizes it was given, in order.</summary>
    public IReadOnlyList<string> Heard => [.. _heard];

    public bool Ended => _ended.Task.IsCompleted;

    /// <summary>Whether something the shell started stays in the console once the shell has ended.</summary>
    public bool StaysOpen { get; set; }

    public bool Disposed { get; private set; }

    public void Print(params byte[] bytes)
    {
        _prints.Write(bytes);
        _prints.Flush();
    }

    public void Print(string text) => Print(Encoding.UTF8.GetBytes(text));

    /// <summary>Ends the shell from within, as <c>exit</c> does.</summary>
    public void Exit(int code) => _ended.TrySetResult(code);

    public void Resize(int columns, int rows) => _heard.Enqueue($"{columns} x {rows}");

    public int WaitForExit()
    {
        var code = _ended.Task.Result;
        if (!StaysOpen)
        {
            _prints.Dispose();
        }

        return code;
    }

    public void End() => Exit(1);

    public void Dispose()
    {
        Disposed = true;
        Input.Dispose();
        Output.Dispose();
    }

    private sealed class Typed(ConcurrentQueue<string> heard, ManualResetEventSlim reads) : MemoryStream
    {
        public override void Write(ReadOnlySpan<byte> bytes)
        {
            reads.Wait(TimeSpan.FromSeconds(20));
            heard.Enqueue(Encoding.UTF8.GetString(bytes));
        }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
    }
}
