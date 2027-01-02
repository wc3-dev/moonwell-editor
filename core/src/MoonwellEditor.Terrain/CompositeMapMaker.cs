using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Imports;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>The pieces of a map that is pieced together, and the maps that they are parts of.</summary>
/// <param name="Layout">Where they lie.</param>
/// <param name="Pieces">The pieces as they were asked for.</param>
/// <param name="Maps">The map of each, read once however many pieces it has.</param>
/// <param name="Doodads">Whether the doodads and destructables come along.</param>
/// <param name="Blend">Over how many tiles heights go from one piece's to another's.</param>
internal sealed record LaidPieces(
    PieceLayout Layout, IReadOnlyList<MapPiece> Pieces, IReadOnlyList<OpenMap> Maps, bool Doodads, int Blend);

/// <summary>
/// Makes composite maps: pieces the terrain of several maps together in a blank one, or adds it to a map that is open. That is their
/// ground, and their doodads and destructables with the types and the files that those need. The maps are only read. Whatever is in them
/// of units, regions, triggers and settings stays behind.
/// </summary>
/// <param name="parts">Makes the parts of a map, in the order a save writes them.</param>
/// <param name="game">The game's files, without those of any map.</param>
internal sealed class CompositeMapMaker(Func<OpenMap, IReadOnlyList<IMapPart>> parts, IGameFiles game)
{
    private static readonly string[] Pictures = [".blp", ".dds", ".tga"];

    /// <summary>What the user is to know of a map before it is a piece.</summary>
    /// <exception cref="RefusedException">It cannot be opened, or has no terrain that can be read.</exception>
    public PieceMap Look(string path)
    {
        var map = Read(path);
        var types = map.Part<TerrainPart>().State.Things.All.Values.OfType<DoodadData>()
            .SelectMany(doodad => new[] { doodad.TypeId, doodad.SkinId }).Distinct();
        var objects = map.Part<ObjectsPart>();
        var (count, size) = BroughtFiles.Needed(map, GroundFiles(map).Concat(types.SelectMany(type => FilesOf(objects, type))), game);
        return Look(map) with { Imports = count, ImportsSize = size };
    }

    /// <summary>What the user is to know of the open map, as it is now, before others are added to it.</summary>
    /// <exception cref="RefusedException">It has no terrain that can be read.</exception>
    public PieceMap Look(OpenMap map)
    {
        var state = map.Part<TerrainPart>().State;
        var terrain = state.NeedGround().Terrain;
        return new PieceMap(
            map.Store.Path,
            Path.GetFileName(Path.TrimEndingDirectorySeparator(map.Store.Path)),
            state.Info is { MapName: { } name } ? map.Strings.Shown(name) : "",
            ((char)terrain.Tileset).ToString(),
            Tilesets.NameOf(terrain.Tileset),
            (int)terrain.Width,
            (int)terrain.Height,
            PlayableOf(state),
            state.IsRead(MapDoodads.FileName) ? state.Things.All.Values.Count(thing => thing is DoodadData) : null,
            MapOverview.Png(state, game));
    }

    /// <summary>Reads the maps that some pieces are parts of, each once, and lays the pieces out.</summary>
    /// <param name="pieces">The pieces.</param>
    /// <param name="doodads">Whether the doodads and destructables come along.</param>
    /// <param name="blend">Over how many tiles heights go from one piece's to another's.</param>
    /// <exception cref="RefusedException">A map cannot be read, or no map can have all of the pieces.</exception>
    public LaidPieces Lay(IReadOnlyList<MapPiece> pieces, bool doodads, int blend)
    {
        if (pieces.Count == 0)
        {
            throw new RefusedException(MessageError.BadRequest, "There is no piece to make a map of.");
        }

        var maps = ReadAll(pieces);
        return Laid(new PieceLayout([.. pieces.Zip(maps, (piece, map) => Placed(piece, map, doodads))]), pieces, maps, doodads, blend);
    }

