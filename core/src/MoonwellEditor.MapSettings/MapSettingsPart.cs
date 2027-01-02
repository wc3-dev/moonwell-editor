using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;
using MoonwellEditor.Terrain;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// The open map's text files with settings: its gameplay constants, its interface, its preferences and its post processing. The other
/// settings are in the map's info, which the terrain has. It reads the files when they are first asked for, and holds them from the first
/// edit on.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="game">The game's data, which says what each setting is.</param>
public sealed class MapSettingsPart(OpenMap map, GameData game) : IMapPart
{
    // The files as they were read, and why one could not be, by their names.
    private readonly Dictionary<string, byte[]?> _read = [];
    private readonly Dictionary<string, string> _unreadable = [];

    private readonly Lazy<Dictionary<(string File, string Section, string Key), SettingField>> _fields = new(() => FieldsOf(game));

    // Whether another program had one of the files as they were to be read.
    private bool _unread;
    private HeldValue<SettingFiles>? _files;

    /// <inheritdoc/>
    public string Name => "mapSettings";

    /// <summary>None: the page says of a sheet why it cannot be edited (<see cref="SheetView.ReadOnly"/>).</summary>
    public IReadOnlyList<string> Problems => [];

    /// <summary>The files as they are now.</summary>
    internal SettingFiles Now => Files.Now;

    /// <summary>The game's data.</summary>
    internal GameData Game => game;

    private HeldValue<SettingFiles> Files => _files ??= new HeldValue<SettingFiles>(map, this, ReadFiles, Check, () => _unread);

    /// <summary>How many values of the files are others than on disk, and 1 more when the settings in the map's info are.</summary>
    public int Changes() => (map.Part<TerrainPart>().SettingsDiffer ? 1 : 0) + (Files.IsHeld
        ? SettingFiles.Names.Sum(name =>
        {
            var (now, saved) = (Now[name], Files.Saved[name]);
            return now == saved ? 0
                : now.Values.Count(value => saved.Get(value.Key) != value.Value) + saved.Values.Count(value => now.Get(value.Key) == null);
        })
        : 0);

    /// <summary>The terrain, which has the map's info.</summary>
    /// <inheritdoc/>
    public IMapPart? CountsWith => map.Part<TerrainPart>();

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        if (!Files.IsHeld)
        {
            return;
        }

