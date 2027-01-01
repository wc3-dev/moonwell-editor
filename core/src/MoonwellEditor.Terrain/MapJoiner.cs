using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Imports;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// Pieces the terrain of several maps together in a blank one: their ground, and their doodads and destructables with the types and the
/// files that those need. The maps are only read. Whatever is in them of units, regions, triggers and settings stays behind.
/// </summary>
/// <param name="parts">Makes the parts of a map, in the order a save writes them.</param>
/// <param name="game">The game's files, without those of any map.</param>
internal sealed class MapJoiner(Func<OpenMap, IReadOnlyList<IMapPart>> parts, IGameFiles game)
{
    private static readonly string[] Pictures = [".blp", ".dds", ".tga"];

    /// <summary>What the user is to know of a map before it is a piece.</summary>
    /// <exception cref="RefusedException">It cannot be opened, or has no terrain that can be read.</exception>
    public PieceMap Look(string path)
    {
        var map = Read(path);
        var state = map.Part<TerrainPart>().State;
        var terrain = state.NeedGround().Terrain;
        var (width, height) = ((int)terrain.Width, (int)terrain.Height);
        var margins = state.Info?.CameraBoundsComplements;
        var playable = margins == null
            ? new CornerArea(0, 0, width, height)
            : new CornerArea(margins.Left, margins.Bottom, width - margins.Right, height - margins.Top);
        return new PieceMap(
            map.Store.Path,
            Path.GetFileName(Path.TrimEndingDirectorySeparator(map.Store.Path)),
            state.Info is { MapName: { } name } ? map.Strings.Shown(name) : "",
            ((char)terrain.Tileset).ToString(),
            Tilesets.NameOf(terrain.Tileset),
            width,
            height,
            playable.Left >= 0 && playable.Bottom >= 0 && playable.Left < playable.Right && playable.Bottom < playable.Top
                && playable.Right <= width && playable.Top <= height ? playable : new CornerArea(0, 0, width, height),
            state.IsRead(MapDoodads.FileName) ? state.Things.All.Values.Count(thing => thing is DoodadData) : null,
            MapOverview.Png(state, game));
    }

    /// <summary>Reads the maps that some pieces are parts of, each once, and lays the pieces out.</summary>
    /// <exception cref="RefusedException">A map cannot be read, or no map can have all of the pieces.</exception>
    public (PieceLayout Layout, IReadOnlyList<OpenMap> Maps) Lay(JoinMapsArgs args)
    {
        if (args.Pieces.Count == 0)
        {
            throw new RefusedException(MessageError.BadRequest, "There is no piece to make a map of.");
        }

        var read = new Dictionary<string, OpenMap>(StringComparer.OrdinalIgnoreCase);
        List<OpenMap> maps = [.. args.Pieces.Select(piece =>
            read.TryGetValue(piece.Path, out var known) ? known : read[piece.Path] = Read(piece.Path))];
        var layout = new PieceLayout([.. args.Pieces.Zip(maps, (piece, map) =>
        {
            var state = map.Part<TerrainPart>().State;
            var things = args.Doodads ? state.Things.All.Where(each => each.Value is DoodadData).Select(each => each.Key).ToList() : [];
            var ground = state.NeedGround();
            return PlacedPiece.Of(state, piece, TerrainClip.Of(
                state, new CopyThingsArgs(things, new CornerArea(0, 0, ground.Columns - 1, ground.Rows - 1))));
        })]);
        return (layout, maps);
    }

