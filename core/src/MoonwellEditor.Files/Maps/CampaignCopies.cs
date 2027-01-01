using System.Diagnostics;
using System.Globalization;

namespace MoonwellEditor.Files;

/// <summary>
/// The folders of the copies that maps in campaigns are edited in: one for each map that is opened, below one of the program that runs.
/// Those of a program that runs no longer are cleared when the next map is opened.
/// </summary>
internal static class CampaignCopies
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "MoonwellEditor", "campaign-maps");
    private static int _last;

    /// <summary>A new, empty folder.</summary>
    public static string NewFolder()
    {
        Clear();
        var folder = Path.Combine(Root, Own, Interlocked.Increment(ref _last).ToString(CultureInfo.InvariantCulture));
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        return Directory.CreateDirectory(folder).FullName;
    }

    private static string Own => Environment.ProcessId.ToString(CultureInfo.InvariantCulture);

    private static void Clear()
    {
        if (!Directory.Exists(Root))
        {
            return;
        }

        var running = Process.GetProcesses().Select(process => process.Id.ToString(CultureInfo.InvariantCulture)).ToHashSet();
        foreach (var folder in Directory.GetDirectories(Root).Where(folder => !running.Contains(Path.GetFileName(folder))))
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The next time, then.
            }
        }
    }
}