    /// <summary>
    /// Reads the maps that some pieces are parts of, and lays the pieces out over the open map, which is the first piece then. Of that one
    /// no thing is a part of it: what stands on it stays where it is.
    /// </summary>
    /// <param name="open">The open map.</param>
    /// <param name="args">What goes where.</param>
    /// <exception cref="RefusedException">A map cannot be read, or no map can have all of the pieces.</exception>
    public LaidPieces Lay(OpenMap open, CompositeOpenMapArgs args)
    {
        if (args.Pieces.Count == 0)
        {
            throw new RefusedException(MessageError.BadRequest, "There is no piece to add to the map.");
        }

        var state = open.Part<TerrainPart>().State;
        var (ground, playable) = (state.NeedGround(), PlayableOf(state));
        var whole = new CornerArea(0, 0, ground.Columns - 1, ground.Rows - 1);
        List<MapPiece> pieces = [new MapPiece(open.Store.Path, whole, args.Left - playable.Left, args.Bottom - playable.Bottom), .. args.Pieces];
        List<OpenMap> maps = [open, .. ReadAll(args.Pieces)];
        return Laid(
            new PieceLayout(
                [.. pieces.Zip(maps, (piece, map) => Placed(piece, map, args.Doodads && map != open))],
                new CornerArea(args.Left, args.Bottom, args.Left + playable.Right - playable.Left, args.Bottom + playable.Top - playable.Bottom)),
            pieces,
            maps,
            args.Doodads,
            args.Blend);
    }

