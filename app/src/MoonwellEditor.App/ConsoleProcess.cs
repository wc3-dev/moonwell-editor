using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using MoonwellEditor.Terminal;

namespace MoonwellEditor.App;

/// <summary>
/// A program that runs in a pseudo console of Windows (ConPTY), as a terminal's shell does: to the program it is a real console,
/// and what it prints and reads goes through two pipes.
/// </summary>
internal sealed partial class ConsoleProcess : IConsole
{
    private const uint EndWait = 2000; // milliseconds

    private readonly Lock _lock = new();
    private readonly SafeWaitHandle _process;
    private nint _console;

    private ConsoleProcess(nint console, SafeWaitHandle process, SafeFileHandle input, SafeFileHandle output)
    {
        _console = console;
        _process = process;
        Input = new FileStream(input, FileAccess.Write, 1);
        Output = new FileStream(output, FileAccess.Read, 1);
    }

    /// <inheritdoc/>
    public Stream Input { get; }

    /// <inheritdoc/>
    public Stream Output { get; }

    /// <summary>Starts a program in a new pseudo console (see <see cref="StartConsole"/>).</summary>
    public static IConsole Start(string commandLine, string folder, int columns, int rows)
    {
        SafeFileHandle? itsInput = null, input = null, itsOutput = null, output = null;
        try
        {
            Check(CreatePipe(out itsInput, out input, 0, 0));
            Check(CreatePipe(out output, out itsOutput, 0, 0));
            var problem = CreatePseudoConsole(new Size(columns, rows), itsInput, itsOutput, 0, out var console);
            if (problem != 0)
            {
                throw new Win32Exception(problem);
            }

            try
            {
                return new ConsoleProcess(console, StartIn(console, commandLine, folder), input, output);
            }
            catch
            {
                ClosePseudoConsole(console);
                throw;
            }
        }
        catch
        {
            input?.Dispose();
            output?.Dispose();
            throw;
        }
        finally
        {
            // The console keeps copies of its own ends, so these can go.
            itsInput?.Dispose();
            itsOutput?.Dispose();
        }
    }

    /// <inheritdoc/>
    public void Resize(int columns, int rows)
    {
        // Not one that is just being closed: Windows does not look whether it is still there.
        lock (_lock)
        {
            if (_console != 0)
            {
                ResizePseudoConsole(_console, new Size(columns, rows));
            }
        }
    }

    /// <inheritdoc/>
    public int WaitForExit()
    {
        WaitForSingleObject(_process, Infinite);
        GetExitCodeProcess(_process, out var code);
        CloseConsole();
        return (int)code;
    }

    /// <summary>
    /// Ends the program and what runs in its console. Windows tells all of them that the console closes, but one that has only
    /// just started can miss that. The program itself is ended by force then; one it had started less than about 50 ms before
    /// runs on until it is done, as Windows does not say who is in a console.
    /// </summary>
    public void End()
    {
        CloseConsole();
        try
        {
            if (WaitForSingleObject(_process, EndWait) != 0)
            {
                TerminateProcess(_process, 1);
            }
        }
        catch (ObjectDisposedException)
        {
            // It has ended, and is cleared up.
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        CloseConsole();
        Input.Dispose();
        Output.Dispose();
        _process.Dispose();
    }

    private void CloseConsole()
    {
        nint console;
        lock (_lock)
        {
            (console, _console) = (_console, 0);
        }

        // It waits until what is left to print is read, so not within the lock.
        if (console != 0)
        {
            ClosePseudoConsole(console);
        }
    }

    private static SafeWaitHandle StartIn(nint console, string commandLine, string folder)
    {
        // The first call only says how much room the list needs.
        nint size = 0;
        InitializeProcThreadAttributeList(0, 1, 0, ref size);
        var list = Marshal.AllocHGlobal(size);
        try
        {
            Check(InitializeProcThreadAttributeList(list, 1, 0, ref size));
            try
            {
                Check(UpdateProcThreadAttribute(list, 0, PseudoConsoleAttribute, console, nint.Size, 0, 0));
                var startup = new StartupInfoEx { AttributeList = list };
                startup.Startup.Size = Marshal.SizeOf<StartupInfoEx>();

                // Without this a program started by one whose own output goes elsewhere would print there, not in the console.
                startup.Startup.Flags = UseStdHandles;

                // Nor would Ctrl C stop anything in it where this program was started to ignore that, as it is inherited.
                SetConsoleCtrlHandler(0, false);
                var command = new StringBuilder(commandLine);
                Check(CreateProcess(
                    null, command, 0, 0, false, ExtendedStartupInfoPresent, 0, folder, ref startup, out var made));
                CloseHandle(made.Thread);
                return new SafeWaitHandle(made.Process, true);
            }
            finally
            {
                DeleteProcThreadAttributeList(list);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(list);
        }
    }

    private static void Check(bool succeeded)
    {
        if (!succeeded)
        {
            throw new Win32Exception();
        }
    }
}
