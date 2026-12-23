using System.Globalization;
using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>
/// The backups of a map: folders named by the save's local time, then <c>-2</c>, <c>-3</c> ... for more saves in that
/// second, in <c>&lt;map&gt;.backup</c> beside the map (a folder or an archive file).
/// </summary>
internal static partial class Backups
{
    private const string TimeFormat = "yyyy-MM-dd HH-mm-ss";

    /// <summary>
    /// Makes a new backup folder and fills it with <paramref name="fill"/>; returns its path. A backup that cannot be made
    /// stops the save before anything is written.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it could not be made.</exception>
    public static string Make(string map, Action<string> fill)
    {
        var root = Path.TrimEndingDirectorySeparator(map) + ".backup";
        string? folder = null;
        try
        {
            Directory.CreateDirectory(root);
            var time = DateTime.Now.ToString(TimeFormat, CultureInfo.InvariantCulture);
            var taken = In(root).Where(backup => backup.Time == time).Select(backup => backup.Number);
            var number = taken.DefaultIfEmpty(0).Max() + 1;
            folder = Path.Combine(root, number == 1 ? time : $"{time}-{number}");
            Directory.CreateDirectory(folder);
            fill(folder);
            return folder;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (folder != null)
            {
                Delete(folder);
            }

            throw new RefusedException(
                MapError.MapFile, Texts.Get("save.backupFailed", ("folder", root), ("error", e.Message)), e);
        }
    }

    /// <summary>
    /// Deletes the backups older than the newest <paramref name="kept"/>, beside <paramref name="made"/>, the one just
    /// made. That one is always kept and counted, even when others are named later (the clock was set back since they were
    /// made). Only folders named as a backup are counted or deleted; one that cannot be deleted now is left for a later
    /// save.
    /// </summary>
    public static void Prune(string made, int kept)
    {
        var old = In(Path.GetDirectoryName(made)!)
            .Where(backup => !string.Equals(backup.Path, made, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(backup => backup.Time, StringComparer.Ordinal)
            .ThenByDescending(backup => backup.Number)
            .Skip(kept - 1);
        foreach (var backup in old)
        {
            Delete(backup.Path);
        }
    }

    /// <summary>Deletes a backup when it can; one that is in use is left.</summary>
    public static void Delete(string folder)
    {
        try
        {
            Directory.Delete(folder, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    // Each backup's path, its time as named, and its number in that second (1 for the name without a suffix).
    private static List<(string Path, string Time, int Number)> In(string root)
    {
        var backups = new List<(string Path, string Time, int Number)>();
        foreach (var path in Directory.GetDirectories(root))
        {
            var match = Named().Match(Path.GetFileName(path));
            if (match.Success)
            {
                var suffix = match.Groups[2];
                var number = suffix.Success ? int.Parse(suffix.Value, CultureInfo.InvariantCulture) : 1;
                backups.Add((path, match.Groups[1].Value, number));
            }
        }

        return backups;
    }

    [GeneratedRegex(@"^(\d{4}-\d{2}-\d{2} \d{2}-\d{2}-\d{2})(?:-(\d{1,9}))?$")]
    private static partial Regex Named();
}
