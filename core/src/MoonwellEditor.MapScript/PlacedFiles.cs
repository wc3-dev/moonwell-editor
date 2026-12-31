using System.Text;
using Moonwell.MapFiles;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Sounds;
using War3Net.Build.Audio;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Script;
using War3Net.Build.Widget;

namespace MoonwellEditor.MapScript;

/// <summary>What World Editor makes a map's script from, besides the triggers.</summary>
/// <param name="Read">
/// A map file's bytes by its name (<c>war3map.w3r</c>); null when the map has none. It throws for a damaged one, and what is made from
/// that stays as it is then.
/// </param>
/// <param name="Field">
/// An object's value of a field, with the map's changes, by the object's id and the field's: a unit's building flag and team
/// colour, an ability's orders, an item's team colour and a destructable's tint. Null for none; an empty one is one that the
/// map has emptied.
/// </param>
/// <param name="Destructable">Whether an id is a destructable's; a doodad is in the same file.</param>
public sealed record ScriptSources(
    Func<string, byte[]?> Read, Func<string, string, string?> Field, Func<string, bool> Destructable)
{
    /// <summary>The standard ability that a custom ability of the map is based on; null for any other id.</summary>
    public Func<string, string?> BaseOf { get; init; } = _ => null;

    /// <summary>
    /// Whether an id is an ability's. World Editor's own and the map's start with <c>A</c>, but it takes one that the game has no more for
    /// a unit or an item.
    /// </summary>
    public Func<string, bool> IsAbility { get; init; } = id => id.StartsWith('A');

    /// <summary>The values of a row of the game's sound tables, by its name; null for none.</summary>
    public Func<string, SoundLabel?> SoundLabel { get; init; } = _ => null;

    /// <summary>How long a sound's file plays, in milliseconds, by its path; 0 when that is not known.</summary>
    public Func<string, int> SoundLength { get; init; } = _ => 0;

    /// <summary>
    /// Whether the script can have other code of the user's than these files: an older one, which is not known any more
    /// (<see cref="ScriptChange.TriggersBehind"/>).
    /// </summary>
    public bool OlderCode { get; init; }
}

/// <summary>The map's files the script's parts are made from, each read when it is first needed.</summary>
internal sealed class PlacedFiles
{
    // World Editor's builds, as a map names the one it was saved with: 6060 is of 1.29, the first with 24 players, 6140 of 2.0.4,
    // 7000 of 3.0.0 (and of the last 2.0.4) and 7003 of 3.0.1.
    internal const int Editor129 = 6060;
    private const int Editor204 = 6140;
    private const int Editor300 = 7000;
    private const int Editor301 = 7003;

    private readonly ScriptSources _sources;
    private readonly Lazy<MapInfo?> _info;
    private readonly Lazy<MapUnits?> _units;
    private readonly Lazy<MapRegions?> _regions;
    private readonly Lazy<MapCameras?> _cameras;
    private readonly Lazy<MapDoodads?> _doodads;
    private readonly Lazy<MapEnvironment?> _terrain;
    private readonly Lazy<LightFile?> _lights;
    private readonly Lazy<MapSounds?> _sounds;
    private readonly Lazy<MapCustomTextTriggers?> _userCode;
    private readonly Lazy<TerrainGrid> _ground;
    private readonly Lazy<PlayableArea?> _played;

    public PlacedFiles(ScriptSources sources)
    {
        _sources = sources;
        _info = Parsed(MapInfo.FileName, reader => reader.ReadMapInfo());
        _units = Parsed(MapUnits.FileName, reader => reader.ReadMapUnits());
        _regions = Parsed(MapRegions.FileName, reader => reader.ReadMapRegions());
        _cameras = Parsed(MapCameras.FileName, reader => CamerasFile.Read(reader, _info.Value));
        _doodads = Parsed(MapDoodads.FileName, reader => reader.ReadMapDoodads());
        _terrain = Parsed(MapEnvironment.FileName, reader => reader.ReadMapEnvironment());
        _lights = new Lazy<LightFile?>(() => sources.Read(LightFile.FileName) is { } bytes ? LightFile.Read(bytes) : null);
        _sounds = Parsed(MapSounds.FileName, SoundsFile.Read);
        _userCode = Parsed(MapCustomTextTriggers.FileName, reader => reader.ReadMapCustomTextTriggers());
        _ground = new Lazy<TerrainGrid>(() => TerrainGrid.From(Terrain, waterLevel: 0));
        _played = new Lazy<PlayableArea?>(Played);
        Rules = new PlacedRules(sources.Field, sources.BaseOf);
    }

