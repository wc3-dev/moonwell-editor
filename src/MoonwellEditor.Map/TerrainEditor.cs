using System.Text;
using MoonwellEditor.Assets;
using MoonwellEditor.Files;
using MoonwellEditor.Model;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map;

/// <summary>
/// The part of the terrain a stroke changed, for the page to redraw: corners <paramref name="Left"/> to
/// <paramref name="Left"/> + <paramref name="Columns"/> − 1 and <paramref name="Bottom"/> to <paramref name="Bottom"/>
/// + <paramref name="Rows"/> − 1, as <see cref="TerrainBytes.Patch"/> writes them; no corners when nothing changed.
/// </summary>
/// <param name="Left">The first corner's column.</param>
/// <param name="Bottom">The first corner's row.</param>
/// <param name="Columns">How many columns of corners.</param>
/// <param name="Rows">How many rows of corners.</param>
/// <param name="Bytes">The corners' and their tiles' bytes.</param>
/// <param name="Tiles">True when the map's list of tiles grew, so the page reads the whole scene again.</param>
/// <param name="Cliffs">True when cliff levels, ramps or water changed, so the cliff models change too.</param>
public sealed record TerrainPatch(int Left, int Bottom, int Columns, int Rows, byte[] Bytes, bool Tiles, bool Cliffs);

/// <summary>What the undos and redos since the page last asked changed, for it to redraw just that.</summary>
/// <param name="Ground">The corners they changed, as a stroke's patch; no corners when none.</param>
/// <param name="Things">True when placed things changed.</param>
/// <param name="Marks">True when regions or cameras changed.</param>
public sealed record TerrainRedraw(TerrainPatch Ground, bool Things, bool Marks);

/// <summary>How far a stroke moved a thing up or down with the ground under it.</summary>
/// <param name="Number">The thing's number (<see cref="PlacedThing.Number"/>).</param>
/// <param name="By">How far up it went, in game units; down when negative.</param>
public sealed record ThingRise(int Number, float By);

/// <summary>A cliff type the map lists, which the cliff tools offer.</summary>
/// <param name="Number">Its number in the map's list, what a corner's cliff type holds.</param>
/// <param name="Id">Its id in <c>TerrainArt\CliffTypes.slk</c>, <c>CLdi</c>.</param>
/// <param name="Name">Its name, from World Editor's strings.</param>
/// <param name="Texture">Its texture's game path, for a picture of it.</param>
public sealed record CliffKind(int Number, string Id, string Name, string Texture);

/// <summary>A tile the paint brush offers: the tileset's, then any other the map lists.</summary>
/// <param name="Id">Its id in <c>TerrainArt\Terrain.slk</c>, <c>Idrt</c>.</param>
/// <param name="Name">Its name, <c>Dirt</c>.</param>
/// <param name="Texture">Its texture's game path in the graphics mode asked, for a picture of it.</param>
/// <param name="InMap">Whether the map lists it already.</param>
public sealed record GroundTile(string Id, string Name, string Texture, bool InMap);

/// <summary>
/// The map's terrain and placed things as the Terrain Editor edits them: the ground, cliff and water brushes change its
/// corners, and things are placed, moved, turned and removed (see the Things part). Each stroke (mouse down to up) and
/// each change of a thing is one undo step with the object editor's, and a save writes <c>war3map.w3e</c>,
/// <c>war3map.wpm</c>, <c>war3map.doo</c> and <c>war3mapUnits.doo</c> as they change. Only the pathing cells under what
/// changed are worked out again (<see cref="Pathing"/>); the rest keep the bytes World Editor wrote (Sven, 2026-11-07), so
/// an unedited map's pathing stays as it was. Things rise and sink with the ground under them, but for a doodad whose
/// height is fixed.
/// </summary>
public sealed partial class TerrainEditor : IMapPart
{
    /// <summary>
    /// The most tiles a map lists: what a corner's six bits count in the terrain file's version 12, which a map that
    /// lists more than version 11's 16 is saved as (one of the install's maps lists 38).
    /// </summary>
    public const int MostTiles = 64;

