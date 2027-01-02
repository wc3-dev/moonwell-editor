using System.Globalization;
using System.Runtime.InteropServices;
using System.Security;

namespace MoonwellEditor.Core;

/// <summary>
/// The file that every fault of the program is written to, with where in the code it happened: those of the core, the window and the
/// page. What the user is told of anyway, such as a refused edit, is no fault and not in it. It can be used on any thread, and by two
/// programs at once, and never throws.
/// <para>
/// A fault can come with every frame, so one that comes again is written the 10th time, the 100th and so on, and there is an end to how
/// much one run writes. The file is started anew when it is long, and the one before it kept.
/// </para>
/// </summary>
/// <param name="folder">The folder to keep it in, which is made with the first fault.</param>
/// <param name="program">The program and its versions, which each run says once.</param>
public sealed class ErrorLog(string folder, string program)
{
    /// <summary>The name of the file.</summary>
    public const string FileName = "errors.log";

    /// <summary>The name that the file before it has.</summary>
    public const string OldName = "errors.old.log";

    /// <summary>How long the file can be before another one is started, in bytes.</summary>
    internal const long LongestFile = 1_000_000;

    /// <summary>How many letters of one fault are written.</summary>
    internal const int LongestText = 16_000;

    /// <summary>How many faults one run writes.</summary>
    internal const int MostInRun = 500;

    /// <summary>How often it tries to write a fault: another program, or a second editor, can have the file for a moment.</summary>
    internal const int Tries = 5;

    private const int BetweenTries = 20;

    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private readonly Lock _lock = new();
    private readonly Dictionary<(string Where, string Text), int> _times = [];
    private int _written;

    /// <summary>The folder it is in, which need not be there yet.</summary>
    public string Folder { get; } = folder;

    /// <summary>Waits after a try that failed. A test does it without a clock.</summary>
    internal Action Wait { get; init; } = () => Thread.Sleep(BetweenTries);

    /// <summary>
    /// The folder of the user's own log, beside what else the program keeps for itself. A program that is only tried out, with settings of
    /// its own by <c>MOONWELL_EDITOR_HOME</c>, has its log with those.
    /// </summary>
    public static string UsersFolder() => UsersFolder(Environment.GetEnvironmentVariable);

    /// <inheritdoc cref="UsersFolder()"/>
    /// <param name="environment">Reads an environment variable; null when it is not set.</param>
    internal static string UsersFolder(Func<string, string?> environment) => environment("MOONWELL_EDITOR_HOME") is { } home && !string.IsNullOrWhiteSpace(home)
        ? Path.Combine(home, "log")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoonwellEditor", "log");

    /// <summary>Writes a fault down.</summary>
    /// <param name="where">What the program was doing, such as <c>message map.save</c>.</param>
    /// <param name="fault">What was thrown.</param>
    public void Write(string where, Exception fault) => Write(where, fault.ToString());

    /// <summary>Writes a fault down that is no exception of .NET, such as one of the page.</summary>
    /// <param name="where">What the program was doing.</param>
    /// <param name="text">What went wrong, and where in the code.</param>
    public void Write(string where, string text)
    {
        text = Plain(text);
        lock (_lock)
        {
            if (_written >= MostInRun)
            {
                return;
            }

            var times = _times[(where, text)] = _times.GetValueOrDefault((where, text)) + 1;
            if (!IsTold(times))
            {
                return;
            }

            _written++;
            var now = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
            var again = times == 1 ? "" : $" ({times} times by now)";
            var start = _written == 1 ? $"==== {program}, {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}\n\n" : "";
            var end = _written == MostInRun ? "No more is written until the editor is started again.\n\n" : "";
            Append($"{start}{now}  {where}{again}\n{text}\n\n{end}");
        }
    }

    // 1, 10, 100 and so on.
    private static bool IsTold(int times)
    {
        while (times % 10 == 0)
        {
            times /= 10;
        }

        return times == 1;
    }

    // The user can send the file to anybody, so it does not have their name from the path of their own folder.
    private static string Plain(string text)
    {
        text = text.Trim().ReplaceLineEndings("\n");
        if (Home.Length > 0)
        {
            text = text.Replace(Home, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase)
                .Replace(Home.Replace('\\', '/'), "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        }

        return text.Length > LongestText ? text[..LongestText] + "\n..." : text;
    }

    private void Append(string text)
    {
        for (var tries = 1; tries <= Tries; tries++)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder, FileName);
                if (new FileInfo(path) is { Exists: true, Length: > LongestFile })
                {
                    File.Move(path, Path.Combine(Folder, OldName), true);
                }

                using var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
                using var writer = new StreamWriter(file);
                writer.Write(text.ReplaceLineEndings());
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException
                or ArgumentException or NotSupportedException)
            {
                // There is nowhere left to tell of it.
                Wait();
            }
        }
    }
}
