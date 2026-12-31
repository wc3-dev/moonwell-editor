using System.Text;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.Imports;
using MoonwellEditor.MapScript;
using MoonwellEditor.MapTriggers;
using MoonwellEditor.Terrain;
using MoonwellEditor.Triggers;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings.Tests;

/// <summary>A map with nothing in it that World Editor made, opened with its settings, and with the small game of the fixtures.</summary>
internal sealed class SettingsMap : IDisposable
{
    private readonly TempMap _files = TempMap.Of(null);
    private readonly bool _install;

    /// <param name="install">Whether it has the game of the install, else the small one.</param>
    /// <param name="lua">Whether its script is Lua.</param>
    public SettingsMap(bool install = false, bool lua = false)
    {
        _install = install;
        Location = Path.Combine(_files.Folder, "map.w3x");
        File.WriteAllBytes(Location, BlankMap.Bytes(lua));
        Map = Opened();
    }

    public string Location { get; }

    public OpenMap Map { get; private set; }

    public Sheets Sheets => new(Map);

    public PlayerSettings Players => new(Map);

    public TechnologySettings Technology => new(Map);

    public MapInfo Info => Map.Part<TerrainPart>().Info!;

    /// <summary>A file on the disk, as text.</summary>
    public string? Text(string name) => MapStore.Open(Location).Read(name) is { } bytes ? Encoding.UTF8.GetString(bytes) : null;

    /// <summary>Puts a file into the map from outside, and opens it again.</summary>
    public void Put(string name, string text) => Put(name, Encoding.UTF8.GetBytes(text));

    /// <inheritdoc cref="Put(string, string)"/>
    public void Put(string name, byte[] bytes)
    {
        MapStore.Open(Location).Write([(name, bytes)]);
        Map = Opened();
    }

    /// <summary>Takes a file out of the map from outside, and opens it again.</summary>
    public void Remove(string name)
    {
        MapStore.Open(Location).Write([(name, null)]);
        Map = Opened();
    }

    /// <summary>Changes the info on the disk, and opens the map again.</summary>
    public void PutInfo(Action<MapInfo> change)
    {
        var info = TerrainPart.CopyOf(Info);
        change(info);
        var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes))
        {
            writer.Write(info);
        }

        Put(MapInfo.FileName, bytes.ToArray());
    }

    /// <summary>Saves, and opens the map again.</summary>
    public string Save()
    {
        var note = Map.Save().Note;
        Map = Opened();
        return note;
    }

    public FieldView Field(SettingSheet sheet, string id) => Sheets.View(sheet).Fields.Single(field => field.Id == id);

    public bool Has(SettingSheet sheet, string id) => Sheets.View(sheet).Fields.Any(field => field.Id == id);

    public void Set(SettingSheet sheet, string id, string? value) => Sheets.Set(sheet, [new NewValue(id, 0, value)]);

    public void Dispose() => _files.Dispose();

    private OpenMap Opened()
    {
        var (game, files) = _install ? (TestGame.Install, TestGame.Files) : (TestGame.Export, new NoGameFiles());
        var functions = new GameFunctions(
            () => game,
            () => _install
                ? new TriggerCatalog(path => files.File(path, GraphicsMode.Sd))
                : new TriggerCatalog(_ => "[TriggerCategories]\n"u8.ToArray()));
        return new OpenMap(MapStore.Open(Location), map =>
        [
            new ObjectsPart(map, game), map.Strings, new ImportsPart(map), new TerrainPart(map, files), new MapSettingsPart(map, game),
            new TriggersPart(map, game, new GameSounds(files), functions),
        ]);
    }
}
