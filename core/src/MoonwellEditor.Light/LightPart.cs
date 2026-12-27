using Moonwell.MapFiles;
using Moonwell.ModelFiles;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Extensions;
using War3Net.Build.Import;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Light;

/// <summary>
/// The lights the open map has of its own (<see cref="MapLights"/>): <c>war3map.w3l</c>, which names them, and a model of each, which the
/// map lists among its imports. It reads them when they are first asked for, and holds them from the first edit on. The map's
/// script names them too, which is written again when their file changes.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="game">The game's files, for its own lights.</param>
public sealed class LightPart(OpenMap map, IGameFiles game) : IMapPart
{
    // As World Editor lists a light it has just made: 21, and 29 from its next save on.
    private const ImportedFileFlags Listed = ImportedFileFlags.UNK1 | ImportedFileFlags.UNK4 | ImportedFileFlags.UNK16;

    // The files as they were read, by their names.
    private readonly Dictionary<string, byte[]?> _read = new(StringComparer.OrdinalIgnoreCase);

    // The models that a save put where the map had no file. They go again once no light names them.
    private readonly HashSet<string> _brought = new(StringComparer.OrdinalIgnoreCase);

    // What the edit of another part that is being made did to files.
    private readonly List<FileChanges> _followed = [];
    private MapLights? _now;
    private MapLights _saved = MapLights.None;
    private string? _unreadable;
    private bool _held;

    /// <inheritdoc/>
    public string Name => "light";

    /// <summary>None: what the page shows of a light says what is wrong with it (<see cref="LightView.Problem"/>).</summary>
    public IReadOnlyList<string> Problems => [];

    /// <summary>The models of the map's own lights, for the scene. One that the map names and does not have lights nothing.</summary>
    public OwnLights Models
    {
        get
        {
            byte[]? ModelOf(OwnLight light) => light.On ? light.Model ?? [] : null;
            return new OwnLights(ModelOf(Now.Terrain), ModelOf(Now.Units));
        }
    }

    /// <summary>The lights as they are now.</summary>
    internal MapLights Now => _now ??= ReadFiles();

    /// <summary>How many of the two lights are others than on disk.</summary>
    public int Changes() => _held ? Now.All.Zip(_saved.All).Count(pair => !pair.First.IsSame(pair.Second)) : 0;

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        if (!_held)
        {
            return;
        }

        // The imported files are in the save already. One that is among them is theirs to take away.
        _brought.RemoveWhere(save.Changed);
        foreach (var light in Now.All.Where(light => light.Model != null && light.Path.Length > 0))
        {
            // It is held from now on, as those are that the map was opened with.
            var path = ImportList.Normal(light.Path);
            if (map.Read(path) == null && !save.Changed(path))
            {
                _brought.Add(path);
            }

            save.Put(path, light.Model!);
        }

        // An undo leaves a light without the model that a save has written, also when that save failed after it.
        var gone = _brought.Except(Now.All.Select(light => ImportList.Normal(light.Path)), StringComparer.OrdinalIgnoreCase).ToList();
        gone.ForEach(save.Remove);

        var file = save.Before(LightFile.FileName);
        if (file != null || Changes() > 0)
        {
            save.Put(LightFile.FileName, Now.FileFrom(file, Now != _saved));
        }

        // The map works without its list of imports, so it can stay as it is.
        if (map.Store.WriteProblem(ImportList.FileName) != null)
        {
            return;
        }

