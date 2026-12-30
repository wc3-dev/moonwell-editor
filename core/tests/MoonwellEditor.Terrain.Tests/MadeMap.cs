using System.Text;
using MoonwellEditor.Light;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>A map folder with the files a test makes, opened with its objects and its terrain.</summary>
internal sealed class MadeMap : IDisposable
{
    private readonly TempMap _files;
    private readonly GameData _game;
    private readonly Lazy<OpenMap> _map;

    /// <param name="game">The game's data; null for the install's.</param>
    /// <param name="fixture">The fixture its files come from; null for none.</param>
    public MadeMap(GameData? game = null, string? fixture = null)
    {
        _game = game ?? TestGame.Install;
        _files = TempMap.Of(fixture);
        _map = new Lazy<OpenMap>(() => Open(MapStore.Open(_files.Map), _game, GameFiles ?? TestGame.Files));
    }

    public string Folder => _files.Folder;

    /// <summary>The game's files, which are asked for when the map is opened; null for the install's.</summary>
    public IGameFiles? GameFiles { get; set; }

    /// <summary>The map, opened the first time it is asked for.</summary>
    public OpenMap Map => _map.Value;

    public TerrainPart Terrain => Map.Part<TerrainPart>();

    public ObjectsPart Objects => Map.Part<ObjectsPart>();

    /// <summary>A map of the install, opened with the install's data.</summary>
    public static OpenMap OfInstall(string map) => Open(InstallMaps.Open(map), TestGame.Install, TestGame.Files);

    public void Put(string name, byte[] bytes)
    {
        var path = Path.Combine(Folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    public void Put(MapEnvironment terrain) => Put(MapEnvironment.FileName, Bytes(writer => writer.Write(terrain)));

    public void Put(MapInfo info) => Put(MapInfo.FileName, Bytes(writer => writer.Write(info)));

    public void Put(MapPathingMap pathing) => Put(MapPathingMap.FileName, Bytes(writer => writer.Write(pathing)));

    public void Put(MapDoodads doodads) => Put(MapDoodads.FileName, Bytes(writer => writer.Write(doodads)));

    public void Put(MapRegions regions) => Put(MapRegions.FileName, Bytes(writer => writer.Write(regions)));

    /// <summary>Puts units and items, numbered from 1 in their order. One without a skin has its own type's, as every file has it.</summary>
    public void Put(params UnitData[] units)
    {
        var file = new MapUnits(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true);
        foreach (var unit in units)
        {
            unit.CreationNumber = file.Units.Count + 1;
            unit.SkinId = unit.SkinId == 0 ? unit.TypeId : unit.SkinId;
            file.Units.Add(unit);
        }

        Put(MapUnits.FileName, Bytes(writer => writer.Write(file)));
    }

    /// <summary>Puts doodads and destructables, numbered from 1 in their order.</summary>
    public void Put(params DoodadData[] doodads)
    {
        var file = new MapDoodads(MapWidgetsFormatVersion.v12, MapWidgetsSubVersion.v11, true);
        foreach (var doodad in doodads)
        {
            doodad.CreationNumber = file.Doodads.Count + 1;
            file.Doodads.Add(doodad);
        }

        Put(file);
    }

    public IReadOnlyList<PlacedThing> Things(GraphicsMode mode = GraphicsMode.Sd) => Terrain.Things(mode);

    public void Dispose() => _files.Dispose();

    public static OpenMap Open(IMapStore store, GameData game, IGameFiles files) =>
        new(store, map => [new ObjectsPart(map, game), map.Strings, new TerrainPart(map, files), new LightPart(map, files)]);

    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            write(writer);
        }

        return stream.ToArray();
    }
}