        // One that cannot be read has no edits, and nobody keeps another program from changing it.
        foreach (var name in SettingFiles.Names.Where(name => !_unreadable.ContainsKey(name)))
        {
            // One that is what it was stays to the last byte, though it can be written in another way.
            var bytes = SameValues(name) ? _read[name] : Now[name].Write();
            if (bytes != null)
            {
                save.Put(name, bytes);
            }
            else
            {
                save.Remove(name);
            }
        }
    }

    /// <inheritdoc/>
    public void Saved()
    {
        if (Files.IsHeld)
        {
            foreach (var name in SettingFiles.Names.Where(name => !SameValues(name)))
            {
                _read[name] = Now[name].Write();
            }
        }

        Files.KeepSaved();
    }

    /// <inheritdoc/>
    byte[]? IMapPart.Now(string name) =>
        Files.IsHeld && SettingFiles.Names.Contains(name, StringComparer.OrdinalIgnoreCase) && !SameValues(name) ? Now[name].Write() ?? [] : null;

    /// <summary>The standard values of the constants are the tables' that the map's data set has.</summary>
    /// <inheritdoc/>
    public bool OptionsChanged() => true;

    /// <summary>What the interface and the constants name, and any other file's name in the four.</summary>
    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses() =>
        (from name in SettingFiles.Names
         from value in Now[name].Values
         from file in NamedBy(name, value.Key, value.Value)
         select new FileUse(FileUser.File, file, name, FieldOf(name, value.Key) is { } field ? $"{field.Category} - {field.Label}" : value.Key.Key)
         {
             Follows = file == value.Value,
         }).Concat(
            // One that is no text in UTF-8 names them all the same.
            from name in _unreadable.Keys
            where _read.GetValueOrDefault(name) != null
            from file in FileNamesIn.Bytes(_read[name])
            select new FileUse(FileUser.File, file, name) { Follows = false });

    /// <inheritdoc/>
    public bool MissedUses => Files.IsUnread;

    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        if (!files.Moved)
        {
            return;
        }

        var after = SettingFiles.Names.Aggregate(Now, (now, name) => now.With(name, now[name].Values.Aggregate(now[name], (file, value) =>
            files.Renamed(value.Value, FieldOf(name, value.Key)?.Asset) is { } moved ? file.With(value.Key, moved) : file)));
        if (after == Now || SettingFiles.Names.Any(name => after[name] != Now[name] && ProblemOf(name) != null))
        {
            return;
        }

        try
        {
            Files.Hold();
        }
        catch (RefusedException)
        {
            // They stay, and what the user is told names them.
            return;
        }

        Files.Put(edit, after);
        edit.Touch(this);
    }

    /// <summary>Why the settings of a file cannot be edited; null when they can.</summary>
    internal string? ProblemOf(string name)
    {
        _ = Now;
        return _unreadable.GetValueOrDefault(name) ?? map.Store.WriteProblem(name);
    }

    /// <inheritdoc cref="TerrainPart.EditInfo"/>
    internal void EditInfo(Action<Edit, MapInfo> change) => map.Part<TerrainPart>().EditInfo((edit, info) =>
    {
        edit.Touch(this);
        change(edit, info);
    });

    /// <summary>Changes one of the files.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="change">Makes the new one of the one there is.</param>
    internal void Edit(string name, Func<Edit, SettingsText, SettingsText> change)
    {
        if (ProblemOf(name) is { } problem)
        {
            throw new RefusedException(MapSettingsError.MapSettingsFile, problem);
        }

        Files.Do((edit, files) => files.With(name, change(edit, files[name])));
    }

    // Whether the files can be edited. The map holds them from then on, so that no save writes over what another program puts in them.
    private void Check()
    {
        if (SettingFiles.Names.FirstOrDefault(IsOther) is { } other)
        {
            throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("mapSettings.changedOnDisk", ("name", other)));
        }

        bool IsOther(string file) => !_unreadable.ContainsKey(file) && !FileBytes.Same(map.ReadToEdit(file), _read[file]);
    }

    // The constant or the part of the interface that a value of one of the files is; null for another.
    private SettingField? FieldOf(string name, SettingKey key) =>
        _fields.Value.GetValueOrDefault((name, key.Section.ToLowerInvariant(), key.Key.ToLowerInvariant()));

    private static Dictionary<(string File, string Section, string Key), SettingField> FieldsOf(GameData game) =>
        game.Settings.Constants.Select(field => (Name: SettingFiles.Constants, Field: field))
            .Concat(game.Settings.Interface.Select(field => (Name: SettingFiles.Interface, Field: field)))
            .DistinctBy(each => (each.Name, each.Field.Id))
            .ToDictionary(each => (each.Name, each.Field.Section.ToLowerInvariant(), each.Field.Key.ToLowerInvariant()), each => each.Field);

    // A value that is a picture or a model names a file as a whole, with or without its extension; any other can have names in it, as a
    // list of music has.
    private IEnumerable<string> NamedBy(string name, SettingKey key, string value)
    {
        IEnumerable<string> whole = value.Length == 0 ? [] : [value];
        return FieldOf(name, key)?.Asset != null ? whole
            : FileNamesIn.IsPath(value) && !value.Contains(';') ? whole.Union(FileNamesIn.Text(value), StringComparer.OrdinalIgnoreCase)
            : FileNamesIn.Text(value);
    }

    private bool SameValues(string name) => Now[name] == Files.Saved[name] || Now[name].Values.SequenceEqual(Files.Saved[name].Values);

    private SettingFiles ReadFiles()
    {
        _read.Clear();
        _unreadable.Clear();
        _unread = false;
        return new SettingFiles(ReadFile);
    }

    private SettingsText ReadFile(string name)
    {
        try
        {
            return SettingsText.Read(_read[name] = map.Store.Read(name));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException or DecoderFallbackException)
        {
            _unread |= exception is IOException or UnauthorizedAccessException;
            _unreadable[name] = exception is DecoderFallbackException
                ? Texts.Get("mapSettings.encoding", ("name", name))
                : Texts.Get("mapSettings.unreadable", ("name", name), ("reason", exception.Message));
            return SettingsText.Empty;
        }
    }
}
