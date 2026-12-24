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
internal sealed class ConsoleProcess : IConsole
{
    private const uint ExtendedStartupInfoPresent = 0x00080000; // EXTENDED_STARTUPINFO_PRESENT
    private const int UseStdHandles = 0x00000100; // STARTF_USESTDHANDLES
    private const uint Infinite = 0xFFFFFFFF;
    private const uint EndWait = 2000; // milliseconds
    private static readonly nint PseudoConsoleAttribute = 0x00020016; // PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE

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
        Check(CreatePipe(out var itsInput, out var input, 0, 0));
        Check(CreatePipe(out var output, out var itsOutput, 0, 0));

        // The console keeps copies of its own ends, so these can go.
        using (itsInput)
        using (itsOutput)
        {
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

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Size(int columns, int rows)
    {
        private readonly short _columns = (short)columns;
        private readonly short _rows = (short)rows;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public string? Reserved;
        public string? Desktop;
        public string? Title;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int CountX;
        public int CountY;
        public int FillAttribute;
        public int Flags;
        public short ShowWindow;
        public short Reserved2;
        public nint Reserved3;
        public nint StandardInput;
        public nint StandardOutput;
        public nint StandardError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfoEx
    {
        public StartupInfo Startup;
        public nint AttributeList;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public nint Process;
        public nint Thread;
        public int ProcessId;
        public int ThreadId;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, nint attributes, int size);

    [DllImport("kernel32.dll")]
    private static extern int CreatePseudoConsole(
        Size size, SafeFileHandle input, SafeFileHandle output, uint flags, out nint console);

    [DllImport("kernel32.dll")]
    private static extern int ResizePseudoConsole(nint console, Size size);

    [DllImport("kernel32.dll")]
    private static extern void ClosePseudoConsole(nint console);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool InitializeProcThreadAttributeList(nint list, int count, int flags, ref nint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateProcThreadAttribute(
        nint list, uint flags, nint attribute, nint value, nint size, nint previous, nint returned);

    [DllImport("kernel32.dll")]
    private static extern void DeleteProcThreadAttributeList(nint list);

    [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcess(
        string? application,
        StringBuilder commandLine,
        nint processAttributes,
        nint threadAttributes,
        bool inheritHandles,
        uint flags,
        nint environment,
        string folder,
        ref StartupInfoEx startup,
        out ProcessInformation information);

    [DllImport("kernel32.dll")]
    private static extern bool SetConsoleCtrlHandler(nint handler, bool add);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);

    [DllImport("kernel32.dll")]
    private static extern bool GetExitCodeProcess(SafeWaitHandle process, out uint code);

    [DllImport("kernel32.dll")]
    private static extern bool TerminateProcess(SafeWaitHandle process, uint code);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);
}
