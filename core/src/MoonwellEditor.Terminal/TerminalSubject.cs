using System.ComponentModel;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Terminal;

/// <summary>
/// The shells of the terminal (mdlsvensson, 2026-11-01). Their messages have a line of their own: what is typed must not wait
/// for a slow save.
/// </summary>
public sealed class TerminalSubject : Subject, IDisposable
{
    private readonly StartConsole? _console;
    private readonly Func<IReadOnlyList<Shell>> _found;
    private readonly Func<string> _folder;
    private readonly RunningShells _running;
    private readonly Event<TerminalOutput> _output = new("output");
    private readonly Event<TerminalExit> _exit = new("exit");

    /// <summary>Makes the subject. Its shells end when it is disposed.</summary>
    /// <param name="console">Starts a shell in a console; null for a program that has none, and so no shells.</param>
    /// <param name="map">The open map, in whose folder a new shell starts; null with none open.</param>
    public TerminalSubject(StartConsole? console, Func<IMapStore?> map)
        : this(console, console == null ? () => [] : Shells.Found, () => FolderOf(map()))
    {
    }

    /// <summary>Makes the subject for any computer.</summary>
    /// <param name="console">Starts a shell in a console.</param>
    /// <param name="found">The shells there are.</param>
    /// <param name="folder">The folder a new shell starts in.</param>
    internal TerminalSubject(StartConsole? console, Func<IReadOnlyList<Shell>> found, Func<string> folder)
        : base("terminal")
    {
        _console = console;
        _found = found;
        _folder = folder;
        _running = new RunningShells(_output.Send, _exit.Send);
    }

    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of("shells", Names),
        Command.Of<StartShellArgs, TerminalStarted>("start", Start),
        Command.Tell<TypedArgs>("write", args => _running.Write(args.Id, args.Text)),
        Command.Tell<TerminalSizeArgs>("resize", args => _running.Resize(args.Id, args.Columns, args.Rows)),
        Command.Tell<CloseShellArgs>("close", args => _running.Close(args.Id)),
        Command.Do("closeAll", _running.CloseAll),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_output, _exit];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(TerminalError)];

    /// <summary>Ends every shell, so that none outlives the editor.</summary>
    public void Dispose() => _running.Dispose();

    /// <summary>The folder a shell starts in: the map's own, or the one its archive is in; else the user's home.</summary>
    /// <param name="map">The map's folder or archive; null with no map open.</param>
    /// <param name="archive">Whether it is an archive.</param>
    /// <param name="exists">Whether a folder is there.</param>
    /// <param name="home">The user's home.</param>
    internal static string FolderOf(string? map, bool archive, Func<string, bool> exists, string home)
    {
        var folder = archive ? Path.GetDirectoryName(map) : map;
        return folder != null && exists(folder) ? folder : home;
    }

    private static string FolderOf(IMapStore? map) => FolderOf(
        map?.Path, map?.IsArchive ?? false, Directory.Exists, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    private IReadOnlyList<TerminalShell> Names() => [.. _found().Select(shell => new TerminalShell(shell.Id, shell.Name))];

    private TerminalStarted Start(StartShellArgs args)
    {
        if (_console == null)
        {
            throw new RefusedException(TerminalError.NoShell, Texts.Get("terminal.onlyInWindow"));
        }

        var shells = _found();
        var shell = shells.FirstOrDefault(each => each.Id == args.Shell) ?? shells.FirstOrDefault()
            ?? throw new RefusedException(TerminalError.NoShell, Texts.Get("terminal.noShell"));
        try
        {
            var id = _running.Start(() => _console(shell.CommandLine, _folder(), args.Columns, args.Rows));
            return new TerminalStarted(id, shell.Id, shell.Name, Environment.OSVersion.Version.Build);
        }
        catch (Win32Exception exception)
        {
            throw new RefusedException(TerminalError.ShellFailed, exception.Message, exception);
        }
    }
}

/// <summary>Why no shell started.</summary>
public enum TerminalError
{
    /// <summary>There is none.</summary>
    NoShell,

    /// <summary>Windows could not start it.</summary>
    ShellFailed,
}

/// <summary>A shell a terminal can run.</summary>
/// <param name="Id">What the settings remember it by (<c>pwsh</c>).</param>
/// <param name="Name">Its name to show.</param>
public sealed record TerminalShell(string Id, string Name);

/// <summary>What <c>terminal.start</c> takes.</summary>
/// <param name="Shell">The shell, by its id. The first one found runs in place of one that is not there.</param>
/// <param name="Columns">The terminal's width in characters.</param>
/// <param name="Rows">Its height in lines.</param>
public sealed record StartShellArgs(string Shell, int Columns, int Rows);

/// <summary>A shell that has started.</summary>
/// <param name="Id">What the other messages name it by. No other shell ever has it.</param>
/// <param name="Shell">Which shell it is, by its id.</param>
/// <param name="Name">Its name to show.</param>
/// <param name="WindowsBuild">The build of Windows, whose console does not do the same in every one.</param>
public sealed record TerminalStarted(int Id, string Shell, string Name, int WindowsBuild);

/// <summary>What <c>terminal.write</c> takes.</summary>
/// <param name="Id">The shell that runs.</param>
/// <param name="Text">What was typed.</param>
public sealed record TypedArgs(int Id, string Text);

/// <summary>What <c>terminal.resize</c> takes.</summary>
/// <param name="Id">The shell that runs.</param>
/// <param name="Columns">Its new width in characters.</param>
/// <param name="Rows">Its new height in lines.</param>
public sealed record TerminalSizeArgs(int Id, int Columns, int Rows);

/// <summary>What <c>terminal.close</c> takes.</summary>
/// <param name="Id">The shell that runs.</param>
public sealed record CloseShellArgs(int Id);

/// <summary>What a shell printed. It can come before the answer that the shell has started.</summary>
/// <param name="Id">The shell.</param>
/// <param name="Text">The text, with its colour codes.</param>
public sealed record TerminalOutput(int Id, string Text);

/// <summary>A shell that has ended, after all it printed. It can come before the answer that the shell has started.</summary>
/// <param name="Id">The shell.</param>
/// <param name="Code">Its exit code.</param>
public sealed record TerminalExit(int Id, int Code);