    // The most tiles a version 11 terrain file's corner can name.
    private const int MostOldTiles = 16;

    // How many tiles out a cliff change can change what is drawn: a cliff looks for a type two corners off, and the tiles
    // around it draw its ground.
    private const int CliffReach = 4;

    private const string TerrainFile = "war3map.w3e";
    private const string PathingFile = "war3map.wpm";
    private const string InfoFile = "war3map.w3i";
    private const string ShadowFile = "war3map.shd";

    private readonly Session _session;
    private readonly IMapStore _store;
    private readonly IMapGameFiles _files;
    private readonly MapEnvironment _terrain;
    private readonly MapPathingMap? _pathingFile;
    private byte[] _cells;
    private byte[]? _shadows;
    private bool _infoEdited;
    private readonly HashSet<DoodadData> _scripted = [];
    private readonly Dictionary<string, Dictionary<string, Dictionary<string, int>>> _cliffModels = new(StringComparer.Ordinal);
    private CliffTiles _cliffs;
    private readonly War3Net.Build.Info.MapInfo? _info;
    private readonly float _waterLevel;
    private MapDoodads? _doodads;
    private MapUnits? _units;
    private MapRegions? _regions;
    private MapCameras? _cameras;
    private readonly Dictionary<string, Rgba?> _pictures = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<PathingStamp> _stamps;
    private readonly Dictionary<string, TerrainTextures> _textures = new(StringComparer.Ordinal);
    private Pathing _pathing;
    private OpenStroke? _stroke;
    private Unseen _unseen = new();

    private TerrainEditor(
        Session session,
        IMapStore store,
        IMapGameFiles files,
        MapEnvironment terrain,
        MapPathingMap? pathing,
        MapDoodads? doodads,
        MapUnits? units,
        MapRegions? regions,
        MapCameras? cameras,
        War3Net.Build.Info.MapInfo? info,
        byte[]? shadows)
    {
        _session = session;
        _store = store;
        _files = files;
        _terrain = terrain;
        _pathingFile = pathing;
        _cells = pathing?.Cells.Select(cell => (byte)cell).ToArray() ?? [];
        _doodads = doodads;
        _units = units;
        _regions = regions;
        _cameras = cameras;
        _info = info;
        _shadows = shadows;
        _stamps = StampsOf();
        _cliffs = Cliffs.Of(terrain, files, "sd", Models("sd")).Tiles;
        _waterLevel = MapScene.WaterLevel(terrain, files);
        _pathing = MakePathing();
    }

    /// <summary>Goes up with every change to the terrain: a stroke, and an undo or redo of one.</summary>
    public int Version { get; private set; }

    /// <summary>The terrain as edited.</summary>
    public MapEnvironment Terrain => _terrain;

    /// <summary>
    /// The terrain editor of <paramref name="session"/>'s map, attached to it; null when the map has no terrain file.
    /// </summary>
    /// <exception cref="InvalidDataException">The terrain file cannot be read.</exception>
    public static TerrainEditor? Open(Session session, IMapStore store, IMapGameFiles files)
    {
        var terrainBytes = session.Track(TerrainFile);
        if (terrainBytes == null)
        {
            return null;
        }

        var pathingBytes = session.Track(PathingFile);
        var doodadBytes = session.Track(DoodadsFile);
        var unitBytes = session.Track(UnitsFile);
        var regionBytes = session.Track(RegionsFile);
        var cameraBytes = session.Track(CamerasFile);
        var infoBytes = session.Track(InfoFile);
        var shadows = session.Track(ShadowFile);
        var terrain = Read(terrainBytes, reader => reader.ReadMapEnvironment());
        var pathing = pathingBytes == null ? null : Read(pathingBytes, reader => reader.ReadMapPathingMap());
        var doodads = doodadBytes == null ? null : Read(doodadBytes, reader => reader.ReadMapDoodads());
        var units = unitBytes == null ? null : Read(unitBytes, reader => reader.ReadMapUnits());
        var regions = regionBytes == null ? null : Read(regionBytes, reader => reader.ReadMapRegions());
        var cameras = cameraBytes == null ? null : Read(cameraBytes, reader => reader.ReadMapCameras());
        if (pathing != null && (pathing.Width != terrain.Width * 4 || pathing.Height != terrain.Height * 4))
        {
            pathing = null;   // not this terrain's: left as it is
        }

        War3Net.Build.Info.MapInfo? info = null;
        try
        {
            info = infoBytes == null ? null : Read(infoBytes, reader => reader.ReadMapInfo());
        }
        catch (InvalidDataException)
        {
            // The view names what cannot be read; without it there are no bounds or players to edit.
        }

        var editor = new TerrainEditor(session, store, files, terrain, pathing, doodads, units, regions, cameras, info, shadows);
        session.Attach(editor);
        return editor;
    }

