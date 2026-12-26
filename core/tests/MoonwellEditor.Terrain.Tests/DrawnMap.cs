using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>
/// The map as a page has drawn it: it reads the whole once and then only what changes, as <c>terrain.changes</c> gives it.
/// </summary>
internal sealed class DrawnMap
{
    private const int CornerBytes = 4;
    private static readonly int LayerBytes = GroundRules.Layers * 2;

    private readonly TerrainPart _terrain;
    private readonly GraphicsMode _mode;
    private Scene _scene;
    private byte[] _ground;
    private byte[] _pathing;
    private List<CliffPiece> _cliffs;
    private Dictionary<int, PlacedThing> _things;

    public DrawnMap(TerrainPart terrain, GraphicsMode mode)
    {
        (_terrain, _mode) = (terrain, mode);
        (_scene, _ground, _pathing, _cliffs, _things) = Whole(terrain.Drawn(mode));
        Number = _scene.Number;
    }

    /// <summary>The number of the last change it has.</summary>
    public int Number { get; private set; }

    /// <summary>Takes what has changed since then, and gives it.</summary>
    public TerrainChanges Follow()
    {
        var (changes, drawing) = _terrain.Since(Number, _mode);
        Number = changes.Number;
        if (drawing != null)
        {
            (_scene, _ground, _pathing, _cliffs, _things) = Whole(drawing);
        }

        if (changes.Ground is { } patch)
        {
            Put(patch);
        }

        if (changes.Cliffs is { } cliffs)
        {
            _cliffs.RemoveAll(piece =>
                piece.Column >= cliffs.Left && piece.Column <= cliffs.Right && piece.Row >= cliffs.Bottom && piece.Row <= cliffs.Top);
            _cliffs.AddRange(cliffs.Pieces);
        }

        if (changes.Pathing is { } cells)
        {
            var across = BitConverter.ToInt32(_pathing);
            for (var row = 0; row < cells.Rows; row++)
            {
                Array.Copy(
                    cells.Cells, row * cells.Columns, _pathing, 8 + ((cells.Bottom + row) * across) + cells.Left, cells.Columns);
            }
        }

        foreach (var number in changes.Gone)
        {
            _things.Remove(number);
        }

        foreach (var thing in changes.Things)
        {
            _things[thing.Number] = thing;
        }

        _scene = _scene with { Regions = changes.Regions ?? _scene.Regions, Cameras = changes.Cameras ?? _scene.Cameras };
        return changes;
    }

    /// <summary>Checks that it is what a page that reads the whole now would draw.</summary>
    public void AssertWhole()
    {
        var (scene, ground, _) = _terrain.Drawn(_mode);
        Assert.True(ground.AsSpan().SequenceEqual(_ground), "The ground differs at byte " + ground.AsSpan().CommonPrefixLength(_ground));
        Assert.Equal(Ordered(scene.Cliffs), Ordered(_cliffs));
        Assert.True(_terrain.Pathing().AsSpan().SequenceEqual(_pathing), "The pathing differs.");
        Assert.Equal(_terrain.Things(_mode), _things.Values.OrderBy(thing => thing.Number));
        Assert.Equal(scene.Regions, _scene.Regions);
        Assert.Equal(scene.Cameras, _scene.Cameras);
        Assert.Equal(scene.Textures, _scene.Textures);
        Assert.Equal((scene.Columns, scene.Rows, scene.Tileset), (_scene.Columns, _scene.Rows, _scene.Tileset));
    }

    // The ground is a copy, as the terrain keeps its own to be drawn again.
    private (Scene Scene, byte[] Ground, byte[] Pathing, List<CliffPiece> Cliffs, Dictionary<int, PlacedThing> Things) Whole(
        Drawing drawing) =>
        (drawing.Scene, [.. drawing.Ground], _terrain.Pathing(), [.. drawing.Scene.Cliffs],
            _terrain.Things(_mode).ToDictionary(thing => thing.Number));

    private static IEnumerable<CliffPiece> Ordered(IEnumerable<CliffPiece> pieces) =>
        pieces.OrderBy(piece => piece.Row).ThenBy(piece => piece.Column).ThenBy(piece => piece.Model, StringComparer.Ordinal);

    // Puts the bytes of some corners over those of the whole.
    private void Put(byte[] patch)
    {
        int Head(byte[] bytes, int at) => BitConverter.ToInt32(bytes, at * 4);
        var (left, bottom, columns, rows) = (Head(patch, 0), Head(patch, 1), Head(patch, 2), Head(patch, 3));
        var (allColumns, allRows) = (Head(_ground, 2), Head(_ground, 3));
        var (from, to) = (16, 16);
        for (var plane = 0; plane < 3; plane++)
        {
            Rows(CornerBytes, columns, rows, allColumns, allRows, 1);
        }

        Rows(LayerBytes, columns - 1, rows - 1, allColumns - 1, allRows - 1, 1);
        Rows(1, columns - 1, rows - 1, allColumns - 1, allRows - 1, 1);
        Rows(1, columns - 1, rows - 1, allColumns - 1, allRows - 1, GroundRules.QuartersAcross);
        Assert.Equal((patch.Length, _ground.Length), (from, to));

        void Rows(int size, int across, int up, int allAcross, int allUp, int parts)
        {
            for (var row = 0; row < up * parts; row++)
            {
                Array.Copy(
                    patch, from + (row * across * parts * size),
                    _ground, to + (((((bottom * parts) + row) * allAcross * parts) + (left * parts)) * size),
                    across * parts * size);
            }

            from += across * up * parts * parts * size;
            to += allAcross * allUp * parts * parts * size;
        }
    }
}