    /// <summary>Makes a blank map the one that is pieced together, and gives what the user should know.</summary>
    public IReadOnlyList<string> Make(OpenMap map, JoinMapsArgs args, PieceLayout layout, IReadOnlyList<OpenMap> maps)
    {
        var notes = new List<string>();
        var clips = layout.Pieces.Select((piece, at) =>
            piece.Clip.Where(place => layout.Shows(at, place / GroundRules.TileSize))).ToList();
        notes.AddRange(maps.Distinct()
            .Where(from => args.Doodads && !from.Part<TerrainPart>().State.IsRead(MapDoodads.FileName))
            .Select(from => Texts.Get("newMap.noDoodads", ("map", NameOf(from)))));
        var types = new Types(map, game);
        var turns = args.Pieces.Select(PieceTurn.Of).ToList();
        foreach (var from in maps.Distinct())
        {
            var used = clips.Zip(turns).Where((_, at) => maps[at] == from)
                .SelectMany(piece => piece.First.Types.Select(type => (type, piece.Second))).Distinct().ToList();
            if (types.Take(from, used, GroundFiles(from)) is { Count: > 0 } left)
            {
                notes.Add(Texts.Get("newMap.otherFiles", ("map", NameOf(from)), ("files", string.Join(", ", left))));
            }
        }

        var terrain = map.Part<TerrainPart>();
        var (followed, crowded) = (new HashSet<(int Column, int Row)>(), 0);
        terrain.Do(edit =>
        {
            followed = Lay(edit, args, layout);
            var ground = edit.State.NeedGround().Terrain;
            var first = new Vector2(ground.Left, ground.Bottom);

            // The top one first, so that a thing of one below that stands in one of its own goes.
            for (var at = clips.Count - 1; at >= 0; at--)
            {
                var (from, how) = (maps[at], turns[at]);
                crowded += clips[at].As(type => types.Of(from, type, how)).PutThings(edit, first + (layout.MiddleOf(at) * GroundRules.TileSize));
            }

            edit.SetSpecialDoodads([.. SpecialDoodads(args, layout, maps)]);
        });

        // Only now is it known where nothing can stand, as the cliffs of two pieces met there.
        var barred = BarredGround.On(terrain.State, followed);
        if (barred.Count > 0)
        {
            terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs(barred)));
        }

        terrain.Do(edit =>
        {
            foreach (var start in edit.State.Things.All.Where(each => each.Value.IsStart()).Select(each => each.Key).ToList())
            {
                StartLocations.Move(edit, start);
            }

            Minimap.Set(edit, new SetMinimapArgs(MapOverview.Minimap(edit.State, game)));
        });
        if (crowded + barred.Count is > 0 and var gone)
        {
            notes.Add(Texts.Get("newMap.leftOut", ("count", gone)));
        }

        return notes;
    }

    private static HashSet<(int Column, int Row)> Lay(TerrainEdit edit, JoinMapsArgs args, PieceLayout layout)
    {
        var tileset = WholeGround.TilesetOf(args.Tileset);
        var joined = JoinedGround.Of(layout, edit.State, tileset, Math.Clamp(args.Blend, 0, JoinRules.Blends[^1]));
        var terrain = joined.Terrain;
        var cells = new byte[layout.Width * layout.Height * Pathing.CellsAcross * Pathing.CellsAcross];
        edit.SetGround(new Ground(terrain, cells, joined.Shadows()));
        MapSize.SetPlayable(edit, terrain, layout.Margins);
        edit.SetInfo(info =>
        {
            info.Tileset = tileset;

            // As in every new map (NewMap.Make).
            info.Players[0] = Copies.Of(info.Players[0]);
            (info.Players[0].RaceHud, info.Players[0].Flags) = (default, default);
        });

        // Where two pieces met the ground can be one that no blight lies on. No step knows these corners yet: they are the new ground's own.
        edit.KeepsPathing = true;
        var pathing = edit.State.PathingWith([]);
        foreach (var index in joined.Seams.Where(index => terrain.TerrainTiles[index].IsBlighted).ToList())
        {
            terrain.TerrainTiles[index].IsBlighted = pathing.TakesBlight(index % (layout.Width + 1), index / (layout.Width + 1));
        }

        pathing.All().CopyTo(cells, 0);
        return joined.Followed;
    }

    // The doodads that belong to the cliffs, such as an entrance to a cave. Nobody has seen how they lie in a cliff that is turned, so those
    // of such a piece stay behind.
    private static IEnumerable<SpecialDoodadData> SpecialDoodads(JoinMapsArgs args, PieceLayout layout, IReadOnlyList<OpenMap> maps) =>
        from at in Enumerable.Range(0, maps.Count)
        where args.Doodads && args.Pieces[at] is { Mirrored: false } piece && (piece.Turns & 3) == 0
        let ground = maps[at].Part<TerrainPart>().State.NeedGround()
        let half = new Vector2(ground.Columns - 1, ground.Rows - 1) / 2f
        from doodad in maps[at].Part<TerrainPart>().State.SpecialDoodads
        let place = new Vector2(doodad.Position.X, doodad.Position.Y) - half
        where layout.Shows(at, place)
        let now = layout.MiddleOf(at) + place
        select new SpecialDoodadData
        {
            TypeId = doodad.TypeId, Variation = doodad.Variation, Position = new System.Drawing.Point((int)now.X, (int)now.Y),
        };

    // The names of the map's own files that its ground is drawn with in the place of the game's: its tiles, its cliffs and its water.
    private IEnumerable<string> GroundFiles(OpenMap from)
    {
        var (imports, state) = (from.Part<ImportsPart>(), from.Part<TerrainPart>().State);
        var own = Pictures.SelectMany(imports.With).Select(file => ImportPath.Of(file.Path).Name).ToList();
        var models = imports.With(".mdx").Count > 0 ? state.CliffsIn(GraphicsMode.Sd).Pieces.Select(piece => piece.Model).Distinct() : [];
        if (own.Count == 0)
        {
            return models;
        }

        var terrain = state.NeedGround().Terrain;
        List<string> stems =
        [
            .. terrain.TerrainTypes.Select(GameTypes.IdOf).Select(id => $@"{state.Types.OfTile(id, "dir")}\{state.Types.OfTile(id, "file")}"),
            .. TerrainRules.Cliffs.TextureStems(terrain, game),
            Water.Of(terrain, state.Info, game, GraphicsMode.Sd).Texture,
        ];
        return models.Concat(own.Where(name => stems.Exists(stem => stem.Length > 1 && name.StartsWith(stem, StringComparison.OrdinalIgnoreCase))));
    }

    private OpenMap Read(string path)
    {
        var map = new OpenMap(MapSubject.StoreAt(path), parts);
        map.Part<TerrainPart>().State.NeedGround();
        return map;
    }

    private static string NameOf(OpenMap map) => Path.GetFileName(Path.TrimEndingDirectorySeparator(map.Store.Path));

    /// <summary>
    /// The types of what is placed, as the new map has them: one that a map changes or has of its own is a custom one there, so that the
    /// standard ones stay as the game has them, and two maps can each have their own by one id. One with a facing of its own is another one
    /// in a piece that is turned (<see cref="TurnedTypes"/>).
    /// </summary>
    private sealed class Types(OpenMap map, IGameFiles game)
    {
        private readonly Dictionary<(OpenMap From, int Type, PieceTurn How), int> _types = [];
        private readonly Dictionary<(ObjectKind Kind, string Changes, int? Facing), string> _taken = [];

        /// <summary>A type's id in the new map.</summary>
        public int Of(OpenMap from, int type, PieceTurn how) => _types.GetValueOrDefault((from, type, how), type);

        /// <summary>Takes some types of a map, each as it is in a piece, and all files that they and its ground name.</summary>
        /// <returns>The paths of the files that could not come along.</returns>
        public IReadOnlyList<string> Take(OpenMap from, IReadOnlyList<(int Type, PieceTurn How)> types, IEnumerable<string> files)
        {
            var (theirs, ours) = (from.Part<ObjectsPart>(), map.Part<ObjectsPart>());
            var turned = new TurnedTypes(from.Part<TerrainPart>().State.LooksIn(GraphicsMode.Sd));
            var known = (
                from used in types
                let id = used.Type.ToRawcode()
                let kind = new[] { ObjectKind.Destructable, ObjectKind.Doodad }.Cast<ObjectKind?>().FirstOrDefault(each => theirs.Find(each!.Value, id) != null)
                where kind != null
                let now = turned.Of(kind.Value, id, used.How)
                select (Used: used, now.Id, now.Facing, Kind: kind.Value)).ToList();
            var left = BroughtFiles.Bring(from, map, files.Concat(known.SelectMany(each => theirs.FilesOf(each.Kind, each.Id))), game);

            // The files come first: a type names them by what they are called then.
            foreach (var (used, id, facing, kind) in known)
            {
                var changes = theirs.ChangesOf(kind, id);
                var taken = id;
                if ((changes != null || facing != null) && !_taken.TryGetValue((kind, changes ?? id, facing), out taken))
                {
                    taken = _taken[(kind, changes ?? id, facing)] = ours.Take(kind, theirs, id);
                    if (facing != null)
                    {
                        ours.Set(kind, taken, [TurnedTypes.Facing(kind, facing.Value)]);
                    }
                }

                _types[(from, used.Type, used.How)] = taken.FromRawcode();
            }

            return left;
        }
    }
}
