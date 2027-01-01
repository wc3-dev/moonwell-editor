using System.Globalization;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Imports;
using MoonwellEditor.MapSettings;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using War3Net.Build.Info;
using CampaignSetting = MoonwellEditor.MapSettings.InfoSetting<War3Net.Build.Info.CampaignInfo, War3Net.Build.Info.CampaignInfoFormatVersion>;

namespace MoonwellEditor.Campaigns;

/// <summary>What the page shows of the open campaign, and its edits.</summary>
/// <param name="map">The open campaign.</param>
internal sealed class CampaignEdits(OpenMap map)
{
    // What World Editor calls a button's flags (3.0.1). An older file has others behind them, which mean nothing.
    private const int Visible = 1;
    private const int Cinematic = 2;

    private readonly CampaignPart _part = map.Part<CampaignPart>();
    private readonly ImportsPart _imports = map.Part<ImportsPart>();

    /// <summary>The campaign as the page shows it.</summary>
    public CampaignView View()
    {
        if (_part.Info is not { } info)
        {
            return new CampaignView(_part.Problem, [], [], new Dictionary<string, ChoiceList>(), [], [], []);
        }

        var maps = MapsOf(info);
        return new CampaignView(
            _part.Problem,
            FieldsOf(CampaignSettings.General, info),
            FieldsOf(CampaignSettings.Screen, info),
            ChoicesOf(info),
            [
                new Fact(Texts.Get("campaign.version"), info.CampaignVersion.ToString(CultureInfo.InvariantCulture)),
                new Fact(Texts.Get("mapSettings.editorVersion"), info.EditorVersion.ToString(CultureInfo.InvariantCulture)),
            ],
            [
                .. info.MapButtons.Select(button => new ButtonView(
                    map.Strings.Shown(button.Chapter),
                    map.Strings.Shown(button.Title),
                    button.MapFilePath,
                    (button.IsVisibleInitially & Visible) != 0,
                    IsCinematic(info, button),
                    !_imports.Has(button.MapFilePath))),
            ],
            [
                .. maps.Select(name => new CampaignMapView(
                    name,
                    MapInCampaign.PathOf(map.Store.Path, name),
                    _imports.SizeOf(name),
                    info.MapButtons.Count(button => IsSame(button.MapFilePath, name)))),
            ]);
    }

    /// <summary>Changes settings, all in one edit. Null for a value puts the standard one back.</summary>
    public void Set(IReadOnlyList<NewValue> values)
    {
        var settings = CampaignSettings.General.Concat(CampaignSettings.Screen).ToDictionary(setting => setting.Id, StringComparer.Ordinal);
        _part.Edit((edit, info) =>
        {
            foreach (var typed in values)
            {
                var setting = settings.GetValueOrDefault(typed.Field)
                    ?? throw new RefusedException(MapSettingsError.NoSetting, Texts.Get("mapSettings.noSetting", ("name", typed.Field)));
                var value = setting.Parse(typed.Value, ChoicesOf(info));
                if (setting.Shown(info, map.Strings) == value)
                {
                    continue;
                }

                Raise(info, setting.From);
                setting.Set(info, setting.InStrings ? SettingStrings.Put(map, edit, setting.Get(info), value) : value);
            }
        });
    }

    /// <summary>Adds a button at the end.</summary>
    /// <param name="name">The map that it opens; null for the first that no button opens yet.</param>
    /// <returns>Its place.</returns>
    public int AddButton(string? name)
    {
        var place = 0;
        _part.Edit((edit, info) =>
        {
            place = info.MapButtons.Count;
            info.MapButtons.Add(new CampaignMapButton
            {
                Chapter = SettingStrings.Put(map, edit, "", Texts.Get("campaign.defaultChapter")),
                Title = SettingStrings.Put(map, edit, "", Texts.Get("campaign.defaultTitle")),
                MapFilePath = name == null
                    ? MapsOf(info).FirstOrDefault(each => !info.MapButtons.Exists(button => IsSame(button.MapFilePath, each))) ?? ""
                    : NeedMap(info, name),
                IsVisibleInitially = Visible,
            });
        });
        return place;
    }

