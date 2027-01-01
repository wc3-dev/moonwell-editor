using System.Text;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.Files;

/// <summary>What of a map belongs to no part of the editor and makes it a melee map to World Editor or not: its info and two text files.</summary>
public sealed class MeleeInfo
{
    /// <summary>The map's info, which has the mark.</summary>
    public const string FileName = MapInfo.FileName;

    private const string Constants = "war3mapMisc.txt";
    private const string Interface = "war3mapSkin.txt";

    private readonly byte[] _bytes;
    private readonly MapInfo _info;

    private MeleeInfo(byte[] bytes, MapInfo info)
    {
        _bytes = bytes;
        _info = info;
    }

    /// <summary>The files of the map's gameplay constants and its interface texts, which count too.</summary>
    public static IReadOnlyList<string> TextFiles { get; } = [Constants, Interface];

    /// <summary>Whether the map is marked as a melee map.</summary>
    public bool Marked => _info.MapFlags.HasFlag(MapFlags.MeleeMap);

    /// <summary>The info of a map; null when it has none or it cannot be read.</summary>
    public static MeleeInfo? Read(byte[]? bytes)
    {
        if (bytes == null)
        {
            return null;
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            return new MeleeInfo(bytes, reader.ReadMapInfo());
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            return null;
        }
    }

    /// <summary>The game data option of a map that has this info, as <see cref="MapOptions.Read"/> gives it.</summary>
    public MapOptions OptionsOf(IMapStore map) => MapOptions.Of(map, _info, Marked);

    /// <summary>What a melee map does not have in them, each named for the user.</summary>
    /// <param name="read">Gives a file of the map; null when it has none.</param>
    public IReadOnlyList<string> Against(Func<string, byte[]?> read)
    {
        (bool Found, string Name)[] all =
        [
            (_info.GameDataSet is GameDataSet.Custom or GameDataSet.Melee, Texts.Get("melee.dataSet")),
            (_info.MapFlags.HasFlag(MapFlags.UseCustomForces), Texts.Get("melee.forces")),
            (_info.Players.Any(player => player.Flags.HasFlag(PlayerFlags.FixedStartPosition)), Texts.Get("melee.fixedStarts")),
            (_info.MapFlags.HasFlag(MapFlags.HideMinimapInPreviewScreens), Texts.Get("melee.hiddenMinimap")),
            (!_info.MapFlags.HasFlag(MapFlags.MaskedAreasArePartiallyVisible), Texts.Get("melee.blackMask")),
            (_info.TechData.Count > 0, Texts.Get("melee.technology")),
            (_info.UpgradeData.Count > 0, Texts.Get("melee.upgrades")),
            (HasValues(read(Constants)), Texts.Get("melee.constants")),
            (HasValues(read(Interface)), Texts.Get("melee.interface")),
        ];
        return [.. all.Where(each => each.Found).Select(each => each.Name)];
    }

    /// <summary>Whether two infos are the same but for the mark.</summary>
    public static bool Same(byte[]? one, byte[]? other) => FileBytes.Same(one, other)
        || (Read(one) is { } info && Read(other) is { } another && info.Marked != another.Marked && FileBytes.Same(info.Turned(), other));

    /// <summary>The info with the mark the other way; null when all else would not be written back exactly.</summary>
    public byte[]? Turned()
    {
        if (!FileBytes.Same(Bytes(), _bytes))
        {
            return null;
        }

        _info.MapFlags ^= MapFlags.MeleeMap;
        var turned = Bytes();
        _info.MapFlags ^= MapFlags.MeleeMap;
        return turned;
    }

    // A section without a value says nothing.
    private static bool HasValues(byte[]? file) => file != null && Encoding.UTF8.GetString(file).Split('\n')
        .Any(line => line.Contains('=', StringComparison.Ordinal) && !line.TrimStart().StartsWith("//", StringComparison.Ordinal));

    private byte[] Bytes()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(_info);
        }

        return stream.ToArray();
    }
}