    /// <summary>
    /// Uses <paramref name="tool"/> at each of <paramref name="points"/>, as one more step of the current stroke, or
    /// of a new one when <paramref name="first"/> is set (or none is open). <paramref name="tile"/> is the tile a paint
    /// gives, by its id, and any other tool too when it is not null; a tile the map does not list yet is added to its
    /// list. <paramref name="cliffType"/> is the cliff type a cliff tool gives, its number in the map's list, and
    /// <paramref name="keepWater"/> says whether it leaves the water.
    /// </summary>
    /// <exception cref="ArgumentException">The tile is not a known one, or the map lists <see cref="MostTiles"/> already.</exception>
    public TerrainPatch Stroke(
        GroundTool tool,
        IReadOnlyList<(float X, float Y)> points,
        Brush brush,
        string? tile,
        string mode,
        bool first,
        int cliffType = 0,
        bool keepWater = false)
    {
        if (first || _stroke == null)
        {
            EndStroke();
            var begun = Corner(points.Count > 0 ? points[0] : (0, 0));
            var level = begun.IsWater ? (int)MathF.Round(begun.WaterHeight - begun.Height) + 2 : begun.CliffLevel;
            _stroke = new OpenStroke(TileList.Of(_terrain), TerrainGrid.From(_terrain, _waterLevel), begun.Height, level);
        }

        var texture = -1;
        var listed = _terrain.TerrainTypes.Count;
        if (tile != null || tool == GroundTool.Paint)
        {
            texture = TextureOf(tile ?? throw new ArgumentException("A paint needs a tile."));
        }

        var columns = (int)_terrain.Width + 1;
        var (left, bottom, right, top) = (int.MaxValue, int.MaxValue, -1, -1);
        var start = new StrokeStart(
            texture, _stroke.Plateau, _stroke.Level, Math.Clamp(cliffType, 0, Math.Max(_terrain.CliffTypes.Count - 1, 0)), keepWater);
        foreach (var (x, y) in points)
        {
            GroundTools.Use(_terrain, tool, x, y, brush, start, index =>
            {
                _stroke.Corners.TryAdd(index, CornerState.Of(_terrain.TerrainTiles[index]));
                var (column, row) = (index % columns, index / columns);
                (left, bottom, right, top) = (Math.Min(left, column), Math.Min(bottom, row), Math.Max(right, column), Math.Max(top, row));
            });
        }

        var tiles = _terrain.TerrainTypes.Count != listed;
        var cliffs = GroundTools.ChangesCliffs(tool);
        if (right < 0)
        {
            return new TerrainPatch(0, 0, 0, 0, [], tiles, false);
        }

        // A cliff change reaches two tiles out: a ramp's side model is two tiles long.
        var reach = 1;
        if (cliffs)
        {
            CliffsChanged();
            reach = 2;
        }

        if (_pathingFile != null)
        {
            ForCells(left - reach, bottom - reach, right + reach - 1, top + reach - 1, index => _stroke.Cells.TryAdd(index, _cells[index]));
            _pathing.Rebuild(_cells, left - reach, bottom - reach, right + reach - 1, top + reach - 1);
        }

        Version++;
        var drawn = cliffs ? CliffReach : reach;
        return Patch(left - drawn, bottom - drawn, right + drawn, top + drawn, mode, tiles, cliffs);
    }

