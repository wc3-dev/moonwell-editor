using System.Globalization;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapTriggers;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Terrain;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings;

/// <summary>The settings of the open map that are single values, group by group: what the page shows of them, and their edits.</summary>
/// <param name="map">The open map.</param>
internal sealed class Sheets(OpenMap map)
{
    // The number that places a field among the others of its sheet has as many digits.
    private const string Place = "0000";

    private readonly MapSettingsPart _part = map.Part<MapSettingsPart>();
    private readonly TerrainPart _terrain = map.Part<TerrainPart>();

    /// <summary>A group as the page shows it.</summary>
    public SheetView View(SettingSheet sheet)
    {
        if (FileOf(sheet) is { } name)
        {
            var file = _part.Now[name];
            return new SheetView(
                _part.ProblemOf(name),
                [.. FieldsOf(sheet).Select((field, place) => ViewOf(field, place, file.Get(new SettingKey(field.Section, field.Key))))],
                sheet == SettingSheet.Preferences ? Choices(null) : new Dictionary<string, ChoiceList>(),
                []);
        }

        if (_terrain.Info is not { } info)
        {
            return new SheetView(Texts.Get("mapSettings.noInfo"), [], new Dictionary<string, ChoiceList>(), []);
        }

        var latest = Latest(info);
        return new SheetView(
            map.Store.WriteProblem(MapInfo.FileName),
            [
                .. SettingsOf(sheet).Select((setting, place) => (Setting: setting, Place: place)).Where(each => each.Setting.Counts(latest))
                    .Select(each => ViewOf(each.Setting, each.Place, each.Setting.Get(latest))),
            ],
            Choices(latest),
            sheet == SettingSheet.Description ? FactsOf(info) : []);
    }

    /// <summary>Changes settings of a group, all in one edit. Null for a value puts the standard one back.</summary>
    public void Set(SettingSheet sheet, IReadOnlyList<NewValue> values)
    {
        if (FileOf(sheet) is { } name)
        {
            var fields = FieldsOf(sheet).ToDictionary(field => field.Id, StringComparer.Ordinal);
            _part.Edit(name, (edit, file) => values.Aggregate(file, (now, value) => Set(
                edit, now, fields.GetValueOrDefault(value.Field) ?? throw NoSetting(value.Field), value.Value)));
            return;
        }

        var settings = SettingsOf(sheet).ToDictionary(setting => setting.Id, StringComparer.Ordinal);
        _part.EditInfo((edit, info) =>
        {
            foreach (var value in values)
            {
                Set(edit, info, settings.GetValueOrDefault(value.Field) ?? throw NoSetting(value.Field), value.Value);
            }
        });
    }

    /// <summary>
    /// Puts all settings of a group back to their standard values. The map has no file of constants or of the interface then, whatever else
    /// was in it, as when World Editor's own box for it is cleared.
    /// </summary>
    public void Reset(SettingSheet sheet)
    {
        if (FileOf(sheet) is { } name)
        {
            _part.Edit(name, (_, _) => SettingsText.Empty);
            return;
        }

        // The language is what the map's scripts are in, and no matter of taste.
        Set(sheet, [.. SettingsOf(sheet).Where(setting => setting.Choice != SettingChoices.Language).Select(setting => new NewValue(setting.Id, 0, null))]);
    }

    private static RefusedException NoSetting(string id) => new(MapSettingsError.NoSetting, Texts.Get("mapSettings.noSetting", ("name", id)));

    private static string? FileOf(SettingSheet sheet) => sheet switch
    {
        SettingSheet.Constants => SettingFiles.Constants,
        SettingSheet.Interface => SettingFiles.Interface,
        SettingSheet.Preferences => SettingFiles.Preferences,
        SettingSheet.PostProcessing => SettingFiles.PostProcessing,
        _ => null,
    };

    private IReadOnlyList<SettingField> FieldsOf(SettingSheet sheet) => sheet switch
    {
        SettingSheet.Constants => _part.Game.Settings.Constants,
        SettingSheet.Interface => _part.Game.Settings.Interface,
        SettingSheet.Preferences => FileSettings.Preferences,
        _ => FileSettings.PostProcessing(_part.Game.Settings.PostProcessing),
    };

    private static IReadOnlyList<InfoSetting> SettingsOf(SettingSheet sheet) => sheet switch
    {
        SettingSheet.Description => InfoSettings.Description,
        SettingSheet.Options => InfoSettings.Options,
        SettingSheet.Water => InfoSettings.Water,
        _ => InfoSettings.LoadingScreen,
    };

    // The lists that the settings of an info are chosen from, and those of the preferences for null.
    private IReadOnlyDictionary<string, ChoiceList> Choices(MapInfo? info) =>
        SettingChoices.Of(_part.Game.Choices, !string.IsNullOrEmpty(info?.LoadingScreenPath));

    // The info as it would be with a place for every setting.
    private MapInfo Latest(MapInfo info)
    {
        var copy = TerrainPart.CopyOf(info);
        InfoFormat.Raise(copy, map.Store);
        return copy;
    }

