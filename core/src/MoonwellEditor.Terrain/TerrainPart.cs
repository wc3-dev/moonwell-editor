using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The open map's terrain and what is placed on it. Nothing edits it yet, so it reads its files when they are first asked for
/// and does not hold them: a save of the objects goes through though World Editor saved the terrain meanwhile.
/// </summary>
public sealed class TerrainPart : IMapPart
{
    private readonly OpenMap _map;
    private readonly Lazy<TerrainFiles> _files;

    /// <summary>The terrain of a map, not read yet.</summary>
    public TerrainPart(OpenMap map)
    {
        _map = map;
        _files = new Lazy<TerrainFiles>(() => TerrainFiles.Read(map.Store));
    }

    /// <inheritdoc/>
    public string Name => "terrain";

    /// <summary>None: the scene says what of its files could not be read (<see cref="Scene.Problems"/>).</summary>
    public IReadOnlyList<string> Problems => [];

    /// <inheritdoc/>
    public int Changes() => 0;

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
    }

    /// <inheritdoc/>
    public void Saved()
    {
    }

    /// <summary>
    /// The scene as the map is shown in the graphics mode chosen (<see cref="MapModes"/>), its <see cref="Scene.Ground"/> still 0,
    /// and the bytes of its ground.
    /// </summary>
    internal (Scene Scene, byte[] Ground) Scene(IGameFiles game, GraphicsMode chosen) =>
        Terrain.Scene.Of(_files.Value, game, MapModes.Shown(_files.Value.Info, chosen));

    /// <summary>The placed things as they look where the map is shown in the graphics mode chosen.</summary>
    internal IReadOnlyList<PlacedThing> Things(IGameFiles game, GraphicsMode chosen)
    {
        var files = _files.Value;
        var mode = MapModes.Shown(files.Info, chosen);
        var grid = files.Terrain is { } terrain ? TerrainGrid.From(terrain, Water.Level(terrain, game)) : null;
        return new PlacedThings(_map.Part<ObjectsPart>(), game, mode).Of(files.Doodads, files.Units, grid);
    }

    /// <summary>The bytes of its pathing.</summary>
    internal byte[] Pathing() => PathingBytes.Write(_files.Value.Pathing);
}