    /// <summary>Whether an id is an ability's.</summary>
    public bool IsAbility(string id) => _sources.IsAbility(id);

    /// <summary>The functions of the game's scripts that the map has of its own, in the place of the game's.</summary>
    public ScriptTypes OwnGameScripts => ScriptTypes.Read(
        [.. new[] { @"scripts\common.j", @"scripts\Blizzard.j" }.Select(name => _sources.Read(name) is { } bytes ? ScriptFile.TextOf(bytes) : null)]);

    /// <summary>Which values of the units and items the script has.</summary>
    public PlacedRules Rules { get; }

    public MapInfo Info => _info.Value
        ?? throw new InvalidDataException(Texts.Get("script.noFile", ("name", MapInfo.FileName)));

    public MapEnvironment Terrain => _terrain.Value
        ?? throw new InvalidDataException(Texts.Get("script.noFile", ("name", MapEnvironment.FileName)));

    /// <summary>Whether the map has a file of placed units and items, even an empty one.</summary>
    public bool HasUnits => _units.Value != null;

    public IReadOnlyList<UnitData> Units => _units.Value?.Units ?? [];

    public IReadOnlyList<Region> Regions => _regions.Value?.Regions ?? [];

    public MapCameras? Cameras => _cameras.Value;

    public MapDoodads? Doodads => _doodads.Value;

    /// <summary>What names the lights the map has of its own; null when it has no such file.</summary>
    public LightFile? Lights => _lights.Value;

    /// <summary>The map's sounds and music, in the order of their file.</summary>
    public IReadOnlyList<Sound> Sounds => _sounds.Value?.Sounds ?? [];

    /// <summary>
    /// What the script tells of its things that the files do not. How long a sound plays goes on counting for a file that did not change:
    /// World Editor's versions have measured some otherwise, and a file can be missing now.
    /// </summary>
    public FromScript FromScript { get; init; } = FromScript.None;

    /// <summary>
    /// The user's own code as the script has it, text by text: scripts and triggers that are text, and what custom script actions have
    /// after their first line, which alone gets an indent. None of a file that cannot be read.
    /// </summary>
    public IReadOnlyList<string> UserCode => [.. OwnTexts, .. InActions];

    /// <summary>Whether the script can have older code of the user's too.</summary>
    public bool OlderCode => _sources.OlderCode;

    // The game's list of functions says what is in the triggers' file, and that is not to be had here. But each text in it ends with a
    // zero, and one of several lines that is no custom script has nothing in it like World Editor's parts.
    private IEnumerable<string> InActions
    {
        get
        {
            try
            {
                return _sources.Read(MapTriggers.FileName) is { } bytes
                    ? Encoding.UTF8.GetString(bytes).Split('\0').Where(text => text.Contains('\n')).Select(text => text[(text.IndexOf('\n') + 1)..])
                    : [];
            }
            catch (MapArchiveException)
            {
                // It is damaged.
                return [];
            }
        }
    }

    private IReadOnlyList<string> OwnTexts
    {
        get
        {
            try
            {
                return _userCode.Value is { } code
                    ? [.. code.CustomTextTriggers.Prepend(code.GlobalCustomScriptCode).Select(text => text?.Code?.TrimEnd('\0') ?? "")]
                    : [];
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // War3Net throws whatever a broken file makes it throw.
                return [];
            }
        }
    }