    private IReadOnlyList<Fact> FactsOf(MapInfo info) =>
    [
        new(Texts.Get("mapSettings.expansion"), info.MapFlags.HasFlag(MapFlags.RequiresExpansion) ? Texts.Get("mapSettings.yes") : Texts.Get("mapSettings.no")),
        new(Texts.Get("mapSettings.mapVersion"), info.MapVersion.ToString(CultureInfo.InvariantCulture)),
        new(Texts.Get("mapSettings.editorVersion"), ((int)info.EditorVersion).ToString(CultureInfo.InvariantCulture)),
        .. info.GameVersion is { } version ? [new Fact(Texts.Get("mapSettings.gameVersion"), version.ToString())] : Array.Empty<Fact>(),
    ];

    private FieldView ViewOf(InfoSetting setting, int place, string had)
    {
        var value = setting.MaxLength == null ? had : map.Strings.Shown(had);
        var changed = value != setting.Default;
        return new FieldView(
            setting.Id,
            setting.Label,
            setting.Category,
            place.ToString(Place, CultureInfo.InvariantCulture),
            setting.Type,
            setting.Choice,
            null,
            0,
            value,
            setting.Default,
            changed,
            false,
            changed ? SettingValues.Warning(setting.Min, setting.Max, setting.MaxLength, true, setting.Type, setting.Meta, value) : null,
            null,
            setting.Asset,
            setting.Meta,
            MaxLength: setting.MaxLength,
            FileNames: _part.Game.FileNames.Shown(setting.Asset == AssetKind.Model ? "model" : "", value));
    }

    private FieldView ViewOf(SettingField field, int place, string? had)
    {
        var standard = field.ValueIn(map.Options?.Values);
        var value = had == null ? standard : FromFile(field, had);
        return new FieldView(
            field.Id,
            field.Label,
            field.Category,
            place.ToString(Place, CultureInfo.InvariantCulture),
            field.Type,
            field.Choice,
            field.ListOf,
            0,
            value,
            standard,
            had != null,
            false,
            had == null ? null : SettingValues.Warning(field.Min, field.Max, field.MaxLength, field.CanBeEmpty, field.Type, field.Meta, value),
            null,
            field.Asset,
            field.Meta,
            MaxLength: field.MaxLength,
            FileNames: _part.Game.FileNames.Shown(field.Meta, value),
            BaseFileNames: _part.Game.FileNames.Shown(field.Meta, standard));
    }

    private string FromFile(SettingField field, string had) =>
        field.Meta == FileSettings.TrueOrFalse ? had.Equals("true", StringComparison.OrdinalIgnoreCase) ? "1" : "0"
        : field.Type == FieldType.String ? map.Strings.Shown(had)
        : had;

    private SettingsText Set(Edit edit, SettingsText file, SettingField field, string? typed)
    {
        var key = new SettingKey(field.Section, field.Key);
        var standard = field.ValueIn(map.Options?.Values);
        var value = typed == null ? standard : SettingValues.Parse(field.Label, field.Type, field.Meta, ChoicesOf(field), typed);
        if (SettingValues.Same(field.Type, field.Meta, value, standard))
        {
            return file.With(key, null);
        }

        return file.With(key, field.Meta == FileSettings.TrueOrFalse ? value == "1" ? "true" : "false"
            : field.InStrings ? SettingStrings.Put(map, edit, file.Get(key) ?? "", value, own: IsOwn(field, value))
            : value.ReplaceLineEndings(" "));
    }

    // A text with a comma is several to the game, and one with a line's end ends there. World Editor has the few of the constants in the
    // file itself.
    private static bool IsOwn(SettingField field, string value) =>
        field.Section is not ("CustomSkin" or "FrameDef" or "Errors" or "Categories") && !value.AsSpan().ContainsAny(",\r\n\"");

    private ChoiceList? ChoicesOf(SettingField field) =>
        field is { Type: FieldType.Choice, Choice: { } key } ? Choices(null).GetValueOrDefault(key) : null;

    private void Set(Edit edit, MapInfo info, InfoSetting setting, string? typed)
    {
        var value = typed == null
            ? setting.Default
            : SettingValues.Parse(
                setting.Label, setting.Type, setting.Meta, setting is { Type: FieldType.Choice, Choice: { } key } ? Choices(info).GetValueOrDefault(key) : null, typed);
        var latest = Latest(info);
        if (setting.Get(latest) is var had && (setting.MaxLength == null ? had : map.Strings.Shown(had)) == value)
        {
            return;
        }

        if (setting.Choice == SettingChoices.Language && map.Part<TriggersPart>().AgainstOtherLanguage() is { } reason)
        {
            throw new RefusedException(MapSettingsError.OwnScript, reason);
        }

        if (setting.Choice == SettingChoices.Language)
        {
            // It shows what language its scripts are in.
            edit.Touch(map.Part<TriggersPart>());
        }

        if (info.FormatVersion < setting.From)
        {
            InfoFormat.Raise(info, map.Store);
        }

        setting.Set(info, setting.MaxLength == null ? value : SettingStrings.Put(map, edit, had, value));
        info.MapFlags |= MapFlags.HasMapPropertiesMenuBeenOpened;
    }
}
