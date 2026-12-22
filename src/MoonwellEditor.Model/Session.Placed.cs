using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Model;

/// <summary>
/// The script's parts made from the map's files. World Editor makes a map's placed units and items, destructables,
/// regions, cameras and more in its script, so when a part of the map changed one of those files, a save writes the
/// script's parts for it again, before that file.
/// </summary>
public sealed partial class Session
{
    // The files the script has parts made from.
    private static readonly string[] ScriptSources =
        [MapUnits.FileName, MapDoodads.FileName, MapRegions.FileName, MapCameras.FileName, MapInfo.FileName, MapEnvironment.FileName];

    // Why the last Changes left a part of the script as it was; "" when it did not.
    private string _placedNote = "";

    private void AddPlacedScript(List<(string Name, byte[] Bytes)> changes)
    {
        _placedNote = "";
        var changed = changes.Select(change => change.Name).ToHashSet(StringComparer.Ordinal);
        var at = changes.FindIndex(change => ScriptSources.Contains(change.Name));
        if (at < 0)
        {
            return;
        }

        MapInfo? info;
        try
        {
            info = ReadInfo();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _placedNote = Texts.Get("app.triggers.unitsFailed", ("reason", exception.Message));
            return;
        }

        // A map with no script (a Moonwell project's) has its script made by its build, from the map's files.
        var name = info == null ? null : ScriptFileOf(info);
        if (info == null || name == null || _store.Read(name) is not { } bytes)
        {
            return;
        }

        try
        {
            var pending = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var change in changes)
            {
                pending[change.Name] = change.Bytes;
            }

            var before = PlacedSources(file => _baseline.TryGetValue(file, out var was) ? was : _store.Read(file));
            var after = PlacedSources(file => pending.TryGetValue(file, out var now) ? now : before.Read(file));
            var written = PlacedScriptFor(StrictUtf8.GetString(bytes), before, after, changed, out var problem);
            _placedNote = problem ?? "";
            if (written == null)
            {
                return;
            }

            _baseline[name] = bytes;
            changes.Insert(at, (name, StrictUtf8.GetBytes(written)));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _placedNote = Texts.Get("app.triggers.unitsFailed", ("reason", exception.Message));
        }
    }

    /// <summary>
    /// <paramref name="script"/> with the placed units and items of <paramref name="units"/>, the script having been made
    /// from <paramref name="before"/> and the map's files; null when it stays as it is, with the reason in
    /// <paramref name="problem"/> when it could not be written.
    /// </summary>
    internal string? PlacedScriptFor(string script, byte[]? before, byte[] units, out string? problem)
    {
        if (before == null)
        {
            problem = Texts.Get("app.triggers.unitsCut");
            return null;
        }

        var old = PlacedSources(file => file == MapUnits.FileName ? before : _store.Read(file));
        var now = PlacedSources(file => file == MapUnits.FileName ? units : _store.Read(file));
        return PlacedScriptFor(script, old, now, new HashSet<string>([MapUnits.FileName]), out problem);
    }

    private string? PlacedScriptFor(
        string script,
        PlacedScript.Sources before,
        PlacedScript.Sources after,
        IReadOnlySet<string> changed,
        out string? problem)
    {
        var triggers = TriggerFilesChanged() ? _triggers!.ScriptNames().ToList() : null;
        // A unit or an item is set where it is made only; its variable is declared when the triggers are written. A
        // destructable's variable is declared here.
        var named = (_triggers?.PlacedNames() ?? [])
            .Where(name => triggers != null || name.StartsWith("gg_dest_", StringComparison.Ordinal));
        return PlacedScript.Write(script, before, after, changed, named, triggers, out problem);
    }

    /// <summary>What the script's parts are written from: the map's files and the game's data with the map's changes.</summary>
    internal PlacedScript.Sources PlacedSources(Func<string, byte[]?>? read = null) =>
        new(read ?? _store.Read, Field, id => _kinds[ObjectKind.Item].Find(id) is { Custom: true });

    /// <summary>The units, items and start locations of a <c>war3mapUnits.doo</c>.</summary>
    internal static MapUnits UnitsOf(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        return reader.ReadMapUnits();
    }

    // An ability's, a destructable's, an item's or a unit's value of a field, by the field's first letter, with the map's changes; null when
    // it has none.
    private string? Field(string id, string field)
    {
        var kind = field[0] switch
        {
            'b' => ObjectKind.Destructable,
            'i' => ObjectKind.Item,
            'u' => ObjectKind.Unit,
            _ => ObjectKind.Ability,
        };
        var data = _game.Kind(kind);
        var found = _kinds[kind].Find(id);
        var resolver = ResolverOf(kind, data);
        if (found != null && resolver.MapText(field, found) is { } text)
        {
            return text;
        }

        var standard = found is { Custom: true } ? data.Object(found.BaseId) : data.Object(id);
        return standard == null || data.Field(field) is not { } info ? null : resolver.StandardValue(info, 0, standard);
    }
}
