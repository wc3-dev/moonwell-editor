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
        from use in
            (from text in TextsOf(found)
             let field = data.Field(text.Mod.Field)
             from file in PathsIn(_map.Strings.Shown(text.Value.Value))
             where CanName(field, file)
             select (File: file, Field: field?.Label ?? text.Mod.Field)).Distinct()
        select new FileUse(FileUser.Object, use.File, name.Value, use.Field, kind, found.Id) { Follows = follows };

    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        var steps = !files.Moved ? [] :
            (from kind in ObjectRules.Kinds
             let ofKind = _kinds[kind]
             from found in ofKind.Customs().Concat(ofKind.Originals())
             where ofKind.ReadOnly(found) == null
             from text in TextsOf(found)
             let now = Renamed(kind, text.Mod, _map.Strings.Shown(text.Value.Value), files)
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

    // A field can list several files.
    private static IEnumerable<string> PathsIn(string value) => value.Length == 0 ? [] : value.Split(',').Select(path => path.Trim());

    private static IEnumerable<(FieldMod Mod, FieldValue.Text Value)> TextsOf(MapObject found) =>
        from skin in new[] { false, true }
        from mod in found.Entry(skin)?.Mods ?? []
        let text = mod.Value as FieldValue.Text
        where text != null
        select (mod, text);

    // A field's text with the files it names at their new paths; null when it names none that moved.
    private string? Renamed(ObjectKind kind, FieldMod mod, string value, FileChanges files)
    {
        var field = _game.Kind(kind).Field(mod.Field);
        var paths = value.Split(',');
        var now = paths.Select(path => CanName(field, path.Trim()) ? files.Renamed(path, field?.Asset) ?? path : path).ToList();
        return now.SequenceEqual(paths) ? null : string.Join(',', now);
    }
}
