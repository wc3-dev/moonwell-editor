using System.Text;
using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Extensions;
using War3Net.Build.Import;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Model;

/// <summary>
/// The map's triggers. They are read when the trigger editor first asks, not when the map opens, so a map opens as fast
/// as before. An edit is one undo step with the object editor's, and a save writes the trigger files with the object
/// files.
/// </summary>
public sealed partial class Session : ITriggerNames
{
    private const string ScriptName = "war3map.j";
    private const string ScriptNameInFolder = @"scripts\war3map.j";
    private const string LuaScriptName = "war3map.lua";
    private const string LuaScriptNameInFolder = @"scripts\war3map.lua";

    // The triggers as edited; null until the trigger editor asks, and after a reload.
    private TriggerDocument? _triggers;

    // Why the last Changes left the script as it is; "" when it did not.
    private string _scriptNote = "";

    /// <summary>The map's triggers, read with <paramref name="catalog"/> the first time.</summary>
    public TriggerDocument Triggers(TriggerCatalog catalog)
    {
        if (_triggers == null)
        {
            var triggers = _store.Read(TriggerDocument.TriggersFile);
            var customText = _store.Read(TriggerDocument.CustomTextFile);
            var layout = _store.Read(TriggerDocument.LayoutFile);
            _baseline[TriggerDocument.TriggersFile] = triggers;
            _baseline[TriggerDocument.CustomTextFile] = customText;
            _baseline[TriggerDocument.LayoutFile] = layout;
            _baseline[ImportedFiles.MapFileName] = _store.Read(ImportedFiles.MapFileName);
            _triggers = TriggerDocument.Read(
                triggers,
                customText,
                catalog,
                _store.WriteProblem(TriggerDocument.TriggersFile) ?? _store.WriteProblem(TriggerDocument.CustomTextFile)
                    ?? _store.WriteProblem(ScriptName) ?? _store.WriteProblem(ScriptNameInFolder)
                    ?? _store.WriteProblem(LuaScriptName) ?? _store.WriteProblem(LuaScriptNameInFolder),
                layout);
        }

        return _triggers;
    }

    /// <summary>
    /// Makes an edit of the triggers as one undo step and gives its result. An edit that throws leaves them as they were.
    /// </summary>
    public T EditTriggers<T>(TriggerCatalog catalog, Func<TriggerDocument, T> change)
    {
        var document = Triggers(catalog);
        var before = document.Snapshot();
        T result;
        try
        {
            result = change(document);
        }
        catch (Exception)
        {
            document.Restore(before);
            throw;
        }

        var after = document.Snapshot();
        var edit = new Edit();
        edit.Done(new Step(() => document.Restore(after), () => document.Restore(before)));
        Commit(edit);
        return result;
    }

    /// <summary>What the map's scripts are in: Lua, or JASS for any other map.</summary>
    public MapLanguage TriggerLanguage()
    {
        try
        {
            return ReadInfo()?.ScriptLanguage == ScriptLanguage.Lua ? MapLanguage.Lua : MapLanguage.Jass;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Only the colours of its scripts depend on it: the triggers of a map whose info cannot be read still show.
            return MapLanguage.Jass;
        }
    }

    /// <inheritdoc />
    public string? ObjectName(string type, string id)
    {
        ObjectKind? kind = type switch
        {
            "unitcode" => ObjectKind.Unit,
            "itemcode" => ObjectKind.Item,
            "destructablecode" => ObjectKind.Destructable,
            "doodadcode" => ObjectKind.Doodad,
            "abilcode" or "heroskillcode" => ObjectKind.Ability,
            "buffcode" => ObjectKind.Buff,
            "techcode" => ObjectKind.Upgrade,
            _ => null,
        };
        if (kind == null)
        {
            return null;
        }

        var map = _kinds[kind.Value];
        var data = _game.Kind(kind.Value);
        var found = map.Find(id);
        var standard = found is { Custom: true } ? data.Object(found.BaseId) : data.Object(id);
        return standard == null && found is not { Custom: true }
            ? null
            : ResolverOf(kind.Value, data).Name(standard, found, id);
    }

    // True when the trigger files differ from the ones read or last saved.
    private bool TriggersChanged() => TriggerFilesChanged() || LayoutChanged();

    /// <summary>
    /// The placed things the triggers name (<c>gg_dest_LTlt_0012</c>), and whether the triggers differ from the map's; no
    /// names while no one has asked for the triggers.
    /// </summary>
    public (IReadOnlySet<string> Names, bool Changed) NamedInTriggers() =>
        ((_triggers?.PlacedNames() ?? []).ToHashSet(StringComparer.Ordinal), TriggerFilesChanged());

