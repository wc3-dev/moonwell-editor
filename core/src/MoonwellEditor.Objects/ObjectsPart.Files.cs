using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;

namespace MoonwellEditor.Objects;

/// <summary>The files that the map's objects name: icons, models, textures.</summary>
public sealed partial class ObjectsPart
{
    /// <summary>
    /// The files that the map's modifications name. What a custom object has from its standard one is not among them: that names
    /// files of the game.
    /// </summary>
    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses() =>
        from kind in ObjectRules.Kinds
        let data = _game.Kind(kind)
        let resolver = ResolverOf(kind)
        let files = _kinds[kind]
        from found in files.Customs().Concat(files.Originals())
        let follows = files.ReadOnly(found) == null
        let name = new Lazy<string>(() => resolver.Name(data.Object(found.BaseId), found, found.Id))
        let variations = new Lazy<int>(() => resolver.Variations(data.Object(found.BaseId), found))
        from use in
            (from text in TextsOf(found)
             let field = data.Field(text.Mod.FieldId())
             from file in FilesIn(kind, field, _map.Strings.Shown(text.Value.Value), variations)
             where CanName(field, file)
             select (File: file, Field: field?.Label ?? text.Mod.FieldId())).Distinct()
        select new FileUse(FileUser.Object, use.File, name.Value, use.Field, kind, found.Id) { Follows = follows };

    /// <summary>
    /// The files that an object names, as it is on the map: those that it has from its standard one too, in every graphics mode. A model
    /// or a picture can be named without its extension. None for one that the kind does not have.
    /// </summary>
    public IReadOnlyList<string> FilesOf(ObjectKind kind, string id)
    {
        if (Find(kind, id) is not { } view)
        {
            return [];
        }

        var data = _game.Kind(kind);
        var variations = new Lazy<int>(() => ResolverOf(kind).Variations(data.Object(view.BaseId ?? id), _kinds[kind].Find(id)));
        return
        [
            .. (from shown in view.Fields
                let field = data.Field(shown.Id)
                from value in shown.Changed || shown.Modes == null ? [shown.Value] : shown.Modes.Values.Select(mode => mode.Value).Prepend(shown.Value)
                from file in FilesIn(kind, field, value, variations)
                where file.Length > 0 && CanName(field, file)
                select file).Distinct(StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        var steps = !files.Moved ? [] :
            (from kind in ObjectRules.Kinds
             let ofKind = _kinds[kind]
             from found in ofKind.Customs().Concat(ofKind.Originals())
             where ofKind.ReadOnly(found) == null
             from text in TextsOf(found)
             let now = Renamed(kind, found, text.Mod, _map.Strings.Shown(text.Value.Value), files)
             where now != null
             select (text.Mod, Before: text.Mod.Value, After: (FieldValue)new FieldValue.Text(now))).ToList();
        if (steps.Count == 0)
        {
            return;
        }

        Put(true);
        edit.Did(() => Put(true), () => Put(false));
        edit.Touch(this);

        void Put(bool after)
        {
            foreach (var step in steps)
            {
                step.Mod.Value = after ? step.After : step.Before;
            }
        }
    }

    // A name or a tooltip can have a word that a file is called by, but not with its extension.
    private static bool CanName(FieldInfo? field, string file) => field?.Asset != null || Path.HasExtension(file);

    // The files that a field's text can name. One of each variation goes by the field's path with a number, and by the path itself
    // where it is not there.
    private static IEnumerable<string> FilesIn(ObjectKind kind, FieldInfo? field, string value, Lazy<int> variations) =>
        value.Length == 0 ? []
        : !HasOne(field) ? value.Split(',').Select(path => path.Trim())
        : IsOfVariations(kind, field) && variations.Value > 1
            ? Enumerable.Range(0, variations.Value).Select(each => ModelVariations.PathOf(value, variations.Value, each)).Prepend(value)
        : [value];

    // Whether a field names one file, whose path can have a comma. A list of models has several, and any other text can.
    private static bool HasOne(FieldInfo? field) => field is { Asset: not null, Meta: not "modelList" };

    private static bool IsOfVariations(ObjectKind kind, FieldInfo? field) => field != null && ModelVariations.FieldsOf(kind)?.Model == field.Id;

    private static IEnumerable<(FieldMod Mod, FieldValue.Text Value)> TextsOf(MapObject found) =>
        from skin in new[] { false, true }
        from mod in found.Entry(skin)?.Mods ?? []
        let text = mod.Value as FieldValue.Text
        where text != null
        select (mod, text);

    // A field's text with the files it names at their new paths; null when it names none that moved.
    private string? Renamed(ObjectKind kind, MapObject found, FieldMod mod, string value, FileChanges files)
    {
        var field = _game.Kind(kind).Field(mod.FieldId());
        if (IsOfVariations(kind, field)
            && ResolverOf(kind).Variations(_game.Kind(kind).Object(found.BaseId), found) is > 1 and var count)
        {
            return RenamedVariations(value, count, files);
        }

        if (HasOne(field))
        {
            return files.Renamed(value, field?.Asset);
        }

        // A path with a comma would be two of them.
        var paths = value.Split(',');
        var now = paths.Select(path => CanName(field, path.Trim()) && files.Renamed(path, field?.Asset) is { } to && !to.Contains(',') ? to : path).ToList();
        return now.SequenceEqual(paths) ? null : string.Join(',', now);
    }

    // The path of a type with several variations when all the files there are of them moved to paths that differ only by the number;
    // null when they did not, as no field can name them then. Without a file of any, the one of the path itself counts.
    private static string? RenamedVariations(string value, int count, FileChanges files)
    {
        var variations = Enumerable.Range(0, count)
            .Select(each => (Number: each, Path: ModelVariations.PathOf(value, count, each)))
            .Select(each => (each.Number, Now: files.Renamed(each.Path, AssetKind.Model), IsThere: files.IsThere(each.Path)))
            .Where(each => each.Now != null || each.IsThere)
            .ToList();
        if (variations.Count == 0)
        {
            return files.Renamed(value, AssetKind.Model);
        }

        var paths = variations.Select(each => each.Now == null ? null : ModelVariations.FieldOf(each.Now, each.Number, value))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return paths is [{ } path] ? path : null;
    }
}