    /// <summary>Changes a button. What is null stays as it is.</summary>
    public void SetButton(SetButtonArgs args) => _part.Edit((edit, info) =>
    {
        var button = NeedButton(info, args.Button);
        if (args.Chapter is { } chapter)
        {
            button.Chapter = SettingStrings.Put(map, edit, button.Chapter, TextOf(chapter));
        }

        if (args.Title is { } title)
        {
            button.Title = SettingStrings.Put(map, edit, button.Title, TextOf(title));
        }

        if (args.Map is { } name)
        {
            button.MapFilePath = name.Length == 0 ? "" : NeedMap(info, name);
        }

        if (args.Visible == null && args.Cinematic == null)
        {
            return;
        }

        var cinematic = args.Cinematic ?? IsCinematic(info, button);
        if (cinematic)
        {
            Raise(info, CampaignFile.Newest);
        }

        button.IsVisibleInitially =
            ((args.Visible ?? (button.IsVisibleInitially & Visible) != 0) ? Visible : 0) | (cinematic ? Cinematic : 0);
    });

    /// <summary>Removes a button. Its map stays.</summary>
    public void RemoveButton(int button) => _part.Edit((_, info) => info.MapButtons.Remove(NeedButton(info, button)));

    /// <summary>Gives a button another place among the others.</summary>
    public void MoveButton(MoveButtonArgs args) => _part.Edit((_, info) =>
    {
        var button = NeedButton(info, args.Button);
        info.MapButtons.Remove(button);
        info.MapButtons.Insert(Math.Clamp(args.To, 0, info.MapButtons.Count), button);
    });