    /// <summary>Makes a blank map the one that is pieced together, and gives what the user should know.</summary>
    public IReadOnlyList<string> Make(OpenMap map, LaidPieces laid, Tileset tileset)
    {
        var (layout, notes) = (laid.Layout, new List<string>());
        var clips = Clips(map, laid, notes);
        var terrain = map.Part<TerrainPart>();
        var (followed, crowded) = (new HashSet<(int Column, int Row)>(), 0);
        terrain.Do(edit =>
        {
            followed = Lay(edit, laid, tileset);
            crowded = PutThings(edit, layout, clips);
            var specials = SpecialDoodads(laid).ToList();
            edit.SetSpecialDoodads([.. specials.Select(each => each.Doodad)], specials);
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

    /// <summary>
    /// Adds the pieces to the open map, as one edit, and gives what the user should know. All that is on the map stays where it is, but for
    /// the doodads and destructables that another piece lies over, and what the ground bars once it has met that of the others.
    /// </summary>
    /// <exception cref="RefusedException">The map cannot have them; then it is as it was.</exception>
    public IReadOnlyList<string> AddTo(OpenMap map, LaidPieces laid)
    {
        var (layout, notes) = (laid.Layout, new List<string>());
        var terrain = map.Part<TerrainPart>();
        map.Together(terrain, () =>
        {
            notes.AddRange(from piece in Enumerable.Range(1, laid.Maps.Count - 1)
                           where laid.Pieces[piece].Imports
                           group piece by laid.Maps[piece] into pieces
                           let files = BroughtFiles.InPlaceOfGames(pieces.Key, NamesIn(pieces.Key, laid), game)
                           where files.Count > 0
                           select Texts.Get("newMap.inPlaceOfGames", ("map", NameOf(pieces.Key)), ("files", string.Join(", ", files))));
            var clips = Clips(map, laid, notes);
            var specials = SpecialDoodads(laid, first: 1).ToList();
            var (added, margins) = (layout.Added, layout.Margins);
            terrain.Do(edit => MapSize.Set(edit, new SetBoundsArgs(
                added.Left, added.Bottom, added.Right, added.Top, margins.Left, margins.Bottom, margins.Right, margins.Top)));
            var (followed, crowded) = (new HashSet<(int Column, int Row)>(), 0);
            terrain.Do(edit =>
            {
                followed = LayOver(edit, laid);
                crowded = PutThings(edit, layout, clips);
                if (laid.Doodads || edit.State.SpecialDoodads.Any(IsUnder))
                {
                    edit.SetSpecialDoodads(
                        [.. edit.State.SpecialDoodads.Where(doodad => !IsUnder(doodad)), .. specials.Select(each => each.Doodad)], specials);
                }
            });
            var barred = BarredGround.On(terrain.State, followed);
            if (barred.Count > 0)
            {
                terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs(barred)));
            }

            if (crowded + barred.Count is > 0 and var gone)
            {
                notes.Add(Texts.Get("newMap.takenOff", ("count", gone)));
            }
        });
        return notes;

        bool IsUnder(SpecialDoodadData doodad) => layout.IsOver(new Vector2(doodad.Position.X, doodad.Position.Y));
    }

    private static LaidPieces Laid(
        PieceLayout layout, IReadOnlyList<MapPiece> pieces, IReadOnlyList<OpenMap> maps, bool doodads, int blend) =>
        new(layout, pieces, maps, doodads, Math.Clamp(blend, 0, CompositeMapRules.Blends[^1]));

    private static PlacedPiece Placed(MapPiece piece, OpenMap map, bool doodads)
    {
        var state = map.Part<TerrainPart>().State;
        var things = doodads ? state.Things.All.Where(each => each.Value is DoodadData).Select(each => each.Key).ToList() : [];
        var ground = state.NeedGround();
        return PlacedPiece.Of(state, piece, TerrainClip.Of(
            state, new CopyThingsArgs(things, new CornerArea(0, 0, ground.Columns - 1, ground.Rows - 1))));
    }

    // The things of each piece that show, of the types that the map has for them, which gets those and their files first.
    private List<TerrainClip> Clips(OpenMap map, LaidPieces laid, List<string> notes)
    {
        var (layout, maps) = (laid.Layout, laid.Maps);
        var clips = layout.Pieces.Select((piece, at) =>
            piece.Clip.Where(place => layout.Shows(at, place / GroundRules.TileSize))).ToList();
        var others = maps.Distinct().Where(from => from != map).ToList();
        notes.AddRange(others
            .Where(from => laid.Doodads && !from.Part<TerrainPart>().State.IsRead(MapDoodads.FileName))
            .Select(from => Texts.Get("newMap.noDoodads", ("map", NameOf(from)))));
        var types = new Types(map, game);
        var turns = laid.Pieces.Select(PieceTurn.Of).ToList();
        foreach (var from in others)
        {
            List<int> pieces = [.. Enumerable.Range(0, maps.Count).Where(at => maps[at] == from)];
            if (!pieces.Exists(at => laid.Pieces[at].Imports))
            {
                var objects = from.Part<ObjectsPart>();
                var files = pieces.SelectMany(at => clips[at].Types).Distinct().ToDictionary(type => type, type => FilesOf(objects, type));
                var isLacking = BroughtFiles.Lacking(from, map, files.Values.SelectMany(names => names), game);
                var lacking = files.Where(each => isLacking(each.Value)).Select(each => each.Key).ToHashSet();
                var stay = 0;
                foreach (var at in pieces)
                {
                    var without = clips[at].Without(lacking);
                    stay += clips[at].Things - without.Things;
                    clips[at] = without;
                }

                if (stay > 0)
                {
                    notes.Add(Texts.Get("newMap.filesStayed", ("map", NameOf(from)), ("count", stay)));
                }
            }

            var used = pieces.SelectMany(at => clips[at].Types.Select(type => (type, turns[at]))).Distinct().ToList();
            if (types.Take(from, used, pieces.Exists(at => laid.Pieces[at].Imports) ? GroundFiles(from) : null) is { Count: > 0 } left)
            {
                notes.Add(Texts.Get("newMap.otherFiles", ("map", NameOf(from)), ("files", string.Join(", ", left))));
            }
        }

        return [.. clips.Select((clip, at) => clip.As(type => types.Of(maps[at], type, turns[at])))];
    }

    // The names of the files that the pieces of a map need of its own.
    private IEnumerable<string> NamesIn(OpenMap from, LaidPieces laid) => GroundFiles(from).Concat(
        Enumerable.Range(0, laid.Maps.Count).Where(at => laid.Maps[at] == from)
            .SelectMany(at => laid.Layout.Pieces[at].Clip.Where(place => laid.Layout.Shows(at, place / GroundRules.TileSize)).Types).Distinct()
            .SelectMany(type => FilesOf(from.Part<ObjectsPart>(), type)));

    // Puts the things down, and gives how many had no room. Those of the top piece first, so that a thing of one below that stands in one of
    // its own goes.
    private static int PutThings(TerrainEdit edit, PieceLayout layout, List<TerrainClip> clips)
    {
        var ground = edit.State.NeedGround().Terrain;
        var first = new Vector2(ground.Left, ground.Bottom);
        return Enumerable.Range(0, clips.Count).Reverse()
            .Sum(at => clips[at].PutThings(edit, first + (layout.MiddleOf(at) * GroundRules.TileSize)));
    }

    // Gives the open map, which has its new size, the ground of the pieces that lie over it, and has what stands on it follow.
    private static HashSet<(int Column, int Row)> LayOver(TerrainEdit edit, LaidPieces laid)
    {
        var (ground, before) = (edit.State.NeedGround(), edit.State.Grid!);
        var first = new Vector2(ground.Terrain.Left, ground.Terrain.Bottom);
        var composite = CompositeGround.Of(laid.Layout, edit.State, ground.Terrain.Tileset, first, laid.Blend);
        var shadows = composite.Shadows();
        edit.SetGround(new Ground(composite.Terrain, ground.Cells, ground.Shadows?.Length == shadows.Length ? shadows : ground.Shadows));
        var now = edit.State.Grid!;
        foreach (var (number, thing) in edit.State.Things.All.ToList())
        {
            var at = new Vector2(thing.Position.X, thing.Position.Y);
            if (!ground.Has(at))
            {
                continue;
            }

            if (thing is DoodadData && laid.Layout.IsOver((at - first) / GroundRules.TileSize))
            {
                edit.Set(number, (WidgetData?)null);
            }
            else
            {
                edit.Rise(number, thing, now.GroundAt(at.X, at.Y) - before.GroundAt(at.X, at.Y));
            }
        }

        return composite.Followed;
    }

    private static HashSet<(int Column, int Row)> Lay(TerrainEdit edit, LaidPieces laid, Tileset tileset)
    {
        var layout = laid.Layout;
        var corner = new Vector2(layout.Width, layout.Height) * GroundRules.TileSize / -2f;
        var composite = CompositeGround.Of(layout, edit.State, tileset, corner, laid.Blend);
        var terrain = composite.Terrain;
        var cells = new byte[layout.Width * layout.Height * Pathing.CellsAcross * Pathing.CellsAcross];
        edit.SetGround(new Ground(terrain, cells, composite.Shadows()));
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
        foreach (var index in composite.Seams.Where(index => terrain.TerrainTiles[index].IsBlighted).ToList())
        {
            terrain.TerrainTiles[index].IsBlighted = pathing.TakesBlight(index % (layout.Width + 1), index / (layout.Width + 1));
        }

        pathing.All().CopyTo(cells, 0);
        return composite.Followed;
    }

    // The doodads that belong to the cliffs, such as an entrance to a cave, and whether the pathing of their own map has them. Nobody has seen
    // how they lie in a cliff that is turned, so those of such a piece stay behind.
    private static IEnumerable<(SpecialDoodadData Doodad, bool IsInPathing)> SpecialDoodads(LaidPieces laid, int first = 0) =>
        from at in Enumerable.Range(first, laid.Maps.Count - first)
        where laid.Doodads && laid.Pieces[at] is { Mirrored: false } piece && (piece.Turns & 3) == 0
        let state = laid.Maps[at].Part<TerrainPart>().State
        let ground = state.NeedGround()
        let half = new Vector2(ground.Columns - 1, ground.Rows - 1) / 2f
        let inPathing = new PlacedStamps(state.LooksIn(GraphicsMode.Sd)).InPathing(state)
        from doodad in state.SpecialDoodads
        let place = new Vector2(doodad.Position.X, doodad.Position.Y) - half
        where laid.Layout.Shows(at, place)
        let now = laid.Layout.MiddleOf(at) + place
        select (
            new SpecialDoodadData
            {
                TypeId = doodad.TypeId, Variation = doodad.Variation, Position = new System.Drawing.Point((int)now.X, (int)now.Y),
            },
            inPathing.Contains(doodad));

    // The names of the map's own files that its ground is drawn with in the place of the game's: its tiles, its cliffs and its water.
    private IEnumerable<string> GroundFiles(OpenMap from)
    {
        var (imports, state) = (from.Part<ImportsPart>(), from.Part<TerrainPart>().State);
        var own = Pictures.SelectMany(imports.With).Select(file => ImportPath.Of(file.Path).Name).ToList();
        var terrain = state.NeedGround().Terrain;
        List<string> stems =
        [
            .. terrain.TerrainTypes.Select(GameTypes.IdOf).Select(id => $@"{state.Types.OfTile(id, "dir")}\{state.Types.OfTile(id, "file")}"),
            .. TerrainRules.Cliffs.TextureStems(terrain, game),
            Water.Of(terrain, state.Info, game, GraphicsMode.Sd).Texture,
        ];

        // An archive can have some that it does not say the names of.
        return Names(from.Store.IsArchive || imports.With(".mdx").Count > 0, state.CliffsIn(GraphicsMode.Sd).Pieces.Select(piece => piece.Model).Distinct())
            .Concat(Names(from.Store.IsArchive, stems.Where(stem => stem.Length > 1).Select(stem => stem + ".blp")))
            .Concat(own.Where(name => stems.Exists(stem => stem.Length > 1 && name.StartsWith(stem, StringComparison.OrdinalIgnoreCase))));

        static IEnumerable<string> Names(bool any, IEnumerable<string> names) => any ? names : [];
    }

    // What is played on of a map; all of it for one that does not say.
    private static CornerArea PlayableOf(TerrainState state)
    {
        var terrain = state.NeedGround().Terrain;
        var (width, height) = ((int)terrain.Width, (int)terrain.Height);
        return state.Info?.CameraBoundsComplements is { Left: >= 0, Right: >= 0, Bottom: >= 0, Top: >= 0 } margins
            && margins.Left + margins.Right < width && margins.Bottom + margins.Top < height
            ? new CornerArea(margins.Left, margins.Bottom, width - margins.Right, height - margins.Top)
            : new CornerArea(0, 0, width, height);
    }

    // The kind of a doodad's or a destructable's type; null for one that the map does not have.
    private static ObjectKind? KindOf(ObjectsPart objects, string id) => new[] { ObjectKind.Destructable, ObjectKind.Doodad }
        .Cast<ObjectKind?>().FirstOrDefault(kind => objects.Find(kind!.Value, id) != null);

    private static IReadOnlyList<string> FilesOf(ObjectsPart objects, int type) =>
        type.ToRawcode() is var id && KindOf(objects, id) is { } kind ? objects.FilesOf(kind, id) : [];

    // The map of each of some pieces.
    private List<OpenMap> ReadAll(IReadOnlyList<MapPiece> pieces)
    {
        var read = new Dictionary<string, OpenMap>(StringComparer.OrdinalIgnoreCase);
        return [.. pieces.Select(piece => read.TryGetValue(piece.Path, out var known) ? known : read[piece.Path] = Read(piece.Path))];
    }

    private OpenMap Read(string path)
    {
        var map = new OpenMap(MapSubject.StoreAt(path), parts);
        map.Part<TerrainPart>().State.NeedGround();
        return map;
    }

    private static string NameOf(OpenMap map) => Path.GetFileName(Path.TrimEndingDirectorySeparator(map.Store.Path));

    /// <summary>
    /// The types of what is placed, as the new map has them: one that is another one there, be it as a map changes it or has it of its own,
    /// is a custom one there, so that what the map has by its id stays as it is, and two maps can each have their own by one id. One with a
    /// facing of its own is another one in a piece that is turned (<see cref="TurnedTypes"/>).
    /// </summary>
    private sealed class Types(OpenMap map, IGameFiles game)
    {
        private readonly Dictionary<(OpenMap From, int Type, PieceTurn How), int> _types = [];
        private readonly Dictionary<(ObjectKind Kind, string Changes, int? Facing), string> _taken = [];

        /// <summary>A type's id in the new map.</summary>
        public int Of(OpenMap from, int type, PieceTurn how) => _types.GetValueOrDefault((from, type, how), type);

        /// <summary>Takes some types of a map, each as it is in a piece, and all files that they and its ground name.</summary>
        /// <param name="from">The map.</param>
        /// <param name="types">The types.</param>
        /// <param name="files">The names of the files that its ground is shown with; null where no file comes along.</param>
        /// <returns>The paths of the files that could not come along.</returns>
        public IReadOnlyList<string> Take(OpenMap from, IReadOnlyList<(int Type, PieceTurn How)> types, IEnumerable<string>? files)
        {
            var (theirs, ours) = (from.Part<ObjectsPart>(), map.Part<ObjectsPart>());
            var turned = new TurnedTypes(from.Part<TerrainPart>().State.LooksIn(GraphicsMode.Sd));
            var known = (
                from used in types
                let id = used.Type.ToRawcode()
                let kind = KindOf(theirs, id)
                where kind != null
                let now = turned.Of(kind.Value, id, used.How)
                select (Used: used, now.Id, now.Facing, Kind: kind.Value)).ToList();
            var left = files == null ? []
                : BroughtFiles.Bring(from, map, files.Concat(known.SelectMany(each => theirs.FilesOf(each.Kind, each.Id))), game);

            // The files come first: a type names them by what they are called then.
            foreach (var (used, id, facing, kind) in known)
            {
                var changes = theirs.ChangesOf(kind, id);
                var taken = id;
                if ((changes != ours.ChangesOf(kind, id) || facing != null) && !_taken.TryGetValue((kind, changes ?? id, facing), out taken))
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
