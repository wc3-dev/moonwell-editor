using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The map's files that hold its terrain and what is placed on it, as War3Net reads them. A file the map does not have is
/// null and means none of that kind; one that cannot be read is null too, and <paramref name="Unreadable"/> says why.
/// </summary>
/// <param name="Terrain">The ground, <c>war3map.w3e</c>.</param>
/// <param name="Doodads">The doodads and destructables, <c>war3map.doo</c>.</param>
/// <param name="Units">
/// The units, items and start locations, <c>war3mapUnits.doo</c>. The neutral players have their numbers of
/// <see cref="PlayerRules"/>, whatever the file has (see <see cref="InFile"/>).
/// </param>
/// <param name="Regions">The regions, <c>war3map.w3r</c>.</param>
/// <param name="Cameras">The cameras, <c>war3map.w3c</c>.</param>
/// <param name="Info">The map's info, <c>war3map.w3i</c>: its bounds, its fog and its water's tint.</param>
/// <param name="Pathing">Where units can walk, fly and build, <c>war3map.wpm</c>.</param>
/// <param name="Shadows">
/// The shadows World Editor bakes for Classic, <c>war3map.shd</c>, as they are: a byte a quarter tile, 255 in shadow.
/// </param>
/// <param name="Bytes">Every file's bytes, by its name; null for one the map does not have.</param>
/// <param name="Unreadable">
/// The files that could not be read, by their names, each with a text that says why. A pathing file for a map of another size is one.
/// </param>
internal sealed record TerrainFiles(
    MapEnvironment? Terrain,
    MapDoodads? Doodads,
    MapUnits? Units,
    MapRegions? Regions,
    MapCameras? Cameras,
    MapInfo? Info,
    MapPathingMap? Pathing,
    byte[]? Shadows,
    IReadOnlyDictionary<string, byte[]?> Bytes,
    IReadOnlyDictionary<string, string> Unreadable)
{
    /// <summary>The name of the shadows' file.</summary>
    public const string ShadowsName = "war3map.shd";

    /// <summary>The name of the file with the minimap's picture.</summary>
    public const string MinimapName = "war3mapMap.blp";

    /// <summary>The names of all the files, in the order a save writes them.</summary>
    public static readonly IReadOnlyList<string> Names =
    [
        MapEnvironment.FileName, MapPathingMap.FileName, MapInfo.FileName, ShadowsName, MinimapName, MapPreviewIcons.FileName,
        MapDoodads.FileName, MapUnits.FileName, MapRegions.FileName, MapCameras.FileName,
    ];

    // Why the files asked for so far cannot be written, by their names.
    private readonly Dictionary<string, string?> _lossy = [];

    /// <summary>Whether what is placed has a skin in the map's files, as it has since 1.32.</summary>
    public bool Skins => HaveSkins(Doodads, Units, Info);

    /// <summary>Whether a doodad or a destructable has a pitch and a roll in the map's file, as it has since 2.0.4.</summary>
    public bool Tilts => Doodads?.FormatVersion >= MapWidgetsFormatVersion.v12;

    /// <summary>Whether a camera has a local pitch, yaw and roll in the map's files, as it has since 1.31.</summary>
    public bool LocalAngles => Cameras?.UseNewFormat ?? CamerasFile.HasLocalAngles(Info);

    /// <summary>What is wrong with the files, for the user.</summary>
    public IReadOnlyList<string> Problems => [.. Unreadable.Values];

    /// <summary>Whether the file a thing is in has room for a skin of its own.</summary>
    public bool KeepsSkin(WidgetData thing) => (thing is DoodadData ? Doodads?.UseNewFormat : Units?.UseNewFormat) ?? Skins;

    /// <summary>
    /// A unit as the map's file has it. A map from before World Editor 1.29 has 12 players, and the neutral ones right after them:
    /// only its file has those numbers, all else goes by the ones of <see cref="PlayerRules"/>.
    /// </summary>
    public UnitData InFile(UnitData unit)
    {
        var owner = UnitOwner.Of(unit);
        if (Lower(Info) == 0 || !IsNeutral(owner))
        {
            return unit;
        }

        var filed = Copies.Of(unit);
        UnitOwner.Give(filed, owner - Lower(Info));
        return filed;
    }

    /// <summary>
    /// The files in the layout that the map's info asks for now (<see cref="PlacedLayout"/>), for one that got a later format than it was read
    /// with. What they hold is what was read.
    /// </summary>
    public TerrainFiles For(MapInfo? now)
    {
        if (Info == null || now == null)
        {
            return this;
        }

        var (read, asked) = (PlacedLayout.Of(Info), PlacedLayout.Of(now));
        if (read == asked)
        {
            return this;
        }

        var (skins, expansion) = (asked.Skins && !read.Skins, asked.Expansion && !read.Expansion);
        return this with
        {
            Info = now,
            Doodads = skins && Doodads is { } doodads
                ? new MapDoodads(WithSkins(doodads.FormatVersion), MapWidgetsSubVersion.v11, useNewFormat: true)
                {
                    Doodads = doodads.Doodads,
                    SpecialDoodads = doodads.SpecialDoodads,
                    SpecialDoodadVersion = doodads.SpecialDoodadVersion,
                }
                : Doodads,
            Units = (skins || expansion) && Units is { } units
                ? new MapUnits(
                    WithSkins(units.FormatVersion),
                    expansion ? MapWidgetsSubVersion.v11 : units.SubVersion,
                    useNewFormat: skins || (units.FormatVersion < MapWidgetsFormatVersion.v8 ? Skins : units.UseNewFormat))
                {
                    Units = units.Units,
                }
                : Units,
            Cameras = asked.LocalAngles && !read.LocalAngles && Cameras is { } cameras
                ? new MapCameras(cameras.FormatVersion, useNewFormat: true) { Cameras = cameras.Cameras }
                : Cameras,
        };
    }

    /// <summary>
    /// Why a file that was read cannot be written: War3Net would not give it back as it was, such as a name in it that is no UTF-8.
    /// Null for one that it would, as all of World Editor's. It takes a while on a large map, so it is asked for only when the file
    /// is first edited.
    /// </summary>
    public string? Lossy(string name)
    {
        if (!_lossy.TryGetValue(name, out var why))
        {
            why = Bytes.GetValueOrDefault(name) is { } bytes && Rewritten(name, bytes) is { } now && !FileBytes.Same(bytes, now)
                ? Texts.Get("terrain.notExact", ("name", name))
                : null;
            _lossy[name] = why;
        }

        return why;
    }

    /// <summary>Reads the files of a map.</summary>
    public static TerrainFiles Read(IMapStore store)
    {
        var bytes = new Dictionary<string, byte[]?>();
        var unreadable = new Dictionary<string, string>();
        foreach (var name in Names)
        {
            // The archive may not give a file it lists (a protected map's bogus entry).
            bytes[name] = Try(name, () => store.Read(name));
        }

        var info = Parse(MapInfo.FileName, reader => reader.ReadMapInfo());
        var terrain = Parse(MapEnvironment.FileName, reader => reader.ReadMapEnvironment());
        var pathing = Parse(MapPathingMap.FileName, reader => reader.ReadMapPathingMap());
        if (terrain != null && pathing != null && !Fits(pathing, terrain))
        {
            unreadable[MapPathingMap.FileName] = Texts.Get("terrain.pathingSize", ("name", MapPathingMap.FileName));
            pathing = null;
        }

        var doodads = Parse(MapDoodads.FileName, reader => reader.ReadMapDoodads());
        var units = Parse(MapUnits.FileName, reader => reader.ReadMapUnits());
        var skins = HaveSkins(doodads, units, info);
        if (doodads is { Doodads.Count: 0 })
        {
            doodads.UseNewFormat = HasSkins(doodads.FormatVersion, skins);
        }

        if (units is { Units.Count: 0 })
        {
            units.UseNewFormat = HasSkins(units.FormatVersion, skins);
        }

        // An older layout has no room for these, and War3Net then gives 0. In a newer map, where a copy can go, that says something else.
        if (doodads?.FormatVersion < MapWidgetsFormatVersion.v12)
        {
            doodads.Doodads.ForEach(doodad => doodad.GroupId = ThingEdits.NoGroup);
        }

        if (doodads?.FormatVersion < MapWidgetsFormatVersion.v13)
        {
            doodads.Doodads.ForEach(doodad => doodad.Unk1 = ThingEdits.NoUnk1);
        }

        if (units?.FormatVersion < MapWidgetsFormatVersion.v12)
        {
            units.Units.ForEach(unit => unit.GroupId = ThingEdits.NoGroup);
        }

        Renumber(units, info);
        return new TerrainFiles(
            terrain,
            doodads,
            units,
            Parse(MapRegions.FileName, reader => reader.ReadMapRegions()),
            Parse(MapCameras.FileName, reader => CamerasFile.Read(reader, info)),
            info,
            pathing,
            bytes[ShadowsName],
            bytes,
            unreadable);

        T? Parse<T>(string name, Func<BinaryReader, T> read)
            where T : class => bytes[name] is not { } content ? null : Try(name, () =>
            {
                using var reader = new FileReader(new MemoryStream(content));
                return read(reader);
            });

        // War3Net throws whatever a broken file makes it throw.
        T? Try<T>(string name, Func<T?> read)
            where T : class
        {
            try
            {
                return read();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                unreadable[name] = Texts.Get("terrain.unreadable", ("name", name), ("reason", exception.Message));
                return null;
            }
        }
    }

    // A file read and written again; null for one that is kept as its bytes, or that cannot be read.
    private byte[]? Rewritten(string name, byte[] bytes)
    {
        if (Unreadable.ContainsKey(name))
        {
            return null;
        }

        using var reader = new FileReader(new MemoryStream(bytes));
        return name switch
        {
            MapEnvironment.FileName => TerrainOutputs.Bytes(writer => writer.Write(reader.ReadMapEnvironment())),
            MapPathingMap.FileName => TerrainOutputs.Bytes(writer => writer.Write(reader.ReadMapPathingMap())),
            MapInfo.FileName => TerrainOutputs.Bytes(writer => writer.Write(reader.ReadMapInfo())),
            MapDoodads.FileName => TerrainOutputs.Bytes(writer => writer.Write(reader.ReadMapDoodads())),
            MapUnits.FileName => TerrainOutputs.Bytes(writer => writer.Write(reader.ReadMapUnits())),
            MapRegions.FileName => TerrainOutputs.Bytes(writer => writer.Write(reader.ReadMapRegions())),
            MapCameras.FileName => TerrainOutputs.Bytes(writer => writer.Write(CamerasFile.Read(reader, Info))),
            _ => null,
        };
    }

    // Whether a pathing file is one for a terrain.
    private static bool Fits(MapPathingMap pathing, MapEnvironment terrain) =>
        pathing.Width == terrain.Width * TerrainRules.Pathing.CellsAcross && pathing.Height == terrain.Height * TerrainRules.Pathing.CellsAcross
        && pathing.Cells.Count == pathing.Width * pathing.Height;

    // Gives the neutral players' units the numbers of PlayerRules.
    private static void Renumber(MapUnits? units, MapInfo? info)
    {
        foreach (var unit in units?.Units ?? [])
        {
            var owner = UnitOwner.Of(unit) + Lower(info);
            if (IsNeutral(owner))
            {
                UnitOwner.Give(unit, owner);
            }
        }
    }

    // How much lower the numbers of the neutral players are in a map's file of units.
    private static int Lower(MapInfo? info) => info == null ? 0 : PlayerRules.NeutralHostile - UnitOwner.Players(info);

    private static bool IsNeutral(int player) => player >= PlayerRules.NeutralHostile && player <= PlayerRules.NeutralPassive;

    // A list that holds nothing does not say whether its things would have skins. The map's other list does, else the layout of
    // its info: 31 came with the skins.
    private static bool HaveSkins(MapDoodads? doodads, MapUnits? units, MapInfo? info) =>
        doodads is { Doodads.Count: > 0, FormatVersion: MapWidgetsFormatVersion.v8 } ? doodads.UseNewFormat
        : units is { Units.Count: > 0, FormatVersion: MapWidgetsFormatVersion.v8 } ? units.UseNewFormat
        : info == null || info.FormatVersion >= MapInfoFormatVersion.v31;

    // That of Reign of Chaos becomes that of The Frozen Throne: no World Editor that writes skins writes the older one (some 600 maps).
    private static MapWidgetsFormatVersion WithSkins(MapWidgetsFormatVersion layout) =>
        layout < MapWidgetsFormatVersion.v8 ? MapWidgetsFormatVersion.v8 : layout;

    // Only the layout of The Frozen Throne has been both without them and with them.
    private static bool HasSkins(MapWidgetsFormatVersion layout, bool skins) =>
        layout > MapWidgetsFormatVersion.v8 || (layout == MapWidgetsFormatVersion.v8 && skins);
}
