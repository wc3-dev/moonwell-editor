using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>A copy of a map, which a test edits and saves.</summary>
internal sealed class EditedMap : IDisposable
{
    private readonly TempMap _copy;

    /// <param name="map">A map of the install (<see cref="InstallMaps"/>).</param>
    public EditedMap(string map)
        : this(TempMap.OfInstall(map))
    {
    }

    private EditedMap(TempMap copy)
    {
        _copy = copy;
        Map = MadeMap.Open(MapStore.Open(copy.Map), TestGame.Install, TestGame.Files);
    }

    public OpenMap Map { get; }

    public TerrainPart Terrain => Map.Part<TerrainPart>();

    public TerrainState State => Terrain.State;

    public Ground Ground => State.Ground!;

    public byte[] Cells => Ground.Cells!;

    public bool Dirty => Map.State().Dirty;

    /// <summary>A copy of a fixture's archive (<c>we-heavy-archive/ObjectEditorTest.w3x</c>).</summary>
    public static EditedMap OfFixture(string archive) => new(TempMap.OfArchive(archive));

    public TerrainTile Corner(int column, int row) => Ground.Terrain.TerrainTiles[(row * Ground.Columns) + column];

    /// <summary>Where a corner is.</summary>
    public MapPoint At(int column, int row) => new(Ground.Terrain.Left + (column * 128f), Ground.Terrain.Bottom + (row * 128f));

    /// <summary>The number of the pathing cell northeast of a point.</summary>
    public int CellAt(float x, float y) =>
        ((int)((y - Ground.Terrain.Bottom) / 32f) * Ground.CellsAcross) + (int)((x - Ground.Terrain.Left) / 32f);

    /// <summary>
    /// The first corner where every corner so many around is as asked, well inside the map: away from the boundary and from what
    /// else would change with it.
    /// </summary>
    public (int Column, int Row) Where(int around, Func<TerrainTile, bool> each)
    {
        const int Inside = 30;
        return (
            from row in Enumerable.Range(Inside, Ground.Rows - (2 * Inside))
            from column in Enumerable.Range(Inside, Ground.Columns - (2 * Inside))
            where Enumerable.Range(-around, (2 * around) + 1).All(up =>
                Enumerable.Range(-around, (2 * around) + 1).All(right => each(Corner(column + right, row + up))))
            select (column, row)).First();
    }

    /// <summary>A corner of flat dry land at the level most of a map is on.</summary>
    public (int Column, int Row) Land(int around) =>
        Where(around, corner => corner is { CliffLevel: 2, IsWater: false, IsRamp: false });

    /// <summary>A point in the middle of ground that can be built on for three tiles each way.</summary>
    public MapPoint OpenGround()
    {
        const int Cells = 12;
        var across = Ground.CellsAcross;
        var (column, row) = (
            from r in Enumerable.Range(30, Ground.Rows - 60)
            from c in Enumerable.Range(30, Ground.Columns - 60)
            where Enumerable.Range(-Cells, (2 * Cells) + 1).All(up => Enumerable.Range(-Cells, (2 * Cells) + 1)
                .All(right => this.Cells[(((r * 4) + up) * across) + (c * 4) + right] == PathingRules.NotFloatable))
            select (c, r)).First();
        return At(column, row);
    }

    /// <summary>Uses a tool at some points, as a stroke of its own.</summary>
    public void Stroke(GroundTool tool, Brush brush, string? tile, params MapPoint[] points) =>
        Terrain.Strokes.Go(new StrokeArgs(NextStroke++, tool, points, brush, tile));

    /// <inheritdoc cref="Stroke(GroundTool, Brush, string?, MapPoint[])"/>
    public void Stroke(GroundTool tool, Brush brush, params MapPoint[] points) => Stroke(tool, brush, null, points);

    /// <summary>Makes an edit.</summary>
    public void Do(Action<TerrainEdit> make) => Terrain.Do(make);

    /// <summary>Makes an edit that gives something back.</summary>
    public T Do<T>(Func<TerrainEdit, T> make) => Terrain.Do(make);

    /// <summary>Places a thing and gives its number.</summary>
    public int Place(ThingKind kind, string type, float x, float y, int owner = 0, bool overlap = false) =>
        Do(edit => ThingEdits.Place(edit, new PlaceArgs(kind, type, owner, [new PlaceSpot(x, y, Variation: 0)], overlap)))[0];

    /// <summary>Where a thing's file has it.</summary>
    public (float X, float Y) PlaceOf(int number)
    {
        var place = State.Things.Find(number)!.Position;
        return (MathF.Round(place.X, 2), MathF.Round(place.Y, 2));
    }

    /// <summary>Which way a thing faces, in degrees.</summary>
    public float FacingOf(int number) => MathF.Round(Terrain.Properties(number).Facing);

    /// <summary>The number of the next stroke.</summary>
    public long NextStroke { get; private set; } = 1;

    /// <summary>What a file of the map holds on disk.</summary>
    public T Saved<T>(string name, Func<BinaryReader, T> read)
    {
        using var reader = new BinaryReader(new MemoryStream(MapStore.Open(_copy.Map).Read(name)!));
        return read(reader);
    }

    public void Dispose() => _copy.Dispose();
}
