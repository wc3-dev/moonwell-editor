using System.Buffers;
using System.Globalization;
using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Light;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Audio;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Script;
using War3Net.Build.Widget;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The open map's terrain and what is placed on it. It reads its files when they are first asked for, and holds them from the
/// first edit on: until then a save of the objects goes through though World Editor saved the terrain meanwhile.
/// </summary>
public sealed partial class TerrainPart : IMapPart
{
    // The imported files that the minimap's picture can change with: models, their textures, and those of the ground.
    private static readonly string[] Pictured = [".mdx", ".mdl", ".blp", ".dds", ".tga"];

    // The files that say whether the map is a melee map.
    private static readonly string[] Counting = [MapEnvironment.FileName, MapDoodads.FileName, MapUnits.FileName];

    private readonly OpenMap _map;
    private readonly IGameFiles _game;
    private readonly Lazy<TerrainFiles> _files;
    private readonly Lazy<TerrainState> _state;
    private readonly Lazy<TerrainOutputs> _outputs;

    // What was made to be drawn, by the graphics mode, and the versions of the map's other parts it was made of. An edit of the
    // terrain drops them all.
    private readonly Dictionary<GraphicsMode, ((int Objects, int Imports, int Strings, int Light) Of, Drawing Drawing)> _drawings = [];
    private bool _held;

    // The minimap that was made for a save, and the one the map has without it.
    private (MinimapFiles Made, MinimapFiles? Before)? _kept;

    // The minimap on disk, and what the one that the map was opened with was made of. Both are known once the terrain is held.
    private MinimapFiles? _savedMinimap;
    private string? _opened;

    // How what is placed and the light looked when the last picture was made, which says itself what ground it is of.
    private (object Looks, MapInfo? Info)? _pictured;

    // Whether the picture on disk is of an older map, as the last save had to go on without another; and whether the save being made does.
    private bool _pictureOwed;
    private bool _owes;

    // Another one with each edit of another part that changes how the ground or what is placed looks, and the one of the last save.
    private object _looks = new();
    private object _savedLooks;
    private MapInfo? _savedInfo;

    // What there was before the edit of another part that is being made. Null when that changes nothing here.
    private (PlacedTypes Types, IReadOnlyList<string> Pictures)? _before;
    private bool _picturesChanged;

    /// <summary>The terrain of a map, not read yet.</summary>
    public TerrainPart(OpenMap map, IGameFiles game)
    {
        _map = map;
        _game = game;
        _files = new Lazy<TerrainFiles>(() => TerrainFiles.Read(map.Store));
        _state = new Lazy<TerrainState>(() =>
        {
            var objects = map.Part<ObjectsPart>();
            // Versions only go up, over all the parts.
            return new TerrainState(
                _files.Value,
                game,
                objects,
                () => Math.Max(Math.Max(map.VersionOf(objects), map.VersionOf(map.Strings)), map.ImportsVersion),
                () => map.ImportsVersion,
                ReadOnly,
                Sounds,
                Named);
        });
        _outputs = new Lazy<TerrainOutputs>(() => new TerrainOutputs(_files.Value, _state.Value));
        Strokes = new Strokes(this);
        _savedLooks = _looks;
    }

    /// <inheritdoc/>
    public string Name => "terrain";

    /// <summary>None: the scene says what of its files could not be read (<see cref="Scene.Problems"/>).</summary>
    public IReadOnlyList<string> Problems => [];

    /// <summary>The terrain as it is now.</summary>
    internal TerrainState State => _state.Value;

    /// <summary>The strokes of the tools for the ground.</summary>
    internal Strokes Strokes { get; }

    /// <summary>What has changed it since the map was opened.</summary>
    internal TerrainLog Log { get; } = new();

    /// <summary>
    /// 1 when any of its files would be another one than on disk, else 0. What of the map's info are its settings is not the terrain's
    /// (<see cref="SettingsDiffer"/>).
    /// </summary>
    public int Changes() => (_held && _outputs.Value.Differ()) || InfoDiffers(WithTerrainOf) ? 1 : 0;

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        // Doodads that were put right when they were read are saved so with whatever else is, and the marks for the types edited since.
        if (!_held && _state.IsValueCreated && (State.Mended || LooksDiffer) && OtherOnDisk(save.Before) == null)
        {
            Hold();
        }

