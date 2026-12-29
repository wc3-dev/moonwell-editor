using System.ComponentModel;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Session;

namespace MoonwellEditor.Play;

/// <summary>
/// Plays the open map in the game. The game gets a copy, with the edits that are not saved, so the map itself is not written. A
/// copy is an archive in a short path besides: the game opens no map that is a folder, nor one whose path is long.
/// </summary>
public sealed class PlaySubject : Subject
{
    /// <summary>The longest path of a map that the game opens. It waits for ever with a longer one (3.0.1.24371).</summary>
    internal const int LongestPath = 173;

    // The first is where Reforged has it.
    private static readonly IReadOnlyList<string> Programs =
        [@"_retail_\x86_64\Warcraft III.exe", @"x86_64\Warcraft III.exe"];

    private readonly MapSubject _map;
    private readonly Func<string?> _install;
    private readonly IWarcraft _warcraft;
    private readonly string _folder;
    private readonly Copies _copies;
    private readonly Event<PlayState> _changed = new("changed");
    private readonly Lock _lock = new();

    // The game that runs, with a number of its own: one that was ended for another can tell its end late.
    private (int Number, IGame Game)? _running;
    private int _last;

    /// <summary>Makes the subject.</summary>
    /// <param name="map">The open map.</param>
    /// <param name="install">Gives the Warcraft III folder; null for none.</param>
    /// <param name="warcraft">The game.</param>
    /// <param name="folder">
    /// The folder for the copy. Copies that were played before go from it, but no other map. Its path has to be short.
    /// </param>
    public PlaySubject(MapSubject map, Func<string?> install, IWarcraft warcraft, string folder)
        : base("play")
    {
        _map = map;
        _install = install;
        _warcraft = warcraft;
        _folder = folder;
        _copies = new Copies(folder);

        // The user can open a copy that was played before, to have back what was not saved. That one is their map from then on.
        map.Opened += () => _copies.GiveAway(map.Need().Store.Path);
    }

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of("state", () => new PlayState(Running, null)),
        Command.Of("start", Start),
        Command.Do("stop", Stop),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_changed];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(PlayError), typeof(MapError)];

    private bool Running
    {
        get
        {
            lock (_lock)
            {
                return _running != null;
            }
        }
    }

    /// <summary>The file name of a map's copy: the map's own, which the game names its saved games after, or a plain one.</summary>
    /// <param name="map">The map's path.</param>
    /// <param name="extension">The extension that the copy gets.</param>
    /// <param name="room">How many characters there are for it.</param>
    /// <param name="number">Which one it is of several by that name, from 1.</param>
    internal static string NameOf(string map, string extension, int room, int number = 1)
    {
        // A folder needs no extension, so what is behind a dot can be part of its name.
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(map));
        name = Path.GetExtension(name).ToLowerInvariant() is ".w3x" or ".w3m" ? Path.GetFileNameWithoutExtension(name) : name;
        var end = (number > 1 ? $" {number}" : "") + extension;
        var plain = name.Length > 0 && name.Length + end.Length <= room && name.All(letter => letter is >= ' ' and <= '~');
        return (plain ? name : "Map") + end;
    }

    private PlayStarted Start()
    {
        var map = _map.Need();
        var program = Programs.Select(each => _install() is { } folder ? Path.Combine(folder, each) : "").FirstOrDefault(File.Exists)
            ?? throw new RefusedException(PlayError.NoGame, Texts.Get("play.noGame"));
        var copy = map.Copy();

        // The game keeps its map open as long as it runs, and two games at a time get in each other's way.
        Stop();
        if (_warcraft.Open)
        {
            throw new RefusedException(PlayError.GameOpen, Texts.Get("play.gameOpen"));
        }

        var path = PlaceFor(map);
        if (path.Length > LongestPath)
        {
            throw new RefusedException(PlayError.NoCopy, Texts.Get("play.longFolder", ("folder", _folder)));
        }

        string note;
        try
        {
            Directory.CreateDirectory(_folder);

            // The last one stays when its game ends: the games saved in it need it.
            _copies.Clear(path);
            note = MapCopy.Archive(map.Store, copy.Files, path);
            _copies.Add(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            throw new RefusedException(PlayError.NoCopy, Texts.Get("play.notWritten", ("error", e.Message)), e);
        }

        var number = ++_last;
        lock (_lock)
        {
            try
            {
                // It waits with an end that comes at once until it is known what ended. No window mode is given: the game would
                // keep it as the player's own.
                var game = _warcraft.Start(program, $"-launch -nowfpause -loadfile \"{path}\"", code => Ended(number, code));
                _running = (number, game);

                // Told before the lock is open again, or the end of one that ends at once would be told first.
                _changed.Send(new PlayState(true, null));
            }
            catch (Win32Exception e)
            {
                Disk.TryDelete(path);
                throw new RefusedException(PlayError.NotStarted, Texts.Get("play.notStarted", ("error", e.Message)), e);
            }
        }

        return new PlayStarted(string.Join('\n', new[] { copy.Note, note }.Where(each => each.Length > 0)));
    }

    // The first place that no map of the user's has.
    private string PlaceFor(OpenMap map)
    {
        var room = LongestPath - _folder.Length - 1;
        var extension = map.Extension;
        return Enumerable.Range(1, int.MaxValue).Select(number => Path.Combine(_folder, NameOf(map.Store.Path, extension, room, number)))
            .First(path => !File.Exists(path) || _copies.Has(path));
    }

    private void Stop()
    {
        IGame game;
        lock (_lock)
        {
            if (_running is not { } running)
            {
                return;
            }

            game = running.Game;
            _running = null;
        }

        game.End();
        _changed.Send(new PlayState(false, null));
    }

    private void Ended(int number, int code)
    {
        lock (_lock)
        {
            if (_running?.Number != number)
            {
                return;
            }

            _running = null;
        }

        _changed.Send(new PlayState(false, code));
    }
}

/// <summary>Why the map is not played.</summary>
public enum PlayError
{
    /// <summary>There is no Warcraft III where the settings say, or none was found.</summary>
    NoGame,

    /// <summary>A Warcraft III is open that the editor did not start.</summary>
    GameOpen,

    /// <summary>The copy could not be written.</summary>
    NoCopy,

    /// <summary>Windows could not start the game.</summary>
    NotStarted,
}

/// <summary>Whether a game runs that the editor started.</summary>
/// <param name="Running">Whether it runs.</param>
/// <param name="Code">The exit code of one that ended by itself just now; null for any other.</param>
public sealed record PlayState(bool Running, int? Code);

/// <summary>A game that was started.</summary>
/// <param name="Note">
/// What the user should know about the copy, as <see cref="SaveReport.Note"/> has it of a save; empty for nothing.
/// </param>
public sealed record PlayStarted(string Note);