    /// <summary>
    /// Closes the open stroke, keeping it as one undo step; nothing when none is open or it changed nothing. The things
    /// on the ground it moved rise or sink with it: gives how far each did.
    /// </summary>
    public IReadOnlyList<ThingRise> EndStroke()
    {
        var stroke = _stroke;
        _stroke = null;
        if (stroke == null || (stroke.Corners.Count == 0 && stroke.Tiles.Same(TileList.Of(_terrain))))
        {
            return [];
        }

        var rises = Rise(stroke.Ground, stroke.Corners.Keys);
        Keep(stroke, rises);
        return rises.Select(rise => new ThingRise(rise.Number, rise.After - rise.Before)).ToList();
    }

    // Records a change already made to the corners, the cells and the tile list as one undo step, with what they were.
    private void Keep(OpenStroke stroke, List<(int Number, WidgetData Thing, float Before, float After)> rises)
    {
        var (before, after) = (Ground(stroke, rises, true), Ground(stroke, rises, false));
        _session.Record(() => Restore(before), () => Restore(after));
    }

    // Moves the things over the corners changed as far as the ground under them moved since `ground`; a doodad whose
    // height is fixed stays.
    private List<(int Number, WidgetData Thing, float Before, float After)> Rise(TerrainGrid ground, IEnumerable<int> changed)
    {
        var columns = (int)_terrain.Width + 1;
        var near = new HashSet<int>();
        foreach (var index in changed)
        {
            // A ramp corner beside a changed one can rise too, so two tiles round.
            for (var row = -2; row <= 1; row++)
            {
                for (var column = -2; column <= 1; column++)
                {
                    near.Add(index + (row * columns) + column);
                }
            }
        }

        var now = TerrainGrid.From(_terrain, _waterLevel);
        var rises = new List<(int, WidgetData, float, float)>();
        var number = 0;
        foreach (var thing in Widgets())
        {
            number++;
            var (x, y) = (thing.Position.X, thing.Position.Y);
            var column = (int)MathF.Floor((x - _terrain.Left) / 128f);
            var row = (int)MathF.Floor((y - _terrain.Bottom) / 128f);
            if (!near.Contains((row * columns) + column) || IsFixed(thing))
            {
                continue;
            }

            var by = now.GroundAt(x, y) - ground.GroundAt(x, y);
            if (MathF.Abs(by) > 0.01f)
            {
                rises.Add((number, thing, thing.Position.Z, thing.Position.Z + by));
                thing.Position = thing.Position with { Z = thing.Position.Z + by };
            }
        }

        return rises;
    }

    // The doodad file's things, then the unit file's, in the order their numbers count.
    private IEnumerable<WidgetData> Widgets() =>
        (_doodads?.Doodads ?? []).Concat<WidgetData>(_units?.Units ?? []);

    /// <summary>
    /// What the undos and redos, the changes to the whole terrain and the pastes since the last call changed, in a graphics
    /// mode, so the page redraws just that.
    /// </summary>
    public TerrainRedraw Redrawn(string mode)
    {
        var unseen = _unseen;
        _unseen = new Unseen();
        var reach = unseen.Cliffs ? CliffReach : 1;
        var ground = unseen.Right < 0
            ? new TerrainPatch(0, 0, 0, 0, [], unseen.Tiles, false)
            : Patch(unseen.Left - reach, unseen.Bottom - reach, unseen.Right + reach, unseen.Top + reach, mode, unseen.Tiles, unseen.Cliffs);
        return new TerrainRedraw(ground, unseen.Things, unseen.Marks);
    }

