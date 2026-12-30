using System.ComponentModel;
using System.Diagnostics;

namespace MoonwellEditor.Play;

/// <summary>Warcraft III on this computer.</summary>
public interface IWarcraft
{
    /// <summary>Whether one is open, whoever started it.</summary>
    bool Open { get; }

    /// <summary>Starts one.</summary>
    /// <param name="program">The game's program.</param>
    /// <param name="arguments">What it is started with.</param>
    /// <param name="ended">Hears its exit code once it has ended, on any thread.</param>
    /// <exception cref="Win32Exception">It cannot start.</exception>
    IGame Start(string program, string arguments, Action<int> ended);
}

/// <summary>A game that the editor started.</summary>
public interface IGame
{
    /// <summary>Ends the game at once, and returns when it has ended.</summary>
    void End();
}

/// <summary>The computer's own Warcraft III. A game goes on when the editor closes.</summary>
public sealed class Warcraft : IWarcraft
{
    /// <inheritdoc/>
    public bool Open
    {
        get
        {
            var all = Process.GetProcessesByName("Warcraft III");
            foreach (var each in all)
            {
                each.Dispose();
            }

            return all.Length > 0;
        }
    }

    /// <inheritdoc/>
    public IGame Start(string program, string arguments, Action<int> ended)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo(program, arguments)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(program)!,
            },
            EnableRaisingEvents = true,
        };
        process.Exited += (_, _) =>
        {
            ended(process.ExitCode);
            process.Dispose();
        };
        try
        {
            process.Start();
        }
        catch
        {
            process.Dispose();
            throw;
        }

        return new Game(process);
    }

    private sealed class Game(Process process) : IGame
    {
        // The browsers that it started go with it.
        public void End()
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
            {
                // It has ended already, or one of the browsers has.
            }

            try
            {
                process.WaitForExit(TimeSpan.FromSeconds(10));
            }
            catch (InvalidOperationException)
            {
                // It has ended, and nothing is held of it any more.
            }
        }
    }
}
