using System.Collections.Immutable;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Session;
using War3Net.Build.Audio;
using War3Net.Build.Extensions;

namespace MoonwellEditor.Sounds;

/// <summary>
/// The open map's own sounds and music: <c>war3map.w3s</c>, whose names triggers and regions use. It is read when it is first asked
/// for, and held from the first edit on. The map's script has the sounds too, which is written again when the file changes.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="game">The game's own sounds.</param>
public sealed class SoundPart(OpenMap map, GameSounds game) : IMapPart
{
    private byte[]? _read;
    private ImmutableList<OwnSound>? _now;
    private ImmutableList<OwnSound> _original = [];
    private ImmutableList<OwnSound> _saved = [];
    private int _last;
    private bool _held;

    // The file as an edit left it, for as long as nothing else is edited.
    private (ImmutableList<OwnSound> Of, byte[] Bytes)? _written;

    /// <inheritdoc/>
    public string Name => "sounds";

    /// <summary>None: the page shows <see cref="Problem"/> with the sounds.</summary>
    public IReadOnlyList<string> Problems => [];

    /// <summary>Why the sounds cannot be edited; null when they can.</summary>
    internal string? Problem { get; private set; }

    /// <summary>The sounds as they are now, in the file's order.</summary>
    internal ImmutableList<OwnSound> Now => _now ??= ReadFile();

    /// <summary>The game's own sounds.</summary>
    internal GameSounds Game => game;