        if (_held)
        {
            // The page makes the picture, but where the marks are takes no page.
            if (State.Minimap is { } minimap && Minimap.CanMake(State) && ReadOnly(MapPreviewIcons.FileName) == null && ShownDiffer)
            {
                Keep(Minimap.Marked(State, minimap));
            }

            _outputs.Value.Write(save);
        }

        _owes = _state.IsValueCreated && !IsPictured && MinimapIsOld();
    }

    /// <summary>Units of players, and a start location where no town can stand.</summary>
    /// <inheritdoc/>
    public IReadOnlyList<string>? AgainstMelee()
    {
        if (State.Ground?.Cells == null || Counting.Any(_files.Value.Unreadable.ContainsKey))
        {
            return null;
        }

        var units = State.Things.All.Values.OfType<UnitData>().ToList();
        var against = new List<string>();
        if (units.Any(unit => !unit.IsStart() && !unit.IsItem() && UnitOwner.Of(unit) < PlayerRules.NeutralHostile))
        {
            against.Add(Texts.Get("melee.playerUnits"));
        }

        if (!TownRoom.AtAll(State, units.Where(unit => unit.IsStart())))
        {
            against.Add(Texts.Get("melee.noRoom"));
        }

        return against;
    }

    /// <inheritdoc/>
    public void Saved()
    {
        if (_held)
        {
            _outputs.Value.Saved();
            _kept = null;
            _savedMinimap = State.Minimap;
            _savedInfo = State.Info;
        }

        _savedLooks = _looks;
        _pictureOwed = _owes;
    }

    /// <summary>Takes over whether the picture that was saved is of an older map.</summary>
    /// <inheritdoc/>
    public void TakeOver(IMapPart from)
    {
        if (from is TerrainPart terrain)
        {
            _pictureOwed = terrain._owes;
        }
    }

    /// <inheritdoc/>
    public byte[]? Now(string name) => _held ? _outputs.Value.Edited(name) : null;

    /// <summary>Has the regions that play a sound follow its name.</summary>
    /// <inheritdoc/>
    public void Follow(Edit edit, IReadOnlyDictionary<string, string> names) =>
        ChangeRegionSounds(edit, names.Keys, sound => names.GetValueOrDefault(sound, sound));

    /// <summary>Has the regions that play a sound play none.</summary>
    /// <inheritdoc/>
    public void Forget(Edit edit, IReadOnlySet<string> names) =>
        ChangeRegionSounds(edit, names, sound => names.Contains(sound) ? "" : sound);

    /// <summary>What the map's info names: the pictures or models on the loading screen and on the one before a campaign's map.</summary>
    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses()
    {
        var info = InfoNow();
        return
            from screen in new[]
            {
                (Path: info?.LoadingScreenPath, Name: Texts.Get("terrain.loadingScreen")),
                (Path: info?.PrologueScreenPath, Name: Texts.Get("terrain.prologueScreen")),
            }
            where !string.IsNullOrEmpty(screen.Path)
            select new FileUse(FileUser.Screen, screen.Path, screen.Name);
    }

    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        _picturesChanged |= _before?.Pictures.Any(files.IsOther) == true;

        // The info is all this needs: with it the whole terrain is read, so not before it has to be.
        if (!files.Moved || InfoNow() is not { } now || (Moved(now.LoadingScreenPath) ?? Moved(now.PrologueScreenPath)) == null)
        {
            return;
        }

        try
        {
            Join(edit, terrain => terrain.SetInfo(info =>
            {
                info.LoadingScreenPath = Moved(info.LoadingScreenPath) ?? info.LoadingScreenPath;
                info.PrologueScreenPath = Moved(info.PrologueScreenPath) ?? info.PrologueScreenPath;
            }));
        }
        catch (RefusedException)
        {
            // It stays, and what the user is told names it.
        }

        string? Moved(string? path) => path == null ? null : files.Renamed(path);
    }

    /// <summary>
    /// Notes what the terrain has of the types of what is placed, which an edit of the objects or of the files that they name can change.
    /// </summary>
    /// <inheritdoc/>
    public void Before(IMapPart part, EditedObject? about)
    {
        (_before, _picturesChanged) = (null, false);
        var asks = part is IMapImports
            || (part is ObjectsPart && about is null or { Kind: ObjectKind.Unit or ObjectKind.Doodad or ObjectKind.Destructable });
        if (!asks)
        {
            return;
        }

        try
        {
            _before = (new PlacedTypes(State, about), part is IMapImports ? Pictures() : []);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Whatever is wrong with the terrain, the page is told when it asks, and the objects can be edited all the same.
        }
    }

    /// <summary>
    /// Has the pathing follow the types of what is placed, so that the map's file has what the types say, puts what has another pathing
    /// picture on the grid of that, and notes whether the minimap looks another way since.
    /// </summary>
    /// <inheritdoc/>
    public void After(Edit edit, IMapPart part, EditedObject? about)
    {
        if (part is LightPart)
        {
            LooksChanged(edit);
        }

        if (part is ObjectsPart && (about is null || TerrainState.ExpansionKinds.Contains(about.Kind)))
        {
            Expand(edit);
        }

        if (_before is not var (types, pictures))
        {
            return;
        }

        _before = null;
        State.TypesChanged();
        try
        {
            var now = new PlacedTypes(State, about);
            if (_picturesChanged || !types.LooksAs(now) || (part is IMapImports && !pictures.SequenceEqual(Pictures())))
            {
                LooksChanged(edit);
            }

            if (types.Without(now).Concat(now.Without(types)).ToList() is { Count: > 0 } stamps && State.Ground?.Cells != null)
            {
                Join(edit, terrain =>
                {
                    terrain.Repath(stamps);
                    ThingEdits.ToGrid(terrain, now.Changed(types));
                });
            }
        }
        catch (RefusedException)
        {
            // The pathing's file cannot be written or is another one on disk: it stays as it is, as the terrain does then.
        }
        finally
        {
            // What was looked up here is of a state that has no number of its own yet.
            State.TypesChanged();
        }
    }

    /// <summary>Makes an edit (see <see cref="TerrainEdit"/>).</summary>
    /// <param name="make">Makes it.</param>
    /// <param name="joins">What it has in common with the edits it goes on with (see <see cref="OpenMap.Do"/>).</param>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.ChangedOnDisk"/>: the terrain is another one on disk than the one that shows; else what
    /// <paramref name="make"/> refuses.
    /// </exception>
    internal void Do(Action<TerrainEdit> make, object? joins = null)
    {
        Hold();
        _map.Do(
            this,
            edit =>
            {
                if (TerrainEdit.Make(State, make) is { } step)
                {
                    Take(edit, step);
                    if (Renamed(step) is { Count: > 0 } names)
                    {
                        _map.Renamed(edit, names);
                    }
                }
            },
            joins);
    }

    /// <summary>Makes an edit that gives something back.</summary>
    /// <inheritdoc cref="Do(Action{TerrainEdit}, object?)"/>
    internal T Do<T>(Func<TerrainEdit, T> make, object? joins = null)
    {
        var made = default(T);
        Do(edit => { made = make(edit); }, joins);
        return made!;
    }

    /// <summary>
    /// Puts a copy down (<see cref="TerrainClip.Paste"/>), and in the same edit takes the things off the map that its ground is barred to,
    /// be they the copy's own.
    /// </summary>
    internal IReadOnlyList<int> Paste(TerrainClip clip, PasteArgs args)
    {
        var joins = new object();
        TerrainEdit? made = null;
        var numbers = Do(edit => clip.Paste(made = edit, args), joins);
        var barred = BarredGround.On(State, made!.Remade).ToList();
        if (numbers.Count > 0 && args.Parts is not { Tiles: false, Heights: false, Cliffs: false, Water: false })
        {
            // A copy whose ground came along skipped the barred check while putting things down; catch any whose tile kept its pathing.
            // Check without the pasted doodads' own cells so they neither hide a cliff nor bar themselves from plain ground.
            var already = barred.ToHashSet();
            barred.AddRange(BarredGround.Pasted(State, numbers.ToHashSet(), numbers.Where(number => !already.Contains(number))));
        }

        if (barred.Count > 0)
        {
            Do(edit => ThingEdits.Remove(edit, new ThingsArgs(barred)), joins);
        }

        return [.. numbers.Except(barred)];
    }

    /// <summary>
    /// Whether a save is to have a new picture for the minimap first, as each of World Editor's has: the ground or what is placed on
    /// it is not as on disk or looks another way since, the last save went without a picture, or the picture that the user made is of
    /// another ground. Not when the map's author imported a picture for it, when one of its files cannot be written, or when one that it
    /// is made from cannot be read.
    /// </summary>
    internal bool MinimapIsOld() => (_pictureOwed || ShownDiffer || (_held && State.Minimap != _savedMinimap && !IsOfNow(State.Minimap)))
        && Minimap.CanMake(State) && ReadOnly(TerrainFiles.MinimapName) == null && ReadOnly(MapPreviewIcons.FileName) == null
        && !ImportList.Paths(_map.Read(ImportList.FileName)).Contains(TerrainFiles.MinimapName, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gives the map a picture for its minimap that the next save writes. It is no edit: undo has nothing to take back. When that save
    /// does not come, the picture goes once the map is as on disk again, and none is kept while it is.
    /// </summary>
    /// <exception cref="RefusedException">As in <see cref="Do"/>, and what <see cref="Minimap.Of"/> refuses.</exception>
    internal void KeepMinimap(SetMinimapArgs args)
    {
        Hold();
        var made = Minimap.Of(State, args);
        if (MinimapIsOld())
        {
            Keep(made with { Of = _outputs.Value.ShownNow() });
            _pictured = (_looks, State.Info);
        }
    }

    /// <summary>What the tools for the ground offer, where the map is shown in the graphics mode chosen.</summary>
    internal Palette Palette(GraphicsMode chosen) => State.Types.For(State.NeedGround().Terrain, Shown(chosen));

    /// <summary>
    /// What the page draws the map from in the graphics mode chosen. It is made once, and again only when the map is another one
    /// since, so it can be made before the page asks for it.
    /// </summary>
    internal Drawing Drawn(GraphicsMode chosen)
    {
        var mode = Shown(chosen);
        var now = (
            _map.VersionOf(_map.Part<ObjectsPart>()), _map.ImportsVersion, _map.VersionOf(_map.Strings), _map.VersionOf(_map.Part<LightPart>()));
        if (!_drawings.TryGetValue(mode, out var made) || made.Of != now)
        {
            made = _drawings[mode] = (now, Draw(mode));
        }

        return made.Drawing;
    }

    /// <summary>
    /// Makes what the page will ask for once it draws the map in the graphics mode chosen. Whatever goes wrong, the page is told
    /// when it asks.
    /// </summary>
    public void DrawAhead(GraphicsMode chosen)
    {
        try
        {
            Drawn(chosen);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // As above.
        }
    }

    /// <summary>What lights the map at an hour of the day, where it is shown in the graphics mode chosen.</summary>
    internal SceneLights Lights(GraphicsMode chosen, float hour) => State.Ground is { } ground
        ? DayLights.Of(ground.Terrain, State.Info, _game, Shown(chosen), Math.Clamp(hour, 0, LightDay.Hours), OwnLights)
        : new SceneLights(DayLights.Default, DayLights.Default);

    /// <summary>The placed things as they look where the map is shown in the graphics mode chosen.</summary>
    internal IReadOnlyList<PlacedThing> Things(GraphicsMode chosen) => AllOf(Placed(Shown(chosen)));

    /// <summary>What the page needs of a type to place it.</summary>
    internal PlaceType PlaceType(PlaceTypeArgs args) => Terrain.PlaceType.Of(State, Shown(args.Mode), args);

    /// <summary>The players a unit can belong to.</summary>
    internal IReadOnlyList<PlacePlayer> Players() => PlacePlayer.Of(State, _map.Strings.Shown);

    /// <summary>The properties of a placed thing.</summary>
    internal ThingProperties Properties(int number) => Terrain.Properties.Of(State, number, State.Need(number));

    /// <summary>What some placed things have in common. Those that are gone from the map are left out.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoThing"/>: all of them are gone.</exception>
    internal SharedProperties Shared(IReadOnlyList<int> numbers)
    {
        var there = numbers.Where(State.Things.All.ContainsKey).ToList();
        var asked = there.Count > 0 ? there : [.. numbers.Take(1)];
        var types = State.Placing;
        return SharedProperties.Of([.. asked.Select(number => (Properties(number), types.ValuesOf(State.Need(number))))]);
    }

    /// <summary>What the map's tileset is made of, where the map is shown in the graphics mode chosen.</summary>
    internal TilesetView TilesetOf(GraphicsMode chosen) => WholeGround.TilesetOf(State, Shown(chosen));

    /// <summary>What was copied, as it would look on this map in the graphics mode chosen.</summary>
    internal ClipView Clip(TerrainClip clip, GraphicsMode chosen) => clip.Shown(State, Shown(chosen));

    /// <summary>
    /// The names of the map's sounds, one of which a region can play; none when their file cannot be read. Music is not among
    /// them: the script has it as a text, not as a sound.
    /// </summary>
    internal IReadOnlyList<string> Sounds()
    {
        try
        {
            if (_map.Now(MapSounds.FileName) is { } bytes)
            {
                using var reader = new BinaryReader(new MemoryStream(bytes));
                return [.. reader.ReadMapSounds().Sounds.Where(sound => !sound.Flags.HasFlag(SoundFlags.Music)).Select(sound => sound.Name)];
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw. The sounds belong to another part of the editor, which says so.
        }

        return [];
    }

    // The creation numbers in the names of placed things that the map's triggers and its script have, as they are on disk: whatever they
    // came to name since was on the map then.
    private IReadOnlySet<int> Named()
    {
        var texts =
            from file in (IEnumerable<string>)[MapTriggers.FileName, MapCustomTextTriggers.FileName, .. ScriptFile.Names]
            where _map.Store.IsArchive || !file.Contains('\\')
            select MissingFiles.OrNull(() => _map.Store.Read(file)) is { } bytes ? Encoding.Latin1.GetString(bytes) : "";
        return texts.SelectMany(TriggerNames.PlacedIn)
            .Select(name => int.TryParse(name.AsSpan(name.LastIndexOf('_') + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1)
            .ToHashSet();
    }

    /// <summary>What has changed since one of the changes, by its number, and what to draw where that is a whole scene.</summary>
    internal (TerrainChanges Changes, Drawing? Drawing) Since(int number, GraphicsMode chosen)
    {
        var steps = Log.Since(number);
        var drawing = steps == null || steps.Any(step => step.Ground != null || step.ChangesLook) ? Drawn(chosen) : null;
        return (TerrainChanges.Of(State, steps ?? [], drawing?.Scene, Shown(chosen), Log.Number), drawing);
    }

    /// <summary>The bytes of its pathing.</summary>
    internal byte[] Pathing() => PathingBytes.Write(State.Ground);

    private OwnLights OwnLights => _map.Part<LightPart>().Models;

    private Drawing Draw(GraphicsMode mode)
    {
        // Of a file that is there but cannot be read, the problems say so already.
        var none = State.Ground == null && !_files.Value.Unreadable.ContainsKey(MapEnvironment.FileName);
        var stays = State.Ground?.Cells == null ? [] : State.PathingLacks;
        IReadOnlyList<string> problems =
        [
            .. _files.Value.Problems,
            .. none ? [Texts.Get("terrain.none")] : Array.Empty<string>(),
            .. stays.Count > 0 ? [Texts.Get("terrain.pathingStays", ("files", string.Join(", ", stays)))] : Array.Empty<string>(),
        ];

        // The things and the ground take about as long, so both are made at once. What each needs of the state is not the
        // other's: the ground takes the types' looks only once it has waited for the shadows.
        var placed = Placed(mode);
        var things = Task.Run(() => AllOf(placed));
        try
        {
            var (scene, ground) = Terrain.Scene.Of(State, problems, _game, mode, Log.Number, OwnLights, () =>
            {
                things.GetAwaiter().GetResult();
                return placed.Cast;
            });
            var all = things.GetAwaiter().GetResult();
            // They are the map's no more, so they can be written while the map is worked on.
            return new Drawing(scene, ground, Task.Run(() => ThingTable.Of(all).ToBytes()));
        }
        finally
        {
            // No edit may come while they are still made.
            Task.WaitAny(things);
        }
    }

    private PlacedThings Placed(GraphicsMode mode) => new(State.LooksIn(mode), State.Grid, State.Ground?.Cells);

    private List<PlacedThing> AllOf(PlacedThings placed) => [.. State.Things.All.Select(thing => placed.Of(thing.Key, thing.Value))];

    // Gives regions other sounds in an edit of another part. To read the terrain takes a while on a large map, so not without need.
    private void ChangeRegionSounds(Edit edit, IEnumerable<string> names, Func<string, string> change)
    {
        var sounds = names.Where(name => name.StartsWith(TriggerNames.SoundPrefix, StringComparison.Ordinal)).ToArray();
        if (sounds.Length == 0
            || _map.IsDamaged(MapRegions.FileName)
            || _map.Now(MapRegions.FileName) is not { } bytes
            || !Encoding.Latin1.GetString(bytes).AsSpan().ContainsAny(SearchValues.Create(sounds, StringComparison.Ordinal)))
        {
            return;
        }

        Join(edit, terrain => MarkEdits.ChangeSounds(terrain, change));
    }

    // Has the map marked as one that needs the expansion once its objects do, which follows from any edit.
    private void Expand(Edit edit)
    {
        if (InfoNow()?.MapFlags.HasFlag(MapFlags.RequiresExpansion) != false || !State.ObjectsNeedExpansion)
        {
            return;
        }

        try
        {
            Join(edit, _ => { });
        }
        catch (RefusedException)
        {
            // The terrain is another one on disk. It stays without the mark, as the objects can be edited all the same.
        }
    }

    // Makes an edit of the terrain a part of another part's.
    private void Join(Edit edit, Action<TerrainEdit> make)
    {
        Hold();
        if (TerrainEdit.Make(State, make) is { } step)
        {
            Take(edit, step);
            edit.Touch(this);
        }
    }

    // Makes a step that was just taken a part of an edit.
    private void Take(Edit edit, TerrainStep step)
    {
        Note(step);
        if (step.Minimap is { After: { } made } minimap)
        {
            step.Minimap = minimap with { After = State.Minimap = made with { Of = _outputs.Value.ShownNow() } };
            _pictured = (_looks, State.Info);
        }

        edit.Did(() => Put(step, true), () => Put(step, false));
        FitMinimap();
    }

    // The mode the map is shown in to a player who chose one.
    private GraphicsMode Shown(GraphicsMode chosen) => MapModes.Shown(State.Info, chosen);

    // The map's info as it is now, without the rest of the terrain. Null when there is none that can be read.
    private MapInfo? InfoNow()
    {
        try
        {
            return _state.IsValueCreated ? State.Info : InfoFile.Read(_map.Store.Read(MapInfo.FileName));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The scene says so.
            return null;
        }
    }

    // From now on a save is refused once a file is another one on disk; and it may be one already.
    private void Hold()
    {
        if (!_held && OtherOnDisk(_map.ReadToEdit) is { } name)
        {
            throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("terrain.changedOnDisk", ("name", name)));
        }

        if (!_held)
        {
            _held = true;
            (_savedMinimap, _savedInfo, _opened) = (State.Minimap, State.Info, _outputs.Value.ShownNow());
        }
    }

    // The first of its files that is another one on disk than the one that was read; null when none is.
    private string? OtherOnDisk(Func<string, byte[]?> read) => TerrainFiles.Names.FirstOrDefault(name =>
        !_files.Value.Unreadable.ContainsKey(name) && !_outputs.Value.Knows(name, read(name)));

    private void Keep(MinimapFiles minimap)
    {
        if (minimap != State.Minimap)
        {
            _kept = (minimap, IsKept ? _kept!.Value.Before : State.Minimap);
            Show(minimap);
        }
    }

    // Whether the minimap is one that was made for a save, and no edit.
    private bool IsKept => _kept is { } kept && ReferenceEquals(kept.Made, State.Minimap);

    private void Show(MinimapFiles? minimap)
    {
        _outputs.Value.Changed(new TerrainStep(0) { Minimap = new(State.Minimap, minimap) });
        State.Minimap = minimap;
    }

    private void Put(TerrainStep step, bool after)
    {
        State.Put(step, after);
        Note(step);
        FitMinimap();
    }

    // Once the map is as on disk no save makes another minimap, so it has to be the right one by itself.
    private void FitMinimap()
    {
        if ((State.Minimap == _savedMinimap && !IsKept) || ShownDiffer)
        {
            return;
        }

        // The save it was made for did not come: the map's own is right again.
        if (IsKept)
        {
            Show(_kept!.Value.Before);
            _kept = null;
        }

        // One that an undo or a redo brought back is of the ground that there was when the user made it. The last save has a later one.
        if (_savedMinimap != null && State.Minimap != _savedMinimap && !IsOfNow(State.Minimap))
        {
            Show(_savedMinimap);
        }
    }

    private bool IsOfNow(MinimapFiles? minimap) => minimap != null && (minimap.Of ?? _opened) == _outputs.Value.ShownNow();

    // Whether the minimap's picture was made of the map as it looks now.
    private bool IsPictured => _pictured is var (looks, info) && looks == _looks && SameLight(State.Info, info) && IsOfNow(State.Minimap);

    // Whether the ground or what is placed on it looks another way than when the map was saved.
    private bool ShownDiffer => (_held && _outputs.Value.ShownDiffer()) || LooksDiffer;

    private bool LooksDiffer => _looks != _savedLooks || (_held && !SameLight(State.Info, _savedInfo));

    // Whether the ground and the water look the same with two infos.
    private bool SameLight(MapInfo? one, MapInfo? other) => one == other || (one?.LightEnvironment == other?.LightEnvironment
        && (State.Ground is not { Terrain: var terrain }
            || Water.Of(terrain, one, _game, GraphicsMode.De) == Water.Of(terrain, other, _game, GraphicsMode.De)));

    // Notes an edit of another part after which the map looks another way, also for when it is undone and made again.
    private void LooksChanged(Edit edit)
    {
        var (before, now) = (_looks, new object());
        _looks = now;
        edit.Did(() => Show(now), () => Show(before));

        void Show(object looks)
        {
            _looks = looks;
            if (_held)
            {
                FitMinimap();
            }
        }
    }

    private IReadOnlyList<string> Pictures() => [.. Pictured.SelectMany(_map.ImportsWith)];

    private void Note(TerrainStep step)
    {
        _outputs.Value.Changed(step);
        Log.Add(step);
        _drawings.Clear();
    }

    // The names in the script of what a step renamed or gave another type, by those before. A name that something else on the map
    // has too stays that one's.
    private Dictionary<string, string> Renamed(TerrainStep step)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        Add(step.Regions.Values, State.Regions, region => TriggerNames.Region(region.Name));
        Add(step.Cameras.Values, State.Cameras, camera => TriggerNames.Camera(camera.Name));
        Add(step.Things.Values.Where(swap => swap.Before?.TypeId != swap.After?.TypeId), State.Things, State.Placing.ScriptNameOf);
        return names;

        void Add<T>(IEnumerable<Swap<T?>> changed, Numbered<T> all, Func<T, string?> nameOf)
            where T : class
        {
            var renamed = changed.Where(swap => swap is ({ } before, { } after) && nameOf(before) != nameOf(after)).ToList();
            var others = renamed.Count == 0 ? [] : all.All.Values.Select(nameOf).ToHashSet();
            foreach (var (before, after) in renamed)
            {
                if (nameOf(before!) is { } was && nameOf(after!) is { } now && !others.Contains(was))
                {
                    names[was] = now;
                }
            }
        }
    }

    private string? ReadOnly(string name) =>
        _files.Value.Unreadable.GetValueOrDefault(name) ?? _map.Store.WriteProblem(name) ?? _files.Value.Lossy(name);
}
