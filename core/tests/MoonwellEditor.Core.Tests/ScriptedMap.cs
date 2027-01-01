using System.Text;
using System.Text.Json;
using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.Core.Tests;

/// <summary>A copy of a small Lua map that World Editor saved, open in a core with the small export's data.</summary>
internal sealed class ScriptedMap : IDisposable
{
    private readonly TempMap _files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");

    private int _pasted;

    private ScriptedMap()
    {
    }

    public Page Page { get; } = new();

    /// <summary>The map as it is on the disk.</summary>
    public IMapStore OnDisk => MapStore.Open(_files.Map);

    /// <summary>Its script as it is on the disk.</summary>
    public string Script => Encoding.UTF8.GetString(OnDisk.Read("war3map.lua")!);

    public static async Task<ScriptedMap> Open()
    {
        var map = new ScriptedMap();
        await map.Page.Core.Start();
        await map.Reopen();
        return map;
    }

    /// <summary>Opens the map again, and drops what was not saved. To the editor it is another map then.</summary>
    public Task Reopen() => Page.Ask("map.open", new { path = _files.Map, discard = true });

    /// <summary>Opens the map again as one that a build of World Editor saved, and drops what was not saved.</summary>
    public Task SavedBy(EditorVersion editor, MapInfoFormatVersion? format = null)
    {
        using var reader = new BinaryReader(new MemoryStream(OnDisk.Read(MapInfo.FileName)!));
        var info = reader.ReadMapInfo();
        info.EditorVersion = editor;
        info.FormatVersion = format ?? info.FormatVersion;
        using var changed = new MemoryStream();
        using (var writer = new BinaryWriter(changed))
        {
            writer.Write(info);
        }

        OnDisk.Write([(MapInfo.FileName, changed.ToArray())]);
        return Reopen();
    }

    /// <summary>Saves, and gives the note.</summary>
    public async Task<string> Save() => (await Page.Ask("map.save")).GetProperty("note").GetString()!;

    /// <summary>Places a unit or another thing, and gives its number.</summary>
    public async Task<int> Place(string typeId, int owner = 0, int x = 0, int y = 0, string kind = "unit") => (await Page.Ask(
        "terrain.place", new { kind, typeId, owner, spots = new[] { new { x, y } } }))[0].GetInt32();

    /// <summary>Gives a placed thing other properties.</summary>
    public Task Set(int number, object values) => Page.Ask("terrain.setProperties", new { numbers = new[] { number }, values });

    /// <summary>Copies a placed thing.</summary>
    public Task Copy(int number) => Page.Ask("terrain.copy", new { numbers = new[] { number } });

    /// <summary>Pastes what was copied where nothing stands yet, and gives the number of the first thing.</summary>
    public async Task<int> Paste()
    {
        var parts = new { tiles = false, cliffs = false, heights = false, water = false, things = true };
        return (await Page.Ask("terrain.paste", new { x = 256 * ++_pasted, y = 0, parts }))[0].GetInt32();
    }

    /// <summary>The properties of a placed thing.</summary>
    public async Task<JsonElement> Properties(int number) =>
        (await Page.Ask("terrain.properties", new { numbers = new[] { number } })).GetProperty("shown");

    /// <summary>The names of the values that a placed thing has.</summary>
    public async Task<IReadOnlyList<string?>> Has(int number) =>
        [.. (await Page.Ask("terrain.properties", new { numbers = new[] { number } })).GetProperty("has").EnumerateArray().Select(each => each.GetString())];

    /// <summary>Gives the map other item tables and random groups.</summary>
    public Task Tables(object[]? items = null, object[]? groups = null) =>
        Page.Ask("terrain.setTables", new { items = items ?? [], groups = groups ?? [] });

    public void Dispose()
    {
        Page.Dispose();
        _files.Dispose();
    }
}
