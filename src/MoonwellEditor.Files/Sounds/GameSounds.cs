using System.Globalization;
using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Sounds;

/// <summary>One of the game's own sound files.</summary>
/// <param name="Path">Its path, as World Editor writes it into a map.</param>
/// <param name="Label">The row of the game's sound tables it is played by, whose values it has; empty for none.</param>
/// <param name="Music">Whether it is music.</param>
public sealed record GameSound(string Path, string Label, bool Music);

/// <summary>What a row of the game's sound tables says of its sounds.</summary>
/// <param name="Label">The row's name.</param>
/// <param name="Volume">How loud, 0 to 127.</param>
/// <param name="Pitch">How high; 1 is as recorded. World Editor has it more exactly than a map can: 0.8 there is not 0.8 here.</param>
/// <param name="PitchVariance">How much that changes by chance.</param>
/// <param name="Priority">Which goes on when there are too many: the highest.</param>
/// <param name="Channel">The number of its channel.</param>
/// <param name="MinDistance">How near it is at its loudest.</param>
/// <param name="MaxDistance">From where on it gets no quieter.</param>
/// <param name="DistanceCutoff">From where on it is not heard; null for one that says nothing of it, as what a unit says.</param>
/// <param name="Is3D">Whether it comes from a place.</param>
/// <param name="Looping">Whether it starts again at its end.</param>
/// <param name="Effect">The name of its effect.</param>
/// <param name="OfMusic">Whether it is a row of the table of music. World Editor does not read that one.</param>
public sealed record SoundLabel(
    string Label,
    int Volume,
    double Pitch,
    float PitchVariance,
    int Priority,
    int Channel,
    float MinDistance,
    float MaxDistance,
    float? DistanceCutoff,
    bool Is3D,
    bool Looping,
    string Effect,
    bool OfMusic = false);

/// <summary>
/// The game's own sounds, from its sound tables (<c>UI\SoundInfo</c>) and its storage. World Editor gives a sound the values of the
/// table's row its file is in, and the script names that row. It is read when it is first asked for.
/// </summary>
/// <param name="game">The game's files.</param>
public sealed class GameSounds(IGameFiles game)
{
    /// <summary>The effect of a sound without one of its own.</summary>
    public const string DefaultEffect = "DefaultEAXON";

    private const string Folder = "UI/SoundInfo/";
    private const string MusicFolder = "Sound/Music/";
    private const string MusicTable = "Music";

    // What World Editor calls most of the game's files, whatever they are.
    private const string Usual = ".flac";

    // The tables with the values, in the order a file's row is looked for.
    private static readonly string[] Tables =
    [
        "AbilitySounds", "AmbienceSounds", "AmbientMusic", "AnimSounds", "CinematicSounds", "DialogSounds", MusicTable, "UISounds",
        "UnitAckSounds", "UnitCombatSounds",
    ];

    // Where the files of what units say are: their rows name them by these tables' labels.
    private static readonly string[] Dialogues =
    [
        "DialogueCreepsBase", "DialogueDemonBase", "DialogueHumanBase", "DialogueNagaBase", "DialogueNightElfBase", "DialogueOrcBase",
        "DialogueUndeadBase",
    ];

    private readonly Lazy<Read> _read = new(() => ReadAll(game));

    /// <summary>Every sound and piece of music, by path.</summary>
    public IReadOnlyList<GameSound> All => _read.Value.All;

    /// <summary>The values of a row of the tables; null when there is none of the name.</summary>
    public SoundLabel? Label(string name) => _read.Value.Labels.GetValueOrDefault(name);

    /// <summary>Whether the game's tables are there at all.</summary>
    public bool HasLabels => _read.Value.Labels.Count > 0;

    /// <summary>
    /// The game's sound at a path; null when it has none. Its files are often of another kind than the path says, so the
    /// extension does not count.
    /// </summary>
    public GameSound? Find(string path) => _read.Value.ByPath.GetValueOrDefault(PlainOf(path));

    /// <summary>
    /// What a sound's file is and how long it plays, by its path in a map: the map's own file first, then the game's in Definitive
    /// Edition, by which World Editor measures them. An older map can have another extension than the game's file has now.
    /// </summary>
    /// <param name="path">The path, with either slash.</param>
    /// <param name="map">Gives a file of the map, by its path with backslashes; null for none.</param>
    public SoundFile FileOf(string path, Func<string, byte[]?> map) =>
        SoundFile.Read(InMap(path, map)?.Bytes
            ?? (Find(path) is { } sound ? game.File(path, GraphicsMode.De) ?? game.File(sound.Path, GraphicsMode.De) : null));

