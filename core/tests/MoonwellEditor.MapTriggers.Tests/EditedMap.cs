using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Sounds;
using MoonwellEditor.Triggers;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis.Jass;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>
/// A copy of a map, opened, whose placed things a test changes as the terrain tools do: by putting files into the save before
/// the script's part.
/// </summary>
internal sealed class EditedMap : IDisposable
{
    private static readonly GameFunctions Functions =
        new(() => TestGame.Install, () => new TriggerCatalog(path => TestGame.Files.File(path, GraphicsMode.Sd)));

    private static readonly Lazy<GameSounds> InstallSounds = new(() => new GameSounds(TestGame.Files));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "maps", Guid.NewGuid().ToString("N"));
    private readonly Changes _changes = new();
    private readonly GameData _game;
    private readonly GameSounds _sounds;
    private readonly Func<GameFunctions> _functions;

    private EditedMap(string name, Action<string> make, bool install = true, Func<string, byte[]?>? functions = null, GameSounds? sounds = null)
    {
        _game = install ? TestGame.Install : TestGame.Export;
        _sounds = sounds ?? (install ? InstallSounds.Value : new GameSounds(new NoGameFiles()));
        _functions = install
            ? () => Functions
            : () => new GameFunctions(
                () => TestGame.Export, () => new TriggerCatalog(functions ?? (_ => "[TriggerCategories]\n"u8.ToArray())));
        Directory.CreateDirectory(_folder);
        Location = Path.Combine(_folder, name);
        make(Location);
        Map = Opened();
    }

    /// <summary>The map's archive or folder.</summary>
    public string Location { get; }

    /// <summary>The open map.</summary>
    public OpenMap Map { get; private set; }

    /// <summary>Its sounds.</summary>
    public SoundPart Sounds => Map.Part<SoundPart>();

    /// <summary>Its triggers.</summary>
    public TriggersPart Triggers => Map.Part<TriggersPart>();

    /// <summary>Whether its script is Lua.</summary>
    public bool Lua => ScriptName == "war3map.lua";

    /// <summary>Its script as it is on the disk, with plain line ends.</summary>
    public string Script => Encoding.UTF8.GetString(OnDisk(ScriptName)!).Replace("\r\n", "\n", StringComparison.Ordinal);

    private string ScriptName => OnDisk("war3map.lua") != null ? "war3map.lua" : "war3map.j";

    /// <summary>The note of a save that takes the mark of a melee map off.</summary>
    /// <param name="reasons">What the map has that a melee map does not.</param>
    public static string NoMelee(string reasons) => $"The map is no longer a melee map. It has {reasons}.";

    /// <summary>A copy of a map of the install.</summary>
    public static EditedMap Of(string map) => new(Path.GetFileName(map), path =>
    {
        File.Copy(InstallMaps.PathOf(map), path);
        File.SetAttributes(path, FileAttributes.Normal);
    });

    /// <summary>A folder with a map of the install: its triggers, its JASS and what that is made from.</summary>
    public static EditedMap Unpacked(string map) => new("map", path => Unpack(InstallMaps.PathOf(map), path, TriggerDocument.SourceFiles));

    /// <summary>
    /// A folder with a small Lua map that World Editor saved: with its trigger files, or without, as a protected map is. It
    /// needs no install, and has the game's trigger functions and sounds only with one, else those of the files given.
    /// </summary>
    public static EditedMap Small(
        bool triggers = true, bool install = false, Func<string, byte[]?>? functions = null, GameSounds? sounds = null) => new(
        "map",
        path => Unpack(Fixtures.PathOf("we-heavy-archive/ObjectEditorTest.w3x"), path, triggers ? TriggerDocument.SourceFiles : []),
        install,
        functions,
        sounds);

    /// <summary>The small Lua map as a protected one: its trigger, <c>Kill</c>, is in its script alone.</summary>
    public static EditedMap Protected()
    {
        const string Kill = """
            function Trig_Kill_Actions()
            end

            function InitTrig_Kill()
            gg_trg_Kill = CreateTrigger()
            TriggerAddAction(gg_trg_Kill, Trig_Kill_Actions)
            end

            function InitCustomTriggers()
            InitTrig_Kill()
            end


            """;
        var map = Small(triggers: false);
        map.Rewrite(script => script.ReplaceLineEndings("\n")
            .Replace("function InitGlobals()", "gg_trg_Kill = nil\nfunction InitGlobals()", StringComparison.Ordinal)
            .Replace("function InitCustomPlayerSlots()", Kill.ReplaceLineEndings("\n") + "function InitCustomPlayerSlots()", StringComparison.Ordinal)
            .Replace("InitGlobals()\nend", "InitGlobals()\nInitCustomTriggers()\nend", StringComparison.Ordinal));
        return map;
    }

    /// <summary>A map as a test makes it at the path given.</summary>
    public static EditedMap Made(string name, Action<string> make) => new(name, make);

    /// <summary>A file as it is on the disk; null for none.</summary>
    public byte[]? OnDisk(string name) => MapStore.Open(Location).Read(name);

    /// <summary>The name in the script of a placed unit that has no variable yet, as no trigger names it.</summary>
    public string FreeUnit()
    {
        using var reader = new BinaryReader(new MemoryStream(OnDisk(MapUnits.FileName)!));
        var script = Script;
        return reader.ReadMapUnits().Units
            .Where(unit => unit.TypeId.ToRawcode() != "sloc" && !unit.IsItem())
            .Select(unit => TriggerNames.Unit(unit.TypeId.ToRawcode(), unit.CreationNumber))
            .First(name => !script.Contains(name, StringComparison.Ordinal));
    }

    /// <summary>Opens the map again, and drops what was not saved.</summary>
    public void Reopen()
    {
        _changes.Files.Clear();
        Map = Opened();
    }

    /// <summary>Changes the file on the disk from outside, and opens the map again.</summary>
    public void Rewrite(Func<string, string> change)
    {
        Map.Store.Write([(ScriptName, Encoding.UTF8.GetBytes(change(Encoding.UTF8.GetString(Map.Store.Read(ScriptName)!))))]);
        Map = Opened();
    }

    public void Regions(Action<List<Region>> change) =>
        Change(MapRegions.FileName, r => r.ReadMapRegions(), (w, v) => w.Write(v), v => change(v.Regions));

    public void Cameras(Action<List<Camera>> change) => CamerasFile(file => change(file.Cameras));

    public void CamerasFile(Action<MapCameras> change) =>
        Change(MapCameras.FileName, r => r.ReadMapCameras(), (w, v) => w.Write(v), change);

    public void Info(Action<MapInfo> change) => Change(MapInfo.FileName, r => r.ReadMapInfo(), (w, v) => w.Write(v), change);

    public void Units(Action<List<UnitData>> change) =>
        Change(MapUnits.FileName, r => r.ReadMapUnits(), (w, v) => w.Write(v), v => change(v.Units));

    public void Doodads(Action<List<DoodadData>> change) =>
        Change(MapDoodads.FileName, r => r.ReadMapDoodads(), (w, v) => w.Write(v), v => change(v.Doodads));

    /// <summary>Has the next save put a file into the map, as an import does.</summary>
    public void PutFile(string name, byte[] bytes) => _changes.Files[name] = bytes;

    /// <summary>Gives the last region another name in one edit, as the terrain tools do.</summary>
    public void RenameRegion(string name) =>
        Rename(MapRegions.FileName, () =>
        {
            var before = "";
            Regions(regions => (before, regions[^1].Name) = (regions[^1].Name, name));
            return (TriggerNames.Region(before), TriggerNames.Region(name));
        });

    /// <summary>Has a save refused because another program holds one of the folder's files: the map is as it was.</summary>
    public void FailToSave(string held)
    {
        using (HalfSave.Hold(Path.Combine(Location, held)))
        {
            Assert.Throws<RefusedException>(Map.Save);
        }

        Assert.False(Map.PartlySaved);
    }

    /// <summary>The same, but the files that are written before that one cannot be put back.</summary>
    public void SaveHalf(string held)
    {
        HalfSave.Run(Map.Store, held, () => Assert.Throws<RefusedException>(Map.Save));
        Assert.True(Map.PartlySaved);
    }

    /// <summary>Saves, and gives the note; a JASS script it leaves must parse.</summary>
    public string Save()
    {
        var note = Map.Save().Note;
        if (!Lua)
        {
            JassSyntaxFactory.ParseCompilationUnit(Script);
        }

        return note;
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    private static void Unpack(string map, string folder, IEnumerable<string> triggers)
    {
        var store = MapStore.Open(map);
        Directory.CreateDirectory(folder);
        foreach (var name in (IEnumerable<string>)["war3map.j", "war3map.lua", "war3map.wts", .. PlacedScript.SourceFiles, .. triggers])
        {
            if (store.Read(name) is { } bytes)
            {
                File.WriteAllBytes(Path.Combine(folder, name), bytes);
            }
        }
    }

    private OpenMap Opened() => new(MapStore.Open(Location), map =>
        [new ObjectsPart(map, _game), map.Strings, _changes, new SoundPart(map, _sounds), new TriggersPart(map, _game, _sounds, _functions())]);

    private void Rename(string file, Func<(string Before, string Now)> rename) => Map.Do(_changes, edit =>
    {
        var before = _changes.Files.GetValueOrDefault(file) ?? Map.Read(file)!;
        var (was, now) = rename();
        var after = _changes.Files[file];
        edit.Did(() => _changes.Files[file] = after, () => _changes.Files[file] = before);
        Map.Renamed(edit, new Dictionary<string, string> { [was] = now });
    });

    private void Change<T>(string file, Func<BinaryReader, T> read, Action<BinaryWriter, T> write, Action<T> change)
    {
        using var reader = new BinaryReader(new MemoryStream(_changes.Files.GetValueOrDefault(file) ?? Map.Read(file)!));
        var value = read(reader);
        change(value);
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, Encoding.UTF8, leaveOpen: true))
        {
            write(writer, value);
        }

        _changes.Files[file] = bytes.ToArray();
    }

    // The part of the terrain tools, as far as a save knows one: files with their bytes.
    private sealed class Changes : IMapPart
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public string Name => "changes";

        public IReadOnlyList<string> Problems => [];

        public byte[]? Now(string name) => Files.GetValueOrDefault(name);

        int IMapPart.Changes() => Files.Count;

        public void Write(SaveFiles save)
        {
            foreach (var (name, bytes) in Files)
            {
                save.Put(name, bytes);
            }
        }

        public void Saved()
        {
        }
    }
}