    /// <summary>The tiles the paint brush offers in a graphics mode: the tileset's, then the map's others.</summary>
    public IReadOnlyList<GroundTile> Tiles(string mode)
    {
        var rows = (_files.Table("TerrainArt/Terrain.slk") ?? []).ToDictionary(row => row.Id, StringComparer.Ordinal);
        var listed = _terrain.TerrainTypes.Select(type => FourCC.Text((int)type)).ToList();
        var ids = Tilesets.Tiles(_terrain.Tileset).Concat(listed).Distinct().Where(rows.ContainsKey);
        return ids.Select(id => TileOf(id, rows[id].Columns, mode, listed.Contains(id))).ToList();
    }

    /// <summary>The map's cliff types, which the cliff tools offer, in a graphics mode.</summary>
    public IReadOnlyList<CliffKind> CliffTypes(string mode)
    {
        var rows = (_files.Table("TerrainArt/CliffTypes.slk") ?? []).ToDictionary(row => row.Id, StringComparer.OrdinalIgnoreCase);
        var strings = GameText.Strings(_files.File(@"UI\WorldEditStrings.txt", "sd"));
        var textures = Cliffs.Textures(_terrain, _files, mode);
        return _terrain.CliffTypes.Select((type, number) =>
        {
            var id = FourCC.Text((int)type);
            var key = rows.TryGetValue(id, out var row) ? row.Columns.GetValueOrDefault("name", id) : id;
            return new CliffKind(number, id, strings.GetValueOrDefault(key, id), textures[number]);
        }).ToList();
    }

    /// <summary>The cliff and ramp models as the terrain has them now, in a graphics mode.</summary>
    public IReadOnlyList<CliffPiece> CliffPieces(string mode) => Cliffs.Of(_terrain, _files, mode, Models(mode)).Pieces;

    /// <summary>The whole map's pathing cells as they stand.</summary>
    internal IReadOnlyList<byte> Cells => _cells;

    /// <summary>The whole map's pathing cells as they stand, a byte a cell; none when the map has no pathing file.</summary>
    public ReadOnlySpan<byte> PathingCells => _cells;

    /// <summary>The whole map's pathing cells worked out from nothing, for a comparison with World Editor's.</summary>
    internal byte[] RebuildAll() => _pathing.All();

    /// <inheritdoc />
    public IEnumerable<(string Name, byte[] Bytes)> Files()
    {
        MarkNamed();
        yield return (TerrainFile, Write(writer => writer.Write(_terrain)));
        if (_pathingFile != null)
        {
            (_pathingFile.Width, _pathingFile.Height) = (_terrain.Width * 4, _terrain.Height * 4);
            _pathingFile.Cells.Clear();
            _pathingFile.Cells.AddRange(_cells.Select(cell => (PathingType)cell));

            yield return (PathingFile, Write(writer => writer.Write(_pathingFile)));
        }

        if (_info != null && _infoEdited)
        {
            yield return (InfoFile, Write(writer => writer.Write(_info)));
        }

        if (_shadows != null)
        {
            yield return (ShadowFile, _shadows);
        }

        if (_minimap is var (picture, marks))
        {
            yield return (MinimapFile, picture);
            yield return (MarksFile, marks);
        }

        if (_doodads != null && Has(DoodadsFile, _doodads.Doodads.Count))
        {
            yield return (DoodadsFile, Write(writer => writer.Write(_doodads)));
        }

        if (_units != null && Has(UnitsFile, _units.Units.Count))
        {
            yield return (UnitsFile, Write(writer => writer.Write(_units)));
        }

        if (_regions != null && Has(RegionsFile, _regions.Regions.Count))
        {
            yield return (RegionsFile, Write(writer => writer.Write(_regions)));
        }

        if (_cameras != null && Has(CamerasFile, _cameras.Cameras.Count))
        {
            yield return (CamerasFile, Write(writer => writer.Write(_cameras)));
        }
    }

    // Whether a file is written: the map has it, or an edit gave it something to hold.
    private bool Has(string name, int count) => count > 0 || _store.Read(name) != null;

