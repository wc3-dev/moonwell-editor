using System.Security.Cryptography;
using System.Text;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using MoonwellEditor.Session;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The files the terrain is saved in: what the map has of each, and what each holds as the terrain is now. War3Net writes every
/// file it reads back to the same bytes (tried on the 273 maps of the install, 3.0.1), so one that differs was edited.
/// </summary>
/// <param name="files">The map's files as they were read.</param>
/// <param name="state">The terrain.</param>
internal sealed class TerrainOutputs(TerrainFiles files, TerrainState state)
{
    private static readonly string[] Shown = [MapEnvironment.FileName, MapDoodads.FileName, MapUnits.FileName];

    private readonly Dictionary<string, byte[]?> _disk = new(files.Bytes);

    // The files an edit, an undo or a redo changed since the last save, with their bytes once those were asked for.
    private readonly Dictionary<string, byte[]?> _changed = state.Mended ? new() { [MapDoodads.FileName] = null } : [];

    private TerrainFiles Files => state.Files;

    /// <summary>
    /// Whether a file on disk is still the one known. Which destructables the script makes is no matter: a save marks them anew
    /// in their file for the triggers that name them. Neither is the mark of a melee map, which a save works out from the whole map.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="disk">Its bytes on disk; null for none.</param>
    public bool Knows(string name, byte[]? disk)
    {
        var known = _disk[name];
        return FileBytes.Same(known, disk) || (name == MapInfo.FileName && MeleeInfo.Same(known, disk))
            || (name == MapDoodads.FileName && known != null && disk != null && FileBytes.Same(WithoutMarks(known), WithoutMarks(disk)));
    }

    /// <summary>A file as the terrain is now, when it was changed since the last save; else null.</summary>
    public byte[]? Edited(string name) => _changed.ContainsKey(name) ? Now(name) : null;

    /// <summary>Notes the files a step changed, by an edit, an undo or a redo.</summary>
    public void Changed(TerrainStep step)
    {
        Note(MapEnvironment.FileName, step.Ground != null || step.Corners.Count > 0);
        Note(MapPathingMap.FileName, step.Ground != null || step.Cells.Count > 0);
        Note(TerrainFiles.ShadowsName, step.Ground != null);
        Note(MapInfo.FileName, step.Info != null);
        Note(TerrainFiles.MinimapName, step.Minimap != null);
        Note(MapPreviewIcons.FileName, step.Minimap != null);
        Note(MapDoodads.FileName, step.SpecialDoodads != null
            || step.Things.Values.Any(thing => (thing.Before ?? thing.After) is DoodadData));
        Note(MapUnits.FileName, step.Things.Values.Any(thing => (thing.Before ?? thing.After) is UnitData));
        Note(MapRegions.FileName, step.Regions.Count > 0);
        Note(MapCameras.FileName, step.Cameras.Count > 0);
        if (step.Info is var (before, after))
        {
            foreach (var name in PlacedLayout.Of(before).Differing(PlacedLayout.Of(after)))
            {
                Note(name, true);
            }
        }

        void Note(string name, bool changed)
        {
            if (changed)
            {
                _changed[name] = null;
            }
        }
    }

    /// <summary>Whether a file holds something else than on disk.</summary>
    public bool Differ() => Differing().Any();

    /// <summary>Whether the map's info does, which has the map's settings too.</summary>
    public bool InfoDiffers() => Differing().Contains(MapInfo.FileName);

    /// <summary>Whether the ground or what is placed on it, which the minimap shows, is not as on disk.</summary>
    public bool ShownDiffer() => Differing().Any(Shown.Contains);

