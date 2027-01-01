using MoonwellEditor.Files.Game;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;

namespace MoonwellEditor.MapSettings;

/// <summary>One of the settings in the info of a map or of a campaign that is a single value.</summary>
/// <typeparam name="TInfo">The info.</typeparam>
/// <typeparam name="TFormat">The formats that there are of it.</typeparam>
/// <param name="Id">What it goes by.</param>
/// <param name="Label">What the page calls it.</param>
/// <param name="Type">Its type.</param>
/// <param name="Get">Its value in an info of the latest format, as the page has it.</param>
/// <param name="Set">Gives an info a value that was parsed.</param>
public sealed record InfoSetting<TInfo, TFormat>(string Id, string Label, FieldType Type, Func<TInfo, string> Get, Action<TInfo, string> Set)
    where TFormat : struct, Enum
{
    /// <summary>What it is listed under.</summary>
    public string Category { get; init; } = "";

    /// <summary>What it has where nobody has set it. Every setting but the yes or no ones, which are off then, says so.</summary>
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

    /// <summary>Whether it is a text, which can be in the map's strings.</summary>
    public bool InStrings { get; init; }

    /// <summary>For a text: the most characters that World Editor takes; null for no limit.</summary>
    public int? MaxLength { get; init; }

    /// <summary>The first format of the info that has a place for it (<see cref="InfoFormat.Raise"/>).</summary>
    public TFormat From { get; init; }

    /// <summary>Whether it counts for anything with such an info: the color of a fog does nothing without fog.</summary>
    public Func<TInfo, bool> Counts { get; init; } = _ => true;

    /// <summary>Its value as the user reads it.</summary>
    /// <param name="info">An info of the latest format.</param>
    /// <param name="strings">The map's strings.</param>
    public string Shown(TInfo info, MapStrings strings) => InStrings ? strings.Shown(Get(info)) : Get(info);

    /// <summary>What a typed value is as the setting has it, as <see cref="SettingValues.Parse"/> gives it; its standard one for null.</summary>
    /// <param name="typed">What was typed.</param>
    /// <param name="choices">The lists of the settings, by their keys.</param>
    public string Parse(string? typed, IReadOnlyDictionary<string, ChoiceList> choices) => typed == null
        ? Default
        : SettingValues.Parse(Label, Type, Meta, Type == FieldType.Choice && Choice != null ? choices.GetValueOrDefault(Choice) : null, typed);

    /// <summary>It as the page shows it.</summary>
    /// <param name="place">Its place among the others of its group.</param>
    /// <param name="info">An info of the latest format.</param>
    /// <param name="strings">The map's strings.</param>
    /// <param name="names">The names that the game's files show by.</param>
    public FieldView View(int place, TInfo info, MapStrings strings, FileNames names)
    {
        var value = Shown(info, strings);
        var changed = value != Default;
        return new FieldView(
            Id,
            Label,
            Category,
            SettingValues.Place(place),
            Type,
            Choice,
            null,
            0,
            value,
            Default,
            changed,
            false,
            changed ? SettingValues.Warning(Min, Max, MaxLength, Type, Meta, value, Default) : null,
            null,
            Asset,
            Meta,
            MaxLength: MaxLength,
            FileNames: names.Shown(Asset == AssetKind.Model ? "model" : "", value));
    }
}