    /// <summary>What the script says at the top of the map; null when a file with that cannot be read.</summary>
    public ScriptHeading? Heading
    {
        get
        {
            try
            {
                var strings = _sources.Read(WtsFile.FileName) is { } bytes ? WtsFile.Read(bytes) : null;
                string Shown(string? text) =>
                    ((WtsFile.TriggerString(text ?? "") is { } number ? strings?.Get(number) : null) ?? text ?? "").ReplaceLineEndings(" ");
                return new ScriptHeading(Shown(Info.MapName), Shown(Info.MapAuthor));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // War3Net throws whatever a broken file makes it throw.
                return null;
            }
        }
    }

    /// <summary>True for a map whose script is Lua.</summary>
    public bool Lua => Info.ScriptLanguage == ScriptLanguage.Lua;

    /// <summary>How many players the map can have; the neutral ones come after them (<see cref="UnitOwner.Players"/>).</summary>
    public int Players => UnitOwner.Players(Info);

    /// <summary>Whether every unit, item and destructable is made with its skin, also one that has its own type's.</summary>
    public bool Skins => Info.FormatVersion >= MapInfoFormatVersion.v31;

    /// <summary>Whether a random item of a class is chosen with filters for its equipment and tag, as since 2.0.4.</summary>
    public bool FiltersItems => (int)Info.EditorVersion >= Editor204;

    /// <summary>Whether the map was saved with World Editor 3.0 or later.</summary>
    public bool Editor3 => (int)Info.EditorVersion >= Editor300;

    /// <summary>The native that gives an item its colour: World Editor 3.0.1 calls it by its newer name.</summary>
    public string ColorsItem => (int)Info.EditorVersion >= Editor301 ? "BlzSetItemColor" : "SetItemColor";

    /// <summary>The ground's height at a point.</summary>
    public float GroundAt(float x, float y) => _ground.Value.GroundAt(x, y);

    /// <summary>An object's value of a field; null for none.</summary>
    public string? Field(string id, string field) => _sources.Field(id, field);

    /// <summary>The standard ability that a custom ability of the map is based on; null for any other id.</summary>
    public string? BaseOf(string ability) => _sources.BaseOf(ability);

    /// <summary>The values of a row of the game's sound tables; null for none.</summary>
    public SoundLabel? SoundLabel(string name) => _sources.SoundLabel(name);

    /// <summary>How long a sound's file plays, in milliseconds; 0 when that is not known.</summary>
    public int SoundLength(string path) => _sources.SoundLength(path);

    /// <summary>
    /// Marks the destructables the script makes (<see cref="ScriptMade.Mark"/>), and gives the file with those marks; null when
    /// they are right as they are, or War3Net would not write the rest of the file back as it was.
    /// </summary>
    public byte[]? Mark(PlacedFiles before, IReadOnlySet<string> named, IReadOnlySet<string> namedBefore) =>
        Marked(doodads => ScriptMade.Mark(doodads, before.Doodads, named, namedBefore, _sources.Destructable, IsOutside));

    /// <summary>The same with the marks they had before (<see cref="ScriptMade.Keep"/>), for a script that stays as it was.</summary>
    public byte[]? KeepMarks(PlacedFiles before) => Marked(doodads => ScriptMade.Keep(doodads, before.Doodads, IsOutside));

    // Whether a thing stands outside the playable area. Without a file that says where that is nothing does.
    private bool IsOutside(DoodadData thing) => _played.Value?.Has(thing.Position.X, thing.Position.Y) == false;

    private PlayableArea? Played()
    {
        try
        {
            return PlayableArea.Of(Terrain, Info);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            return null;
        }
    }

    private byte[]? Marked(Func<MapDoodads, bool> mark)
    {
        try
        {
            return Doodads is { } doodads && Bytes(doodads).AsSpan().SequenceEqual(_sources.Read(MapDoodads.FileName)) && mark(doodads)
                ? Bytes(doodads)
                : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw; the part that needs the file says so.
            return null;
        }

        static byte[] Bytes(MapDoodads doodads)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(doodads);
            }

            return stream.ToArray();
        }
    }

    private Lazy<T?> Parsed<T>(string name, Func<BinaryReader, T> read)
        where T : class => new(() =>
    {
        if (_sources.Read(name) is not { } bytes)
        {
            return null;
        }

        using var reader = new FileReader(new MemoryStream(bytes));
        return read(reader);
    });
}