    /// <summary>What tells two states of what the minimap shows apart.</summary>
    public string ShownNow()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in Shown)
        {
            var bytes = Edited(name) ?? _disk[name] ?? [];
            hash.AppendData(BitConverter.GetBytes(bytes.Length));
            hash.AppendData(bytes);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    /// <summary>Puts the files that differ into a save.</summary>
    public void Write(SaveFiles save)
    {
        // A save that failed part way can have written some as the terrain was then.
        foreach (var name in _changed.Keys)
        {
            var disk = save.Before(name);
            if (!Knows(name, disk))
            {
                _disk[name] = disk;
            }
        }

        foreach (var name in Differing())
        {
            save.Put(name, Now(name)!);
        }
    }

    /// <summary>All was saved: what the files hold now is what is on disk.</summary>
    public void Saved()
    {
        foreach (var name in Differing().ToList())
        {
            _disk[name] = Now(name);
        }

        _changed.Clear();
    }

    // In the order a save writes them. A file is never deleted, so one that would be none stays.
    private IEnumerable<string> Differing() => TerrainFiles.Names.Where(name =>
        _changed.ContainsKey(name) && Now(name) is { } now && !FileBytes.Same(_disk[name], now));

    private byte[]? Now(string name) => _changed[name] ??= Bytes(name);

    // A file as the terrain is now; null when the map has none and there is nothing for it to hold.
    private byte[]? Bytes(string name) => name switch
    {
        MapEnvironment.FileName => state.Ground is { } ground ? Bytes(writer => writer.Write(ground.Terrain)) : null,
        MapPathingMap.FileName => PathingFile(),
        TerrainFiles.ShadowsName => state.Ground?.Shadows,
        MapInfo.FileName => state.Info is { } info ? Bytes(writer => writer.Write(info)) : null,
        TerrainFiles.MinimapName => state.Minimap?.Picture,
        MapPreviewIcons.FileName => state.Minimap?.Marks,
        MapDoodads.FileName => Bytes(
            Files.Doodads ?? new MapDoodads(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, Files.Skins),
            file => file.Doodads,
            state.Things.All.Values.OfType<DoodadData>(),
            name,
            (writer, file) =>
            {
                file.SpecialDoodads.Clear();
                file.SpecialDoodads.AddRange(state.SpecialDoodads);
                writer.Write(Fitted(file));
            }),
        MapUnits.FileName => Bytes(
            Files.Units ?? new MapUnits(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, Files.Skins),
            file => file.Units,
            state.Things.All.Values.OfType<UnitData>().Select(Files.InFile),
            name,
            (writer, file) => writer.Write(Fitted(file))),
        MapRegions.FileName => Bytes(
            Files.Regions ?? new MapRegions(MapRegionsFormatVersion.v5),
            file => file.Regions,
            state.Regions.All.Values,
            name,
            (writer, file) =>
            {
                // A protected map has a mark in the place of its regions, and War3Net writes only that again.
                file.Protected &= file.Regions.Count == 0;
                writer.Write(file);
            }),
        MapCameras.FileName => Bytes(
            Files.Cameras ?? new MapCameras(MapCamerasFormatVersion.v0, Files.LocalAngles),
            file => file.Cameras,
            state.Cameras.All.Values,
            name,
            (writer, file) => writer.Write(file)),
        _ => throw new ArgumentException(name),
    };

    // A file that is a list: all but the list as it was read, or as World Editor makes a new one.
    private byte[]? Bytes<TFile, TItem>(
        TFile file, Func<TFile, List<TItem>> list, IEnumerable<TItem> items, string name, Action<BinaryWriter, TFile> write)
        where TFile : class
    {
        var now = Copies.Of(file);
        list(now).Clear();
        list(now).AddRange(items);
        return list(now).Count == 0 && _disk[name] == null ? null : Bytes(writer => write(writer, now));
    }

    // A file in Reign of Chaos' layout has no room for all that a thing can have: with such a thing it takes The Frozen Throne's. That
    // one has skins where the map's other things have them, and the game crashes on one that has not.
    private MapDoodads Fitted(MapDoodads file)
    {
        if (file.FormatVersion < MapWidgetsFormatVersion.v8 && file.Doodads.Any(doodad => doodad.Drops()))
        {
            (file.FormatVersion, file.SubVersion, file.UseNewFormat) =
                (MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, Files.Skins);
        }

        return file;
    }

    private MapUnits Fitted(MapUnits file)
    {
        if (file.Units.Any(unit => unit.NeedsExpansion()))
        {
            if (file.FormatVersion < MapWidgetsFormatVersion.v8)
            {
                (file.FormatVersion, file.UseNewFormat) = (MapWidgetsFormatVersion.v8, Files.Skins);
            }

            file.SubVersion = MapWidgetsSubVersion.v11;
        }

        return file;
    }

    // Its head is that of War3Net's file, whose list of cells is slow to fill: the cells follow it as they are.
    private byte[]? PathingFile() => state.Ground is not { Cells: { } cells } ground
        ? null
        :
        [
            .. Bytes(writer => writer.Write(new MapPathingMap(MapPathingMapFormatVersion.v0)
            {
                Width = ground.Terrain.Width * TerrainRules.Pathing.CellsAcross,
                Height = ground.Terrain.Height * TerrainRules.Pathing.CellsAcross,
            })),
            .. cells,
        ];

    // The file of the doodads with each marked as the script's; null when it cannot be read.
    private static byte[]? WithoutMarks(byte[] file)
    {
        try
        {
            using var reader = new BinaryReader(new MemoryStream(file));
            var placed = reader.ReadMapDoodads();
            placed.Doodads.ForEach(each => ScriptMade.Set(each, made: true));
            return Bytes(writer => writer.Write(placed));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            return null;
        }
    }

    /// <summary>The bytes that something writes.</summary>
    public static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            write(writer);
        }

        return stream.ToArray();
    }
}
