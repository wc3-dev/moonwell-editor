using System.Numerics;
using MoonwellEditor.Files;
using War3Net.Build.Audio;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Script;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript.Tests;

/// <summary>
/// A Lua map World Editor saved with nothing but a start location, and what can be placed on it first. It needs no install.
/// </summary>
internal static class SmallMap
{
    private static readonly IMapStore Store = MapStore.Open(Fixtures.PathOf("we-heavy-archive/ObjectEditorTest.w3x"));

    /// <summary>
    /// Its own script. It starts with <c>InitGlobals</c>: with no variables, no triggers and nothing placed that has a
    /// variable, World Editor writes no line before that.
    /// </summary>
    public static string Script { get; } = ScriptFile.TextOf(Store.Read("war3map.lua")!)!;

    /// <summary>One of its files.</summary>
    public static byte[] File(string name) => Store.Read(name)!;

    /// <summary>One of its files with the first thing in it.</summary>
    public static byte[] First(string name) => name switch
    {
        MapRegions.FileName => Regions(regions => regions.Add(NewRegion("Region 000"))),
        MapCameras.FileName => With(name, reader => reader.ReadMapCameras(), (writer, cameras) => writer.Write(cameras), cameras =>
            cameras.Cameras.Add(new Camera { Name = "Camera 000", TargetDistance = 1650f, AngleOfAttack = 304f, FieldOfView = 70f, FarClippingPlane = 5000f })),
        MapUnits.FileName => Units(units => units.Add(NewUnit("hpea", 0))),
        _ => Doodads(doodads => doodads.Add(NewDestructable("LTlt", 0, "ratf"))),
    };

    /// <summary>Its info, changed.</summary>
    public static byte[] Info(Action<MapInfo> change) =>
        With(MapInfo.FileName, reader => reader.ReadMapInfo(), (writer, info) => writer.Write(info), change);

    /// <summary>Its regions, changed.</summary>
    public static byte[] Regions(Action<List<Region>> change) => With(
        MapRegions.FileName, reader => reader.ReadMapRegions(), (writer, regions) => writer.Write(regions), regions => change(regions.Regions));

