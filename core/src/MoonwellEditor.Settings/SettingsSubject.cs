using System.ComponentModel;
using System.Text.Json;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Settings;

/// <summary>
/// The user's settings, hotkeys and themes, and what the editor remembers. The page reads and edits the files' texts itself, as
/// it keeps their comments.
/// </summary>
public sealed class SettingsSubject : Subject
{
    private readonly SettingsFolder _folder;
    private readonly Action<string> _open;
    private readonly Event<SettingsChange> _changed = new("changed");

    /// <summary>Makes the subject for a folder.</summary>
    /// <param name="folder">The folder; the caller starts to watch it and disposes it.</param>
    /// <param name="open">Opens a folder or a file in the program the computer has for it.</param>
    public SettingsSubject(SettingsFolder folder, Action<string> open)
        : base("settings")
    {
        _folder = folder;
        _open = open;
        folder.Changed += _changed.Send;
    }

    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of("files", _folder.Files),
        Command.OfNullable<WriteArgs, FileText>("write", Write),
        Command.Do<KeepArgs>("keep", args => OnDisk(() => _folder.SetState(args.Key, args.Value, [.. args.Within ?? []]))),
        Command.Do<KeepInListArgs>(
            "keepInList", args => OnDisk(() => _folder.ChangeList(args.Key, [.. args.Within ?? []], args.Remove, args.Add))),
        Command.Do<ShowArgs>("show", args => OnDisk(() => Show(args.Place))),
        // A map can be on a server that is off.
        Command.Beside("recentMaps", _folder.FindRecentMaps),
        Command.Do<ForgetMapArgs>("forgetMap", args => OnDisk(() => _folder.ForgetMap(args.Path))),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_changed];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(SettingsError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(SettingsRules)];

    private static void OnDisk(Action act)
    {
        try
        {
            act();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            throw new RefusedException(SettingsError.SettingsFile, exception.Message, exception);
        }
    }

    private FileText? Write(WriteArgs args)
    {
        FileText? other = null;
        OnDisk(() =>
        {
            if (args.From is { } from)
            {
                other = _folder.Change(args.File, args.Text, from.Text);
            }
            else
            {
                _folder.Write(args.File, args.Text);
            }
        });
        return other;
    }

    private void Show(string? place)
    {
        var path = _folder.PathOf(place);
        if (place is null or "themes")
        {
            Directory.CreateDirectory(path);
        }

        _open(path);
    }
}

/// <summary>Why a message about the settings is refused.</summary>
public enum SettingsError
{
    /// <summary>A file of the folder cannot be written or opened, and is as it was; the message says why.</summary>
    SettingsFile,
}

/// <summary>What <c>settings.write</c> takes.</summary>
/// <param name="File">The file's place in the folder, one of <see cref="SettingsRules.Writable"/>.</param>
/// <param name="Text">Its new text.</param>
/// <param name="From">
/// What the file had when the new text was made from it, for one that people edit too. When it has something else by now, it is not
/// written, and that is the answer. Null for a file that is written whatever it has.
/// </param>
public sealed record WriteArgs(string File, string Text, FileText? From = null);

/// <summary>What a file has in it.</summary>
/// <param name="Text">Its text; null when there is no file.</param>
public sealed record FileText(string? Text);

/// <summary>What <c>settings.keep</c> takes, to remember for the next start.</summary>
/// <param name="Key">The key in <c>state.json</c>.</param>
/// <param name="Value">Its new value.</param>
/// <param name="Within">
/// The keys to a value within that one, which is the one to change then; null for none. What else is there stays as it is in the
/// file, where another editor may have changed it.
/// </param>
public sealed record KeepArgs(string Key, JsonElement Value, IReadOnlyList<string>? Within = null);

/// <summary>What <c>settings.keepInList</c> takes, to change one item of a list of texts and leave the others as the file has them.</summary>
/// <param name="Key">The key in <c>state.json</c>.</param>
/// <param name="Within">The keys to a list within that value; null when the value is the list.</param>
/// <param name="Remove">The text to take out; null for none.</param>
/// <param name="Add">The text to put in its place, or at the end when none is taken out, unless the list has it; null for none.</param>
public sealed record KeepInListArgs(
    string Key, IReadOnlyList<string>? Within = null, string? Remove = null, string? Add = null);

/// <summary>What <c>settings.show</c> takes.</summary>
/// <param name="Place">
/// The place in the folder to open in the program the computer has for it: <c>themes</c>, or a file the page may write; null for
/// the folder itself.
/// </param>
public sealed record ShowArgs(string? Place = null);

/// <summary>What <c>settings.forgetMap</c> takes.</summary>
/// <param name="Path">The map's path, as <c>settings.recentMaps</c> gave it.</param>
public sealed record ForgetMapArgs(string Path);

/// <summary>A map that was opened lately.</summary>
/// <param name="Path">The map folder's or the archive file's path.</param>
/// <param name="Found">
/// Whether it is still there, or what a save that was cut off left of it. One on a server that does not answer soon counts as gone.
/// </param>
/// <param name="Archive">True for an archive, false for a folder and for one that is gone.</param>
public sealed record RecentMap(string Path, bool Found, bool Archive);
