using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Objects;

/// <summary>
/// The objects that a map has from the campaign it is in. They are among its own (<see cref="IMapStore.CampaignObjects"/>), and what the
/// campaign says of an object is what a standard value is elsewhere: the map changes it, or goes back to it.
/// </summary>
public sealed partial class ObjectsPart
{
    // Whether a custom object is the campaign's, be it that the map changes it.
    private bool IsOfCampaign(ObjectKind kind, MapObject custom) => _map.Store.CampaignObjects?.Has(kind, custom.Id, custom.BaseId) == true;

    // Whether the map itself changes an object.
    private bool IsChanged(ObjectKind kind, MapObject found) => _map.Store.CampaignObjects == null
        ? found.HasMods
        : new[] { false, true }.Any(skin => found.Entry(skin)?.Mods.Any(mod => !Equals(OfCampaign(kind, found, mod, skin), mod.Value)) == true);

    private FieldValue? OfCampaign(ObjectKind kind, MapObject found, FieldMod mod, bool skin) =>
        _map.Store.CampaignObjects?.Value(kind, found.Id, found.BaseId, mod.Field, mod.Level, skin);

    // An object's view with the campaign's values as the standard ones.
    private ObjectView OverCampaign(ObjectView view, StandardObject? standard)
    {
        if (_map.Store.CampaignObjects is not { } objects)
        {
            return view;
        }

        var files = new KindFiles(view.Kind, objects.File(view.Kind, false), objects.File(view.Kind, true), null);
        if (files.Find(view.Id) is not { } theirs || theirs.BaseId != (view.BaseId ?? view.Id))
        {
            return view;
        }

        var fields = ResolverOf(view.Kind).View(view.Id, standard, theirs, null).Fields
            .Where(field => field.Changed).ToDictionary(field => (field.Id, field.Level));
        return view with
        {
            Fields =
            [
                .. view.Fields.Select(field => fields.TryGetValue((field.Id, field.Level), out var below)
                    ? field with
                    {
                        Base = below.Value,
                        BaseFileNames = below.FileNames,
                        Changed = field.Value != below.Value,
                        Modes = null,
                        Warning = field.Value != below.Value ? field.Warning : null,
                    }
                    : field),
            ],
        };
    }
}
