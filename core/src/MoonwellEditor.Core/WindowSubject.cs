using System.ComponentModel;
using MoonwellEditor.Bridge;
using MoonwellEditor.Settings;

namespace MoonwellEditor.Core;

/// <summary>
/// The window the page shows in, whose title bar the page draws, and the program it is of. In a browser there is no window: its
/// state is null, and the page asks nothing of it.
/// </summary>
public sealed class WindowSubject : Subject
{
    private readonly IWindow? _window;
    private readonly About _about;
    private readonly ErrorLog? _log;
    private readonly Action<string> _open;
    private readonly Event<WindowState> _changed = new("changed");
    private readonly Event<NoArgs> _closing = new("closing");

    /// <summary>Makes the subject of a window.</summary>
    /// <param name="window">The window; null where there is none.</param>
    /// <param name="about">The program.</param>
    /// <param name="log">Where the page's faults are written down; null for nowhere.</param>
    /// <param name="open">Opens a folder in the program the computer has for it.</param>
    public WindowSubject(IWindow? window, About about, ErrorLog? log, Action<string> open)
        : base("window")
    {
        _window = window;
        _about = about;
        _log = log;
        _open = open;
        if (window != null)
        {
            window.Changed += () => _changed.Send(new WindowState(window.Maximized));
            window.Closing += () => _closing.Send(new NoArgs());
        }
    }

    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of("about", () => _about),
        Command.OfNullable("state", () => _window == null ? null : new WindowState(_window.Maximized)),
        Command.Do("painted", () => _window?.ShowPage()),
        Command.Do("minimize", () => _window?.Minimize()),
        Command.Do("maximize", () => _window?.ToggleMaximized()),
        Command.Do<ScaleArgs>("scale", SetScale),
        Command.Do<WindowColors>("colors", SetColors),
        Command.Do("close", () => _window?.Close()),
        Command.Of("hold", () => _window?.Hold() ?? true),
        Command.Do("closeNow", () => _window?.CloseNow()),
        Command.Tell<PageFault>("fault", fault => _log?.Write($"page, {fault.Where}", fault.Text)),
        Command.Do("showLog", ShowLog),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_changed, _closing];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(WindowError)];

    private void SetScale(ScaleArgs args)
    {
        if (!SettingsRules.Scales.Contains(args.Percent))
        {
            throw new ArgumentException($"The page cannot be shown at {args.Percent}%.");
        }

        _window?.SetScale(args.Percent);
    }

    // The folder, as the user is to send the file, and there can be two. It is empty while nothing went wrong.
    private void ShowLog()
    {
        if (_log == null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_log.Folder);
            _open(_log.Folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            throw new RefusedException(WindowError.NoLog, exception.Message, exception);
        }
    }

    private void SetColors(WindowColors colors)
    {
        if (!SettingsRules.IsColor(colors.Gutter) || !SettingsRules.IsColor(colors.Border))
        {
            throw new ArgumentException($"A colour of the window is #rrggbb, not {colors.Gutter} or {colors.Border}.");
        }

        _window?.SetColors(colors);
    }
}

/// <summary>Why a message about the window is refused.</summary>
public enum WindowError
{
    /// <summary>The folder of the log cannot be opened; the message says why.</summary>
    NoLog,
}

/// <summary>What <c>window.fault</c> takes: something that went wrong in the page's own code, for the log.</summary>
/// <param name="Where">What the page was doing, or how it came out.</param>
/// <param name="Text">What went wrong, and where in the code.</param>
public sealed record PageFault(string Where, string Text);

/// <summary>What <c>window.scale</c> takes.</summary>
/// <param name="Percent">The size of the whole page, one of <see cref="SettingsRules.Scales"/>.</param>
public sealed record ScaleArgs(int Percent);

/// <summary>How the window is.</summary>
/// <param name="Maximized">Whether it is maximized.</param>
public sealed record WindowState(bool Maximized);

/// <summary>The program's version and the versions of what it runs on.</summary>
/// <param name="Version">The program's.</param>
/// <param name="DotNet">Of .NET.</param>
/// <param name="Browser">Of the WebView2 that shows the page; null when it is not known.</param>
/// <param name="HasLog">Whether faults are written down, in a folder that <c>window.showLog</c> opens.</param>
public sealed record About(string Version, string DotNet, string? Browser, bool HasLog);