    /// <summary>
    /// The file of a map that the game plays for a path; null when the map has none. The extension does not count here either, as seen
    /// in the game (3.0.1), and a map's file comes before the game's own.
    /// </summary>
    /// <param name="path">The path, with either slash.</param>
    /// <param name="map">Gives a file of the map, by its path with backslashes; null for none.</param>
    /// <returns>Its path, with backslashes, and what is in it.</returns>
    public static (string Path, byte[] Bytes)? InMap(string path, Func<string, byte[]?> map)
    {
        var plain = PlainOf(path);
        foreach (var each in SoundFile.Extensions.Select(extension => plain + extension).Prepend(path).Select(each => each.Replace('/', '\\')))
        {
            if (map(each) is { } bytes)
            {
                return (each, bytes);
            }
        }

        return null;
    }

    /// <summary>A path without its extension, with one kind of slash, to compare.</summary>
    public static string PlainOf(string path)
    {
        var plain = path.Replace('\\', '/');
        return plain.LastIndexOf('.') is var dot && dot > plain.LastIndexOf('/') ? plain[..dot] : plain;
    }

    private static Read ReadAll(IGameFiles game)
    {
        var said = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in Dialogues.SelectMany(table => game.Table($"{Folder}{table}.slk") ?? []))
        {
            said.TryAdd(row.Id, row.Columns.GetValueOrDefault("Filepath") ?? "");
        }

        var labels = new Dictionary<string, SoundLabel>(StringComparer.OrdinalIgnoreCase);
        var sounds = new Dictionary<string, GameSound>(StringComparer.OrdinalIgnoreCase);
        foreach (var table in Tables)
        {
            foreach (var row in game.Table($"{Folder}{table}.slk") ?? [])
            {
                var label = LabelOf(row) with { OfMusic = table == MusicTable };
                if (!labels.TryAdd(row.Id, label))
                {
                    continue;
                }

                foreach (var name in (row.Columns.GetValueOrDefault("FileNames") ?? "").Split(','))
                {
                    var path = name.Contains('/') ? name.Trim() : said.GetValueOrDefault(name.Trim(), "");
                    var plain = PlainOf(path);
                    path = path.Length > 0 && path.Length == plain.Length ? path + Usual : path;
                    if (path.Length > 0 && !IsNamedLike(sounds.GetValueOrDefault(plain), plain))
                    {
                        sounds[plain] = new GameSound(path, row.Id, table == MusicTable || IsMusic(path));
                    }
                }
            }
        }

        // The tables name some files that the game does not have, and it has some that no table names.
        var there = sounds.Where(sound => SoundFile.IsNamedSo(sound.Value.Path) && game.Has(sound.Value.Path, GraphicsMode.De))
            .ToDictionary(StringComparer.OrdinalIgnoreCase);
        foreach (var path in SoundFile.Extensions.SelectMany(extension => game.List("", extension, GraphicsMode.De)))
        {
            there.TryAdd(PlainOf(path), new GameSound(path, "", IsMusic(path)));
        }

        return new Read([.. there.Values.OrderBy(sound => sound.Path, StringComparer.OrdinalIgnoreCase)], there, labels);
    }

    private static bool IsMusic(string path) => path.StartsWith(MusicFolder, StringComparison.OrdinalIgnoreCase);

    // Some files are in several rows: the one that is called as the file counts, else the last, as in World Editor.
    private static bool IsNamedLike(GameSound? known, string plain) =>
        known != null && plain[(plain.LastIndexOf('/') + 1)..].TrimEnd("0123456789".ToCharArray())
            .Equals(known.Label, StringComparison.OrdinalIgnoreCase);

    private static SoundLabel LabelOf(MetaRow row)
    {
        double? Exact(string column) =>
            double.TryParse(row.Columns.GetValueOrDefault(column), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
        float Number(string column) => (float)(Exact(column) ?? 0);
        var flags = (row.Columns.GetValueOrDefault("Flags") ?? "").Split(',', StringSplitOptions.TrimEntries);
        var effect = row.Columns.GetValueOrDefault("EAXFlags") ?? "";
        return new SoundLabel(
            row.Id,
            (int)Number("Volume"),
            Exact("Pitch") ?? 0,
            Number("PitchVariance"),
            (int)Number("Priority"),
            (int)Number("Channel"),
            Number("MinDistance"),
            Number("MaxDistance"),
            (float?)Exact("DistanceCutoff"),
            flags.Contains("WANT3D"),
            flags.Contains("LOOPING"),
            effect.Length > 1 ? effect : DefaultEffect);
    }

    private sealed record Read(
        IReadOnlyList<GameSound> All, IReadOnlyDictionary<string, GameSound> ByPath, IReadOnlyDictionary<string, SoundLabel> Labels);
}