    /// <summary>Puts maps into the campaign, all in one edit. One that cannot be is left out.</summary>
    /// <param name="files">The maps on the computer.</param>
    public AddedImports AddMaps(IReadOnlyList<string> files)
    {
        var added = new List<string>();
        var left = new List<LeftImport>();
        _part.Edit((edit, info) =>
        {
            foreach (var file in files)
            {
                var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(file));
                try
                {
                    var bytes = BytesOf(file);
                    name = _imports.Put(edit, map.Store.IsMap(name) ? name : name + ".w3x", bytes);
                    info.Maps.RemoveAll(each => IsSame(each.MapFilePath, name));
                    info.Maps.Add(new CampaignMap { Unk = "", MapFilePath = name });
                    added.Add(name);
                }
                catch (RefusedException refused) when (refused.Code is ImportsError.BadPath or ImportsError.PathTaken or CampaignError.NotMap)
                {
                    left.Add(new LeftImport(name, refused.Code is ImportsError.PathTaken, refused.Message));
                }
            }
        });
        return new AddedImports(added, left);
    }

    /// <summary>Takes a map out of the campaign. Buttons that open it stay, and open none.</summary>
    public void RemoveMap(string name) => _part.Edit((edit, info) =>
    {
        name = NeedMap(info, name);
        info.Maps.RemoveAll(each => IsSame(each.MapFilePath, name));
        if (_imports.Finds(name))
        {
            _imports.Remove(edit, [name]);
        }
    });

    /// <summary>Puts another map in the place of one, which keeps its name.</summary>
    public void ReplaceMap(string name, string file)
    {
        var bytes = BytesOf(file);
        _part.Edit((edit, info) => _imports.Put(edit, NeedMap(info, name), bytes, replace: true));
    }

    /// <summary>Gives a map another name in the campaign, which its buttons follow.</summary>
    public void RenameMap(string name, string to)
    {
        name = NeedMap(_part.Need(), name);
        to = to.Trim();
        to = map.Store.IsMap(to) ? to : to + Path.GetExtension(name);
        if (!map.Store.IsMap(to))
        {
            throw new RefusedException(ImportsError.BadPath, Texts.Get("campaign.badMapName", ("name", to)));
        }

        map.Do(_part, edit => _imports.Move(edit, new Dictionary<string, string> { [name] = to }));
    }

    /// <summary>Gives a map another place among the others.</summary>
    public void MoveMap(MoveMapArgs args) => _part.Edit((_, info) =>
    {
        var name = NeedMap(info, args.Map);
        var maps = MapsOf(info).Where(each => !IsSame(each, name)).ToList();
        maps.Insert(Math.Clamp(args.To, 0, maps.Count), name);
        info.Maps.Clear();
        info.Maps.AddRange(maps.Select(each => new CampaignMap { Unk = "", MapFilePath = each }));
    });

    /// <summary>A map as it is in the campaign.</summary>
    public byte[] Bytes(string name) => _imports.ReadToEdit(NeedMap(_part.Need(), name))
        ?? throw new RefusedException(CampaignError.NoCampaignMap, Texts.Get("campaign.noMap", ("path", map.Store.Path), ("map", name)));

    private static bool IsSame(string one, string other) => one.Equals(other, StringComparison.OrdinalIgnoreCase);

    private static string TextOf(string typed) => SettingValues.Parse("", FieldType.String, null, null, typed);

    private static bool IsCinematic(CampaignInfo info, CampaignMapButton button) =>
        info.FormatVersion >= CampaignFile.Newest && (button.IsVisibleInitially & Cinematic) != 0;

    // What a file of an older format has no place for is what World Editor would give it.
    private static void Raise(CampaignInfo info, CampaignInfoFormatVersion format)
    {
        if (info.FormatVersion >= format)
        {
            return;
        }

        if (format >= CampaignFile.Newest)
        {
            info.MapButtons.ForEach(button => button.IsVisibleInitially &= Visible);
            (info.FogLinearStart, info.FogLinearEnd, info.FogMaxOpacity) = (CampaignSettings.LinearFog, CampaignSettings.LinearFog, 1);
        }

        info.FormatVersion = format;
    }

    // The maps in their order. One that nothing lists comes last.
    private List<string> MapsOf(CampaignInfo info) =>
    [
        .. info.Maps.Select(each => each.MapFilePath).Where(name => name.Length > 0)
            .Concat(_imports.Paths.Where(map.Store.IsMap).Order(StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase),
    ];

    private IReadOnlyDictionary<string, ChoiceList> ChoicesOf(CampaignInfo info) => CampaignChoices.Of(_part.Game.Choices, info, MapsOf(info));

    private IReadOnlyList<FieldView> FieldsOf(IReadOnlyList<CampaignSetting> settings, CampaignInfo info) =>
    [
        .. settings.Select((setting, place) => (Setting: setting, Place: place)).Where(each => each.Setting.Counts(info))
            .Select(each => each.Setting.View(each.Place, info, map.Strings, _part.Game.FileNames)),
    ];

    private string NeedMap(CampaignInfo info, string name) => MapsOf(info).Find(each => IsSame(each, name))
        ?? throw new RefusedException(CampaignError.NoCampaignMap, Texts.Get("campaign.noMap", ("path", map.Store.Path), ("map", name)));

    private static CampaignMapButton NeedButton(CampaignInfo info, int button) => button >= 0 && button < info.MapButtons.Count
        ? info.MapButtons[button]
        : throw new RefusedException(CampaignError.NoButton, Texts.Get("campaign.noButton"));

    // A campaign has its maps as archives: a folder is packed.
    private static byte[] BytesOf(string file)
    {
        var packed = Path.GetTempFileName();
        try
        {
            var store = MapStore.Open(file);
            if (store.IsCampaign || !store.Has(War3Net.Build.Info.MapInfo.FileName))
            {
                throw new RefusedException(CampaignError.NotMap, Texts.Get("campaign.notMap", ("path", file)));
            }

            if (!store.IsArchive)
            {
                MapCopy.Archive(store, [], packed);
            }

            return File.ReadAllBytes(store.IsArchive ? store.OnDisk : packed);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException or ArgumentException
            or NotSupportedException)
        {
            throw new RefusedException(CampaignError.NotMap, exception.Message, exception);
        }
        finally
        {
            File.Delete(packed);
        }
    }
}