    private bool TriggerFilesChanged() =>
        _triggers != null
        && (Differs(TriggerDocument.TriggersFile, _triggers.TriggerBytes())
            || Differs(TriggerDocument.CustomTextFile, _triggers.CustomTextBytes()));

    private bool LayoutChanged() =>
        _triggers != null && Differs(TriggerDocument.LayoutFile, _triggers.LayoutBytes());

    private bool Differs(string name, byte[]? bytes) =>
        bytes != null && !SameBytes(bytes, _baseline.GetValueOrDefault(name));

    // The trigger files, added to what a save writes, and the script before them when they changed: a save that fails
    // between the two leaves the trigger files changed, so the next save writes the script again. Why a script could not
    // be written is the save's note: the triggers are saved all the same, as World Editor saves a map with script errors.
    private void AddTriggerChanges(List<(string Name, byte[] Bytes)> changes)
    {
        _scriptNote = "";
        if (_triggers == null)
        {
            return;
        }

        if (TriggerFilesChanged())
        {
            AddScript(changes);
        }

        AddChange(changes, TriggerDocument.TriggersFile, _triggers.TriggerBytes());
        AddChange(changes, TriggerDocument.CustomTextFile, _triggers.CustomTextBytes());
        AddChange(changes, TriggerDocument.LayoutFile, _triggers.LayoutBytes());

        // Imports under another locale are left as they are: the map works without the places.
        if (changes.Exists(change => change.Name == TriggerDocument.LayoutFile)
            && _store.WriteProblem(ImportedFiles.MapFileName) == null)
        {
            AddChange(
                changes,
                ImportedFiles.MapFileName,
                TriggerDocument.ImportsWithLayout(_baseline.GetValueOrDefault(ImportedFiles.MapFileName)));
        }
    }

    private void AddScript(List<(string Name, byte[] Bytes)> changes)
    {
        MapInfo? info;
        try
        {
            info = ReadInfo();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _scriptNote = Texts.Get("app.triggers.infoUnreadable", ("error", exception.Message));
            return;
        }

        if (info == null)
        {
            _scriptNote = Texts.Get("app.triggers.noInfo");
        }
        else
        {
            AddScript(changes, info);
        }
    }

    private MapInfo? ReadInfo()
    {
        if (_store.Read(MapInfo.FileName) is not { } bytes)
        {
            return null;
        }

        using var reader = new BinaryReader(new MemoryStream(bytes));
        return reader.ReadMapInfo();
    }

    private MapUnits? ReadUnits()
    {
        try
        {
            if (_store.Read(MapUnits.FileName) is { } bytes)
            {
                using var reader = new BinaryReader(new MemoryStream(bytes));
                return reader.ReadMapUnits();
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Without them a unit named for the first time cannot be found: the script is then left as it is, and says so.
        }

        return null;
    }

    // The map's script file; null when it has none. An archive may hold its script in a folder; a folder map keeps its
    // files at the top.
    private string? ScriptFileOf(MapInfo info)
    {
        var (top, inFolder) = info.ScriptLanguage == ScriptLanguage.Lua
            ? (LuaScriptName, LuaScriptNameInFolder)
            : (ScriptName, ScriptNameInFolder);
        var name = !_store.IsArchive || _store.Read(top) != null ? top : inFolder;
        return _store.Read(name) == null ? null : name;
    }

    // The script as the save writes it so far: with the placed units and items when they changed.
    private void AddScript(List<(string Name, byte[] Bytes)> changes, MapInfo info)
    {
        var top = info.ScriptLanguage == ScriptLanguage.Lua ? LuaScriptName : ScriptName;
        var name = ScriptFileOf(info);
        var pending = changes.FindIndex(change => change.Name == name);
        if (name == null || (pending >= 0 ? changes[pending].Bytes : _store.Read(name)) is not { } bytes)
        {
            _scriptNote = Texts.Get("app.triggers.noScript", ("name", top));
            return;
        }

        string script;
        try
        {
            script = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            _scriptNote = Texts.Get("app.triggers.scriptEncoding", ("name", top));
            return;
        }

        var written = TriggerScript.Write(script, _triggers!, info, ReadUnits(), out var problem);
        if (written == null)
        {
            _scriptNote = problem ?? "";
            return;
        }

        if (pending >= 0)
        {
            changes[pending] = (name, StrictUtf8.GetBytes(written));
            return;
        }

        _baseline[name] = bytes;
        AddChange(changes, name, StrictUtf8.GetBytes(written));
    }
}