    // The bytes the page redraws for corners left..right, bottom..top (clamped) and the tiles between them.
    private TerrainPatch Patch(int left, int bottom, int right, int top, string mode, bool tiles, bool cliffs)
    {
        (left, bottom) = (Math.Max(left, 0), Math.Max(bottom, 0));
        (right, top) = (Math.Min(right, (int)_terrain.Width), Math.Min(top, (int)_terrain.Height));
        if (!_textures.TryGetValue(mode, out var textures))
        {
            textures = _textures[mode] = TerrainTextures.Read(_terrain, _files, mode);
        }

        var grid = TerrainGrid.From(_terrain, _waterLevel);
        var layers = TileLayers.From(_terrain, textures, _cliffs);
        var bytes = TerrainBytes.Patch(grid, layers, _cliffs, left, bottom, right, top);
        return new TerrainPatch(left, bottom, right - left + 1, top - bottom + 1, bytes, tiles, cliffs);
    }

    // The number of tile `id` in the map's list, added at its end when the map does not list it yet.
    private int TextureOf(string id)
    {
        var at = _terrain.TerrainTypes.FindIndex(type => FourCC.Text((int)type) == id);
        if (at >= 0)
        {
            return at;
        }

        if (!(_files.Table("TerrainArt/Terrain.slk") ?? []).Any(row => row.Id == id))
        {
            throw new ArgumentException(Texts.Get("app.terrain.noTile", ("tile", id)));
        }

        if (_terrain.TerrainTypes.Count >= MostTiles)
        {
            throw new ArgumentException(Texts.Get("app.terrain.tooManyTiles", ("most", MostTiles.ToString())));
        }

        _terrain.TerrainTypes.Add((TerrainType)id.FromRawcode());
        ListsChanged();
        return _terrain.TerrainTypes.Count - 1;
    }

    private void Restore(State state)
    {
        if (!state.Tiles.Same(TileList.Of(_terrain)))
        {
            state.Tiles.Put(_terrain);
            SyncTileset();
            TilesChanged();
            _unseen.Tiles = true;
        }

        var columns = (int)_terrain.Width + 1;
        foreach (var (index, corner) in state.Corners)
        {
            var tile = _terrain.TerrainTiles[index];
            var was = CornerState.Of(tile);
            _unseen.Cliffs |= (was.CliffLevel, was.CliffTexture, was.Ramp, was.Water, was.WaterHeight)
                != (corner.CliffLevel, corner.CliffTexture, corner.Ramp, corner.Water, corner.WaterHeight);
            _unseen.Add(index % columns, index / columns);
            corner.Put(tile);
        }

        foreach (var (index, cell) in state.Cells)
        {
            _cells[index] = cell;
        }

        foreach (var (thing, z) in state.Heights)
        {
            thing.Position = thing.Position with { Z = z };
            _unseen.Things = true;
        }

        CliffsChanged();
        Version++;
    }

    // After a tile or cliff type joins the map's list: Reforged reads a list other than the tileset's own as such only
    // with the custom flag, and a corner names more than 16 tiles only in the newer file.
    private void ListsChanged()
    {
        _terrain.IsCustomTileset |= !_terrain.IsDefaultTileset();
        if (_terrain.TerrainTypes.Count > MostOldTiles)
        {
            _terrain.FormatVersion = MapEnvironmentFormatVersion.v12;
        }

        TilesChanged();
    }

    // The map's info names the tileset as the terrain does.
    private void SyncTileset()
    {
        if (_info != null && _info.Tileset != _terrain.Tileset)
        {
            _info.Tileset = _terrain.Tileset;
            _infoEdited = true;
        }
    }

    private void TilesChanged()
    {
        _textures.Clear();
        _pathing = MakePathing();
    }

    private void CliffsChanged()
    {
        _cliffs = Cliffs.Of(_terrain, _files, "sd", Models("sd")).Tiles;
        _pathing = MakePathing();
    }

    // The cliff models each folder has in a graphics mode, read once.
    private Dictionary<string, Dictionary<string, int>> Models(string mode)
    {
        if (!_cliffModels.TryGetValue(mode, out var known))
        {
            known = _cliffModels[mode] = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        }

        return known;
    }