    /// <summary>How many sounds are other ones than on disk, or not there.</summary>
    public int Changes()
    {
        if (!_held || ReferenceEquals(Now, _saved))
        {
            return 0;
        }

        var saved = _saved.ToDictionary(sound => sound.Number);
        var there = Now.Select(sound => sound.Number).ToHashSet();
        return Now.Count(sound => !saved.TryGetValue(sound.Number, out var before) || !sound.IsSame(before))
            + _saved.Count(sound => !there.Contains(sound.Number));
    }

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        if (_held && (save.Before(MapSounds.FileName) != null || Now.Count > 0))
        {
            save.Put(MapSounds.FileName, Bytes());
        }
    }

    /// <inheritdoc/>
    public void Saved()
    {
        if (_held)
        {
            _saved = Now;
        }
    }

    /// <inheritdoc/>
    byte[]? IMapPart.Now(string name) =>
        _held && name.Equals(MapSounds.FileName, StringComparison.OrdinalIgnoreCase) ? Bytes() : null;

    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses()
    {
        var follows = Now.Count > 0 && Problem == null && map.Store.WriteProblem(MapSounds.FileName) == null;
        return Now
            .Where(sound => !string.IsNullOrEmpty(sound.Data.FilePath))
            .Select(sound => new FileUse(
                FileUser.Sound, sound.Data.FilePath, sound.Name.Replace(TriggerNames.SoundPrefix, "", StringComparison.Ordinal),
                Id: $"{sound.Number}")
            {
                Follows = follows,
            });
    }

    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        if (!files.Moved || !Now.Exists(sound => To(sound) != null))
        {
            return;
        }

        try
        {
            Hold();
        }
        catch (RefusedException)
        {
            // They stay, and what the user is told names them.
            return;
        }

        Put(edit, Now.ConvertAll(sound => To(sound) is { } path ? sound.At(path, game) : sound));
        edit.Touch(this);

        string? To(OwnSound sound) => sound.Data.FilePath is { } path ? files.Renamed(path) : null;
    }

    /// <summary>The sounds as the page shows them.</summary>
    internal SoundsView Shown() => new([.. Now.Select(sound => SoundView.Of(sound, OfGame(sound)))], Problem);

    // Those that the map has now.
    private MapSoundFiles Files => new(map.ReadImport, map.ImportsWith);

    /// <summary>What a sound's file is, by its path in the map.</summary>
    internal SoundFile FileOf(string path) => game.FileOf(path, Files);

    /// <summary>The path of the map's own file that the game plays for a path; null when that is the game's, or none.</summary>
    internal string? OwnPathOf(string path) => Files.Find(path)?.Path;

    /// <summary>
    /// Adds sounds of the game's or of the map's own files, as World Editor does, and gives their numbers. A second one of the same
    /// file gets a name of its own.
    /// </summary>
    internal IReadOnlyList<int> Add(IReadOnlyList<string> paths, bool music)
    {
        var made = new List<OwnSound>();
        var files = Files;
        Do((_, sounds) =>
        {
            var names = sounds.Select(sound => sound.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var path in paths)
            {
                made.Add(NewOf(path, FreeName(names, path), music, files));
            }

            return sounds.AddRange(made);
        });
        return [.. made.Select(sound => sound.Number)];
    }

    // Changes sounds, all or none of them.
    private void Set(IReadOnlyList<int> numbers, Func<OwnSound, OwnSound> change) => Do((_, sounds) =>
    {
        foreach (var index in IndexesOf(sounds, numbers))
        {
            var after = change(sounds[index]);
            sounds = after.IsSame(sounds[index]) ? sounds : sounds.SetItem(index, after);
        }

        return sounds;
    });

    /// <summary>Changes the values of sounds, all or none of them.</summary>
    internal void Change(SetSoundsArgs args) => Set(args.Numbers, sound => sound.With(data => SoundValues.Set(data, args)));

    /// <summary>Gives a sound another name, which triggers and regions follow.</summary>
    internal void Rename(int number, string name) => Do((edit, sounds) =>
    {
        var index = IndexesOf(sounds, [number]).Single();
        var (before, now) = (sounds[index].Name, TriggerNames.Sound(name));
        if (before == now)
        {
            return sounds;
        }

        if (now.Length == TriggerNames.SoundPrefix.Length || now.Length > SoundRules.MostName + TriggerNames.SoundPrefix.Length)
        {
            throw new RefusedException(SoundError.NotAName, Texts.Get("sound.notAName", ("most", $"{SoundRules.MostName}")));
        }

        if (sounds.Exists(sound => sound.Name == now))
        {
            throw new RefusedException(SoundError.SoundNameTaken, Texts.Get("sound.nameTaken", ("name", now)));
        }

        if (sounds.Count(sound => sound.Name == before) == 1)
        {
            map.Renamed(edit, new Dictionary<string, string>(StringComparer.Ordinal) { [before] = now });
        }

        return sounds.SetItem(index, sounds[index].With(data => data.Name = now));
    });

    /// <summary>Gives sounds of the game's the values they have in the game.</summary>
    internal void Reset(IReadOnlyList<int> numbers) =>
        Set(numbers, sound => OfGame(sound) is { } standard ? sound.WithValuesOf(standard) : throw new RefusedException(
            SoundError.NoGameValues, Texts.Get("sound.noGameValues", ("name", sound.Name))));

    /// <summary>Takes sounds from the map. What named one in triggers and regions holds nothing then.</summary>
    internal void Remove(IReadOnlyList<int> numbers) => Do((edit, sounds) =>
    {
        var indexes = IndexesOf(sounds, numbers).ToHashSet();
        var after = sounds.RemoveAll(sound => numbers.Contains(sound.Number));
        var left = after.Select(sound => sound.Name).ToHashSet(StringComparer.Ordinal);
        map.Removed(edit, indexes.Select(index => sounds[index].Name).Where(name => !left.Contains(name)).ToHashSet(StringComparer.Ordinal));
        return after;
    });

    /// <summary>A sound as World Editor would add its file now; null for one that has no values in the game.</summary>
    internal OwnSound? OfGame(OwnSound sound) =>
        sound.Data.SoundName is { Length: > 0 } name && game.Label(name) is { } label
            ? OwnSound.OfGame(sound.Number, sound.Name, new GameSound(sound.Data.FilePath, name, sound.Music), label, sound.Music)
            : null;

    private static IEnumerable<int> IndexesOf(ImmutableList<OwnSound> sounds, IReadOnlyList<int> numbers) =>
        numbers.Distinct().Select(number => sounds.FindIndex(sound => sound.Number == number) is var index and >= 0
            ? index
            : throw new RefusedException(SoundError.NoSound, Texts.Get("sound.gone"))).ToList();

    // The name of the file, with a number behind it when it is taken.
    private static string FreeName(HashSet<string> names, string path)
    {
        var plain = TriggerNames.Sound(Path.GetFileNameWithoutExtension(path))[TriggerNames.SoundPrefix.Length..];
        var name = With("");
        for (var number = 1; !names.Add(name); number++)
        {
            name = With($"{number:D2}");
        }

        return name;

        // A long one is cut, so that the number has room. One that is only underscores up to there is none.
        string With(string number)
        {
            var cut = plain[..Math.Min(plain.Length, SoundRules.MostName - number.Length)].TrimEnd('_');
            return TriggerNames.SoundPrefix + (cut.Length > 0 ? cut : "Sound") + number;
        }
    }

    private OwnSound NewOf(string path, string name, bool music, MapSoundFiles files) =>
        game.Find(path) is { } sound ? OwnSound.OfGame(++_last, name, sound, game.Label(sound.Label), music)
        : files.Find(path) != null ? OwnSound.OfMap(++_last, name, path, music)
        : throw new RefusedException(SoundError.NoSoundFile, Texts.Get("sound.noFile", ("path", path)));

    private void Do(Func<Edit, ImmutableList<OwnSound>, ImmutableList<OwnSound>> make)
    {
        Hold();
        map.Do(this, edit =>
        {
            var after = make(edit, Now);
            if (after != Now)
            {
                Put(edit, after);
            }
        });
    }

    private void Put(Edit edit, ImmutableList<OwnSound> after)
    {
        var before = Now;
        _now = after;
        edit.Did(() => _now = after, () => _now = before);
    }

    // From now on a save is refused once the file is another one on disk; and it may be one already.
    private void Hold()
    {
        if (_held)
        {
            return;
        }

        _ = Now;
        if ((Problem ?? map.Store.WriteProblem(MapSounds.FileName)) is { } problem)
        {
            throw new RefusedException(SoundError.SoundFile, problem);
        }

        if (!map.Read(MapSounds.FileName).AsSpan().SequenceEqual(_read))
        {
            throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("sound.changedOnDisk", ("name", MapSounds.FileName)));
        }

        _held = true;
    }

    private ImmutableList<OwnSound> ReadFile()
    {
        try
        {
            _read = map.Store.Read(MapSounds.FileName);
            if (_read != null)
            {
                using var reader = new BinaryReader(new MemoryStream(_read));
                var file = reader.ReadMapSounds();

                // What War3Net leaves out of a file would be lost with the first edit.
                if (!BytesOf(file).AsSpan().SequenceEqual(_read))
                {
                    Problem = Texts.Get("sound.unwritable", ("name", MapSounds.FileName));
                }

                _original = [.. file.Sounds.Select(sound => OwnSound.Read(++_last, sound, file.FormatVersion))];
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw, and an archive may not give a file it lists.
            Problem = Texts.Get("sound.unreadable", ("name", MapSounds.FileName), ("reason", exception.Message));
        }

        return _saved = _original;
    }

    private byte[] Bytes()
    {
        var sounds = Now;
        if (_read != null && ReferenceEquals(sounds, _original))
        {
            return _read;
        }

        if (_written is not { } written || !ReferenceEquals(written.Of, sounds))
        {
            var file = new MapSounds(MapSoundsFormatVersion.v3);
            file.Sounds.AddRange(sounds.Select(sound => sound.Data));
            _written = written = (sounds, BytesOf(file));
        }

        return written.Bytes;
    }

    private static byte[] BytesOf(MapSounds file)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(file);
        }

        return stream.ToArray();
    }
}
