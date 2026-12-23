using MoonwellEditor.Bridge;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;

namespace MoonwellEditor.Terrain;

/// <summary>The open map's terrain and the things placed on it, as the map view draws them.</summary>
public sealed class TerrainSubject(MapSubject map, IGameFiles game) : Subject("terrain")
{
    // A page that asks for another scene before it has the ground of the one before still gets that.
    private const int GroundsKept = 3;

    private readonly Lock _lock = new();
    private readonly Dictionary<int, byte[]> _grounds = [];
    private int _last;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<ViewArgs, Scene>("scene", args => SceneOf(args.Mode)),
        Command.Of<ViewArgs, IReadOnlyList<PlacedThing>>("things", args => Terrain.Things(game, args.Mode)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<FileAddress> Files =>
    [
        FileAddress.Of<GroundArgs>("ground", args => Task.FromResult(GroundOf(args.Number))),
        FileAddress.Of<NoArgs>("pathing", _ => Task.Run(() => map.Current is null ? null : Bytes(Terrain.Pathing()))),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(GroundRules), typeof(PathingRules)];

    private TerrainPart Terrain => map.Need().Part<TerrainPart>();

    private Scene SceneOf(GraphicsMode mode)
    {
        var (scene, ground) = Terrain.Scene(game, mode);
        lock (_lock)
        {
            _grounds[++_last] = ground;
            _grounds.Remove(_last - GroundsKept);
            return scene with { Ground = _last };
        }
    }

    private PageFile? GroundOf(int number)
    {
        lock (_lock)
        {
            return _grounds.TryGetValue(number, out var bytes) ? Bytes(bytes) : null;
        }
    }

    private static PageFile Bytes(byte[] bytes) => new("application/octet-stream", bytes);
}

/// <summary>How the map is to be shown.</summary>
/// <param name="Mode">The graphics mode chosen.</param>
public sealed record ViewArgs(GraphicsMode Mode);

/// <summary>What <c>/terrain/ground</c> takes: a scene's ground, as long as it is one of the last few asked for.</summary>
/// <param name="Number">The scene's <c>ground</c>.</param>
public sealed record GroundArgs(int Number);
