using MoonwellEditor.Files.Game;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings;

/// <summary>One of the settings in the map's info that is a single value.</summary>
/// <param name="Id">What it goes by.</param>
/// <param name="Label">What the page calls it.</param>
/// <param name="Type">Its type.</param>
/// <param name="Get">Its value in an info of the latest format, as the page has it.</param>
/// <param name="Set">Gives an info a value that was parsed.</param>
internal sealed record InfoSetting(string Id, string Label, FieldType Type, Func<MapInfo, string> Get, Action<MapInfo, string> Set)
{
    /// <summary>What it is listed under.</summary>
    public string Category { get; init; } = "";

    /// <summary>What it has in a map where nobody has set it. Every setting but the yes or no ones, which are off then, says so.</summary>
    public string Default { get; init; } = "0";

    /// <summary>The key of its list (<see cref="SettingChoices"/>); null for none.</summary>
    public string? Choice { get; init; }

    /// <summary>What kind of value it is, where the type does not say it (<see cref="SettingValues"/>).</summary>
    public string? Meta { get; init; }

    /// <summary>What file of the game's kinds it names; null for none.</summary>
    public AssetKind? Asset { get; init; }

    /// <summary>The least value that World Editor takes; null for none.</summary>
    public double? Min { get; init; }

    /// <summary>The most value that World Editor takes; null for none.</summary>
    public double? Max { get; init; }

    /// <summary>For a text, which can be in the map's strings: the most characters that World Editor takes. Null for any other value.</summary>
    public int? MaxLength { get; init; }

    /// <summary>The first format of the info that has a place for it (<see cref="InfoFormat.Raise"/>).</summary>
    public MapInfoFormatVersion From { get; init; } = MapInfoFormatVersion.v18;

    /// <summary>Whether it counts for anything in a map with such an info: the color of a fog does nothing without fog.</summary>
    public Func<MapInfo, bool> Counts { get; init; } = _ => true;
}