    /// <summary>A file of cameras with these names, laid out as before 1.31 or since.</summary>
    public static byte[] Cameras(bool localAngles, params string[] names)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(new MapCameras(MapCamerasFormatVersion.v0, localAngles)
        {
            Cameras = [.. names.Select(name => new Camera { Name = name, TargetDistance = 1650f, FieldOfView = 70f, FarClippingPlane = 5000f })],
        });
        writer.Flush();
        return bytes.ToArray();
    }

    /// <summary>A file of sounds in one of its layouts.</summary>
    public static byte[] Sounds(MapSoundsFormatVersion layout, params Sound[] sounds)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(new MapSounds(layout) { Sounds = [.. sounds] });
        writer.Flush();
        return bytes.ToArray();
    }

    /// <summary>A sound of a file of the map's own, as World Editor adds it.</summary>
    public static Sound NewSound(string name) => new()
    {
        Name = name,
        FilePath = $"{name}.wav",
        EaxSetting = "",
        FadeInRate = 10,
        FadeOutRate = 10,
        Volume = 127,
        Pitch = 1,
        MinDistance = SoundNumbers.Unset,
        MaxDistance = SoundNumbers.Unset,
        DistanceCutoff = SoundNumbers.Unset,
        SoundName = "",
        DialogueTextKey = -1,
        DialogueSpeakerNameKey = -1,
        FacialAnimationLabel = "",
        FacialAnimationGroupLabel = "",
        FacialAnimationSetFilepath = "",
        Unk2 = "",
        Unk5 = "",
        Unk7 = "",
    };

    /// <summary>Its units and items, changed.</summary>
    public static byte[] Units(Action<List<UnitData>> change) => With(
        MapUnits.FileName, reader => reader.ReadMapUnits(), (writer, units) => writer.Write(units), units => change(units.Units));

    /// <summary>Its doodads and destructables, changed.</summary>
    public static byte[] Doodads(Action<List<DoodadData>> change) => With(
        MapDoodads.FileName, reader => reader.ReadMapDoodads(), (writer, doodads) => writer.Write(doodads), doodads => change(doodads.Doodads));

    /// <summary>The user's own code as the map has it: the map's own script, then the text of each script and trigger.</summary>
    public static byte[] UserCode(string header, params string[] texts)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(new MapCustomTextTriggers(MapCustomTextTriggersFormatVersion.v1, MapCustomTextTriggersSubVersion.v4)
        {
            GlobalCustomScriptComment = "",
            GlobalCustomScriptCode = new CustomTextTrigger { Code = header + "\0" },
            CustomTextTriggers = [.. texts.Select(text => new CustomTextTrigger { Code = text + "\0" })],
        });
        writer.Flush();
        return bytes.ToArray();
    }

    /// <summary>A region round the middle of the map.</summary>
    public static Region NewRegion(string name) =>
        new() { Name = name, Left = -256f, Bottom = -128f, Right = 256f, Top = 128f, AmbientSound = "" };

    /// <summary>A unit, or an item, with everything as its type has it.</summary>
    public static UnitData NewUnit(string type, int number, float x = 0, float y = 0, bool item = false) => new()
    {
        TypeId = type.FromRawcode(),
        SkinId = type.FromRawcode(),
        CreationNumber = number,
        Position = new Vector3(x, y, 0),
        Scale = Vector3.One,
        HP = -1,
        MP = -1,
        TargetAcquisition = -1,
        HeroLevel = item ? 0 : 1,
        MapItemTableId = -1,
        CustomPlayerColorId = -1,
        WaygateDestinationRegionId = -1,
        RandomData = new RandomUnitAny { Level = 1 },
    };

    /// <summary>A destructable; one that drops an item is marked as the script's to make.</summary>
    public static DoodadData NewDestructable(string type, int number, string? drops = null)
    {
        var destructable = new DoodadData
        {
            TypeId = type.FromRawcode(),
            SkinId = type.FromRawcode(),
            CreationNumber = number,
            Scale = Vector3.One,
            Life = 100,
            State = drops == null ? DoodadState.Normal : DoodadState.NonSolidInvisible,
            MapItemTableId = -1,
        };
        if (drops != null)
        {
            destructable.ItemTableSets.Add(new RandomItemSet { Items = { new RandomItemSetItem { ItemId = drops.FromRawcode(), Chance = 100 } } });
        }

        return destructable;
    }

    /// <summary>Which destructables a file marks as the script's to make.</summary>
    public static IEnumerable<bool> Marks(byte[] doodads)
    {
        using var reader = new BinaryReader(new MemoryStream(doodads));
        return reader.ReadMapDoodads().Doodads.Select(ScriptMade.Is);
    }

    /// <summary>
    /// A script after a save that changes one of the map's files. <paramref name="info"/> is the map's info when it is not its
    /// own, and <paramref name="fields"/> has what the game's data says of objects, as "id field value", or as "id base value".
    /// </summary>
    public static ScriptChange Save(
        string script,
        string file,
        byte[] before,
        byte[] after,
        TriggerCode? triggers = null,
        byte[]? info = null,
        IReadOnlyList<string>? fields = null)
    {
        Dictionary<string, byte[]> With(byte[] bytes) =>
            info == null ? new() { [file] = bytes } : new() { [MapInfo.FileName] = info, [file] = bytes };
        return Save(script, With(before), With(after), triggers, fields);
    }

    /// <summary>A script after a save that changes some of the map's files.</summary>
    /// <inheritdoc cref="Save(string, string, byte[], byte[], TriggerCode?, byte[], IReadOnlyList{string})"/>
    public static ScriptChange Save(
        string script,
        Dictionary<string, byte[]> before,
        Dictionary<string, byte[]> after,
        TriggerCode? triggers = null,
        IReadOnlyList<string>? fields = null)
    {
        string? Field(string id, string field) =>
            fields?.FirstOrDefault(each => each.StartsWith($"{id} {field} ", StringComparison.Ordinal))?.Split(' ', 3)[2]
                is { Length: > 0 } value ? value : null;
        ScriptSources Files(Dictionary<string, byte[]> files) =>
            new(name => files.GetValueOrDefault(name) ?? Store.Read(name), Field, id => id == "LTlt") { BaseOf = id => Field(id, "base") };

        return PlacedScript.Write(
            script, Files(before), Files(after), after.Keys.Where(name => after[name] != before[name]).ToHashSet(), triggers);
    }

    /// <summary>The code of triggers that name these placed things.</summary>
    public static TriggerCode Code(params string[] names) => new(
        [],
        ["gg_trg_Kill = nil"],
        ["function InitGlobals()", "end"],
        [],
        [],
        [
            "function Trig_Kill_Actions()", .. names.Select(name => $"KillWidget({name})"), "end", "",
            "function InitTrig_Kill()", "gg_trg_Kill = CreateTrigger()", "TriggerAddAction(gg_trg_Kill, Trig_Kill_Actions)", "end", "",
            "function InitCustomTriggers()", "InitTrig_Kill()", "end", "",
        ],
        Starts: true,
        RunsAtStart: false,
        names.ToHashSet(StringComparer.Ordinal),
        names.ToHashSet(StringComparer.Ordinal));

    private static byte[] With<T>(string file, Func<BinaryReader, T> read, Action<BinaryWriter, T> write, Action<T> change)
    {
        using var reader = new BinaryReader(new MemoryStream(File(file)));
        var value = read(reader);
        change(value);
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        write(writer, value);
        writer.Flush();
        return bytes.ToArray();
    }
}
