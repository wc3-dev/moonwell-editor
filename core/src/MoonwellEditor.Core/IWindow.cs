using MoonwellEditor.Settings;

namespace MoonwellEditor.Core;

/// <summary>The window the page shows in, which has no title bar of its own. Any thread may use it.</summary>
public interface IWindow
{
    /// <summary>Raised when it was maximized, or is not any more.</summary>
    event Action? Changed;

    /// <summary>
    /// Raised when the user wants to close it. The page says at once that it has heard, with <see cref="Hold"/>, and then
    /// whether it closes, with <see cref="CloseNow"/>. A page that says nothing cannot be asked, and the window decides itself.
    /// </summary>
    event Action? Closing;

    /// <summary>Whether it is maximized.</summary>
    bool Maximized { get; }

    /// <summary>Shows the page, which has painted by now. Until then the window shows nothing but its colour.</summary>
    void ShowPage();

    /// <summary>Minimizes it.</summary>
    void Minimize();

    /// <summary>Maximizes it, or restores it when it is.</summary>
    void ToggleMaximized();

    /// <summary>What a click on a window's close button does.</summary>
    void Close();

    /// <summary>Shows the page in another size, in percent.</summary>
    void SetScale(int percent);

    /// <summary>Takes the colours of the page's theme.</summary>
    void SetColors(WindowColors colors);

    /// <summary>
    /// Waits for the page to say whether it closes, however long the user takes to answer it. False when the page took too long, and
    /// the window has decided itself.
    /// </summary>
    bool Hold();

    /// <summary>Closes it, once the core has done all it was asked. Not when the window has decided itself.</summary>
    void CloseNow();
}