        // A model in a folder can be there for something else, so it stays in the list as it stays in the map.
        var on = Now.All.Where(light => light.On).Select(light => ImportList.Normal(light.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var off = _saved.All.Where(light => light.On && IsInRoot(light.Path) && !on.Contains(light.Path)).Select(light => light.Path);
        foreach (var path in off.Concat(gone))
        {
            Put(ImportList.Without(save.Read(ImportList.FileName), path));
        }

        foreach (var path in on)
        {
            Put(ImportList.With(save.Read(ImportList.FileName), path, Listed));
        }

        void Put(byte[]? list)
        {
            if (list != null)
            {
                save.Put(ImportList.FileName, list);
            }
        }
    }

    /// <inheritdoc/>
    public void Saved()
    {
        if (_held)
        {
            _saved = Now;
        }
    }

    /// <summary>The model of a light that is another one than on disk: until a save, no other part has it.</summary>
    /// <inheritdoc/>
    byte[]? IMapPart.Now(string name)
    {
        bool IsIt(OwnLight light) => light.Model != null && ImportList.Normal(light.Path).Equals(name, StringComparison.OrdinalIgnoreCase);
        return _held && Now.All.FirstOrDefault(IsIt) is { } light && !_saved.All.Any(saved => IsIt(saved) && saved.SameModel(light))
            ? light.Model
            : null;
    }

    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses() =>
        from kind in Enum.GetValues<LightKind>()
        let light = Now.Of(kind)
        where light.On && light.Path.Length > 0
        select new FileUse(FileUser.Light, light.Path, kind == LightKind.Terrain ? Texts.Get("light.ofTerrain") : Texts.Get("light.ofUnits"));

    /// <summary>
    /// A light's model can be moved and replaced as any file, also while the light is off. When it goes, or goes where the game has it for
    /// one graphics mode only, there is no such light any more: the map then has the tileset's.
    /// </summary>
    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        _followed.Add(files);
        var before = Now;
        var after = Enum.GetValues<LightKind>().Aggregate(before, (lights, kind) => lights.With(kind, Followed(lights.Of(kind))));
        if (after.All.SequenceEqual(before.All))
        {
            return;
        }

        try
        {
            Hold();
        }
        catch (RefusedException)
        {
            return;
        }

        Put(edit, before, after);
        edit.Touch(this);

        OwnLight Followed(OwnLight light) =>
            light.Path.Length == 0 || !files.IsAt(light.Path) ? light
            : files.Renamed(light.Path) is { } path && Has(path) ? light with { Path = path }
            : Has(light.Path) ? new OwnLight(light.On, light.Path, map.ReadImport(light.Path))
            : OwnLight.None;

        bool Has(string path) => map.ImportsWith(Path.GetExtension(path)).Contains(ImportList.Normal(path), StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public void Before(IMapPart part, EditedObject? about) => _followed.Clear();

    /// <summary>
    /// Says that the lights are others when the edit gave the map another file for the tileset's, which it can have in place of the game's.
    /// </summary>
    /// <inheritdoc/>
    public void After(Edit edit, IMapPart part, EditedObject? about)
    {
        if (_followed.Count > 0 && (IsChanged(DayLights.DataFile) || StockPaths().Any(IsChanged)))
        {
            edit.Touch(this);
        }

        _followed.Clear();

        bool IsChanged(string path) => _followed.Exists(files => files.IsFor(path));

        IEnumerable<string> StockPaths()
        {
            var tileset = TilesetNow();
            return Enum.GetValues<GraphicsMode>()
                .SelectMany(mode => Enum.GetValues<LightKind>().Select(kind => DayLights.StockPath(tileset, kind, game, mode)))
                .OfType<string>()
                .Distinct();
        }
    }

    /// <summary>Both lights as the page shows them: the map's own, or the tileset's in a graphics mode where it has none.</summary>
    internal LightsView Shown(GraphicsMode mode)
    {
        LightView Of(LightKind kind)
        {
            var light = Now.Of(kind);
            if (!light.On)
            {
                return new LightView(false, _unreadable ?? "", LightView.LampsOf(Stock(kind, mode)));
            }

            var lamps = LightView.LampsOf(light.Model is { } bytes ? LightDay.Read(bytes) : null);
            var problem = lamps.Count > 0 ? "" : Texts.Get("light.noModel", ("name", light.Path));
            return new LightView(true, problem, lamps);
        }

        return new LightsView(Of(LightKind.Terrain), Of(LightKind.Units));
    }

    /// <summary>
    /// Turns a light of the map's own on or off. One that was on before gets what it had; another starts from the one that lights the map
    /// in the graphics mode.
    /// </summary>
    internal void Turn(LightKind kind, bool on, GraphicsMode mode) => Do(lights =>
    {
        var light = lights.Of(kind);
        if (light.On == on)
        {
            return lights;
        }

        if (!on)
        {
            return lights.With(kind, light.Before is { } before && !_saved.Of(kind).On ? before : light with { On = false });
        }

        return lights.With(kind, light.Model is { } had && LightDay.Read(had) != null
            ? light with { On = true, Path = PathFor(lights, kind) }
            : new OwnLight(true, PathFor(lights, kind), Written(Stock(kind, mode) ?? throw NoStock()), light));
    });

    /// <summary>Gives the map one of the game's lights to go on from.</summary>
    internal void Start(LightKind kind, string tileset, GraphicsMode mode) =>
        Use(kind, Written(ModelOf(DayLights.Stock(tileset, kind, game, mode)) ?? throw NoStock()));

    /// <summary>Gives the map a light with a model.</summary>
    internal void Use(LightKind kind, byte[] model) => Do(lights => With(lights, kind, model));

    /// <summary>Gives the other light what this one has.</summary>
    internal void Copy(LightKind from) => Do(lights =>
        With(lights, from == LightKind.Terrain ? LightKind.Units : LightKind.Terrain, Need(lights.Of(from))));

    /// <summary>Changes a value of a lamp, and gives what came of it.</summary>
    /// <param name="place">Which one.</param>
    /// <param name="change">Changes it in the model.</param>
    /// <param name="joins">What it has in common with the edits it goes on with (see <see cref="OpenMap.Do"/>).</param>
    internal T Edit<T>(LightPlace place, Func<LightModel, LightValue, T> change, object? joins = null)
    {
        var result = default(T);
        Do(
            lights =>
            {
                var before = Need(lights.Of(place.Kind));
                var model = LightDay.Read(before) ?? throw new RefusedException(
                    LightError.LightFile, Texts.Get("light.noModel", ("name", lights.Of(place.Kind).Path)));
                if (place.Lamp < 0 || place.Lamp >= model.Lights.Count)
                {
                    throw NoPoint();
                }

                result = change(model, LightNumbers.ValueOf(model.Lights[place.Lamp], place.Quality));
                var after = model.Write();
                return after.AsSpan().SequenceEqual(before) ? lights : With(lights, place.Kind, after);
            },
            joins);
        return result!;
    }

    /// <summary>A light's model as it is now: the map's own, else the tileset's.</summary>
    internal LightModel ModelNow(LightKind kind, GraphicsMode mode) =>
        (Now.Of(kind) is { On: true, Model: { } own } ? LightDay.Read(own) : Stock(kind, mode)) ?? throw NoStock();

    /// <summary>Why a value or a point is not there.</summary>
    internal static RefusedException NoPoint() => new(LightError.NoPoint, Texts.Get("light.noPoint"));

    private static RefusedException NoStock() => new(LightError.NoStock, Texts.Get("light.noStock"));

    // A map's light is a text model, as World Editor writes it.
    private static byte[] Written(LightModel model) => model.ConvertTo(LightModelFormat.Mdl).Write();

    private static LightModel? ModelOf(byte[]? bytes) => bytes == null ? null : LightDay.Read(bytes);

    private static byte[] Need(OwnLight light) => light switch
    {
        { On: false } => throw new RefusedException(LightError.Off, Texts.Get("light.off")),
        { Model: { } model } => model,
        _ => throw new RefusedException(LightError.LightFile, Texts.Get("light.noModel", ("name", light.Path))),
    };

    private static MapLights With(MapLights lights, LightKind kind, byte[] model) =>
        lights.With(kind, new OwnLight(true, PathFor(lights, kind), model));

    // The name a light has in the map stays. A new one gets a name like World Editor's, and so does one whose file is also the other
    // light's, be that on or off, or is not in the map's own folder: that one can be there for something else.
    private static string PathFor(MapLights lights, LightKind kind)
    {
        var path = lights.Of(kind).Path;
        var other = lights.Of(kind == LightKind.Terrain ? LightKind.Units : LightKind.Terrain);
        var own = path.Length > 0 && IsInRoot(path)
            && !path.Equals(other.Path, StringComparison.OrdinalIgnoreCase);
        return own ? path : $"{Guid.NewGuid()}.mdl";
    }

    private static bool IsInRoot(string path) => !path.AsSpan().ContainsAny('/', '\\');

    private LightModel? Stock(LightKind kind, GraphicsMode mode) =>
        ModelOf(DayLights.Stock(TilesetNow(), kind, game, mode));

    // The tileset that lights the map, as its script has it.
    private string TilesetNow()
    {
        try
        {
            if (map.Now(MapInfo.FileName) is { } bytes)
            {
                using var reader = new BinaryReader(new MemoryStream(bytes));
                return DayLights.TilesetOf(reader.ReadMapInfo());
            }
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or RefusedException))
        {
            // War3Net throws whatever a broken file makes it throw. The terrain says so.
        }

        return "L";
    }

    private void Do(Func<MapLights, MapLights> make, object? joins = null)
    {
        Hold();
        map.Do(
            this,
            edit =>
            {
                var before = Now;
                var after = make(before);
                if (after != before)
                {
                    Put(edit, before, after);
                }
            },
            joins);
    }

    private void Put(Edit edit, MapLights before, MapLights after)
    {
        _now = after;
        edit.Did(() => _now = after, () => _now = before);
    }

    // From now on a save is refused once a file is another one on disk; and it may be one already.
    private void Hold()
    {
        if (_held)
        {
            return;
        }

        _ = Now;
        if (_unreadable != null)
        {
            throw new RefusedException(LightError.LightFile, _unreadable);
        }

        foreach (var (name, bytes) in _read)
        {
            // A model in a folder of the map stays as it is: the light gets one of its own when it changes.
            if (IsInRoot(name) && map.Store.WriteProblem(name) is { } problem)
            {
                throw new RefusedException(LightError.LightFile, problem);
            }

            if (!map.Read(ImportList.Normal(name)).AsSpan().SequenceEqual(bytes))
            {
                throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("light.changedOnDisk", ("name", name)));
            }
        }

        _held = true;
    }

    private MapLights ReadFiles()
    {
        try
        {
            _saved = MapLights.Read(name => _read[name] = MapFile(name));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // An archive may not give a file it lists.
            _unreadable = Texts.Get("light.unreadable", ("name", LightFile.FileName), ("reason", exception.Message));
        }

        return _saved;
    }

    // The path of a model can have either slash.
    private byte[]? MapFile(string name) => map.Store.ReadImport(name);
}