    private Pathing MakePathing()
    {
        var rows = (_files.Table("TerrainArt/Terrain.slk") ?? []).ToDictionary(row => row.Id, StringComparer.Ordinal);
        var unbuildable = _terrain.TerrainTypes
            .Select(type => rows.TryGetValue(FourCC.Text((int)type), out var row) && row.Columns.GetValueOrDefault("buildable") == "0")
            .ToList();
        return new Pathing(_terrain, _info, _cliffs, _waterLevel, unbuildable, _stamps);
    }

    private TerrainTile Corner((float X, float Y) point)
    {
        var column = Math.Clamp((int)MathF.Round((point.X - _terrain.Left) / 128f), 0, (int)_terrain.Width);
        var row = Math.Clamp((int)MathF.Round((point.Y - _terrain.Bottom) / 128f), 0, (int)_terrain.Height);
        return _terrain.TerrainTiles[(row * ((int)_terrain.Width + 1)) + column];
    }

    // Each pathing cell of tiles left..right, bottom..top, clamped to the map.
    private void ForCells(int left, int bottom, int right, int top, Action<int> each)
    {
        var width = (int)_terrain.Width * 4;
        for (var y = Math.Max(bottom, 0) * 4; y <= (Math.Min(top, (int)_terrain.Height - 1) * 4) + 3; y++)
        {
            for (var x = Math.Max(left, 0) * 4; x <= (Math.Min(right, (int)_terrain.Width - 1) * 4) + 3; x++)
            {
                each((y * width) + x);
            }
        }
    }

    // The pathing pictures of the map's doodads and walkable destructables (bridges); other destructables are the
    // game's at run time.
    private List<PathingStamp> StampsOf()
    {
        var stamps = new List<PathingStamp>();
        foreach (var doodad in _doodads?.Doodads ?? [])
        {
            if (PictureOf(doodad) is var (picture, bridge))
            {
                stamps.Add(new PathingStamp(doodad.Position.X, doodad.Position.Y, doodad.Rotation, picture, bridge));
            }
        }

        return stamps;
    }

    // A doodad's pathing picture, and whether it is a walkable destructable's; null for none.
    private (Rgba Picture, bool Bridge)? PictureOf(DoodadData doodad)
    {
        var id = doodad.TypeId.ToRawcode();
        var destructable = _session.Object(ObjectKind.Destructable, id);
        var bridge = destructable != null && Placed.Text(destructable, "bwal", "sd", 0) == "1";
        var view = destructable ?? _session.Object(ObjectKind.Doodad, id);
        if (view == null || (destructable != null && !bridge))
        {
            return null;
        }

        var path = Placed.Text(view, destructable != null ? "bptx" : "dptx", "sd", 0);
        if (string.IsNullOrEmpty(path) || path == "_")
        {
            return null;
        }

        return PictureAt(path) is { } picture ? (picture, bridge) : null;
    }

    // The pathing picture at a path: the map's own import when it has one, else the game's; null for none. Read once.
    private Rgba? PictureAt(string path)
    {
        if (!_pictures.TryGetValue(path, out var picture))
        {
            var bytes = _store.ReadImport(path) ?? _files.File(path, "sd");
            picture = _pictures[path] = bytes == null ? null : Textures.Decode(bytes);
        }

        return picture;
    }

    private static T Read<T>(byte[] bytes, Func<BinaryReader, T> read)
    {
        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            return read(reader);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    private static byte[] Write(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            write(writer);
        }

        return stream.ToArray();
    }

    // A stroke still open: the tiles the map listed, the ground, the plateau's height and the cliff level when it began,
    // and each corner's and pathing cell's value before the stroke first changed it.
    private sealed class OpenStroke(TileList tiles, TerrainGrid ground, float plateau, int level)
    {
        public TileList Tiles { get; } = tiles;

        public TerrainGrid Ground { get; } = ground;

