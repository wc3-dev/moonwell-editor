namespace MoonwellEditor.Terminal;

/// <summary>Starts a program in a console of its own.</summary>
/// <param name="commandLine">The program and its arguments.</param>
/// <param name="folder">The folder it starts in.</param>
/// <param name="columns">The console's width in characters.</param>
/// <param name="rows">Its height in lines.</param>
/// <exception cref="System.ComponentModel.Win32Exception">It cannot start.</exception>
public delegate IConsole StartConsole(string commandLine, string folder, int columns, int rows);

/// <summary>
/// A program that runs in a console. What it prints and reads is a terminal's text, with its colour codes, in UTF-8.
/// </summary>
public interface IConsole : IDisposable
{
    /// <summary>What the program reads.</summary>
    Stream Input { get; }

    /// <summary>What the program prints.</summary>
    Stream Output { get; }

    /// <summary>Tells the console its new size. It may be called on any thread, also when the console is closed.</summary>
    void Resize(int columns, int rows);

    /// <summary>
    /// Waits for the program to end, then closes the console. That ends <see cref="Output"/>, unless something the program started
    /// stays in the console.
    /// </summary>
    /// <returns>The program's exit code.</returns>
    int WaitForExit();

    /// <summary>Ends the program and what runs in it, and returns once it has ended. It may be called on any thread.</summary>
    void End();
}