        public float Plateau { get; } = plateau;

        public int Level { get; } = level;

        public Dictionary<int, CornerState> Corners { get; } = [];

        public Dictionary<int, byte> Cells { get; } = [];

        // The corners a change to the whole map touched that the pathing depends on.
        public List<int> Repathed { get; } = [];

        // Keeps a corner's values before a change to the whole map changes them; `pathing` when the cells near it follow.
        public void Touch(MapEnvironment terrain, int index, bool pathing)
        {
            if (Corners.TryAdd(index, CornerState.Of(terrain.TerrainTiles[index])) && pathing)
            {
                Repathed.Add(index);
            }
        }
    }

    // What undos and redos changed that the page has not redrawn yet: the corners' bounds (none while Right is -1).
    private sealed class Unseen
    {
        public int Left { get; private set; } = int.MaxValue;

        public int Bottom { get; private set; } = int.MaxValue;

        public int Right { get; private set; } = -1;

        public int Top { get; private set; } = -1;

        public bool Tiles { get; set; }

        public bool Cliffs { get; set; }

        public bool Things { get; set; }

        public bool Marks { get; set; }

        public void Add(int column, int row)
        {
            (Left, Bottom) = (Math.Min(Left, column), Math.Min(Bottom, row));
            (Right, Top) = (Math.Max(Right, column), Math.Max(Top, row));
        }
    }

    // The tiles listed, the corners' and cells' values and the heights of the things over them, on one side of a stroke.
    private sealed record State(
        TileList Tiles,
        IReadOnlyDictionary<int, CornerState> Corners,
        IReadOnlyDictionary<int, byte> Cells,
        IReadOnlyList<(WidgetData Thing, float Z)> Heights);

    // The terrain file's tileset, tiles and cliff types, and the version and flag that go with them.
    private sealed record TileList(
        MapEnvironmentFormatVersion Version, Tileset Tileset, bool Custom, List<TerrainType> Types, List<CliffType> Cliffs)
    {
        public static TileList Of(MapEnvironment terrain) => new(
            terrain.FormatVersion, terrain.Tileset, terrain.IsCustomTileset, [.. terrain.TerrainTypes], [.. terrain.CliffTypes]);

        public bool Same(TileList other) => (Version, Tileset, Custom) == (other.Version, other.Tileset, other.Custom)
            && Types.SequenceEqual(other.Types) && Cliffs.SequenceEqual(other.Cliffs);

        public void Put(MapEnvironment terrain)
        {
            (terrain.FormatVersion, terrain.Tileset, terrain.IsCustomTileset) = (Version, Tileset, Custom);
            terrain.TerrainTypes.Clear();
            terrain.TerrainTypes.AddRange(Types);
            terrain.CliffTypes.Clear();
            terrain.CliffTypes.AddRange(Cliffs);
        }
    }

    // A corner's values the brushes change, to put back on an undo or redo.
    private readonly record struct CornerState(
        float Height,
        int Texture,
        int CliffLevel,
        int CliffTexture,
        bool Ramp,
        bool Water,
        float WaterHeight,
        bool Blight,
        bool Boundary,
        int Variation,
        int CliffVariation)
    {
        public static CornerState Of(TerrainTile corner) => new(
            corner.Height, corner.Texture, corner.CliffLevel, corner.CliffTexture, corner.IsRamp, corner.IsWater, corner.WaterHeight,
            corner.IsBlighted, corner.IsBoundary, corner.Variation, corner.CliffVariation);

        public void Put(TerrainTile corner)
        {
            corner.Height = Height;
            corner.Texture = Texture;
            corner.CliffLevel = CliffLevel;
            corner.CliffTexture = CliffTexture;
            corner.IsRamp = Ramp;
            corner.IsWater = Water;
            corner.WaterHeight = WaterHeight;
            corner.IsBlighted = Blight;
            corner.IsBoundary = Boundary;
            corner.Variation = Variation;
            corner.CliffVariation = CliffVariation;
        }
    }
}
