using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Imports;
using MoonwellEditor.MapSettings;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;

namespace MoonwellEditor.Campaigns;

/// <summary>
/// The open campaign: what World Editor has on the pages General and Loading Screen of its Campaign Editor. Its objects, constants, texts
/// and other files are those subjects' of a map.
/// </summary>
/// <param name="map">The open campaign.</param>
/// <param name="dialogs">Asks the user for maps; null where there is no window.</param>
public sealed class CampaignSubject(MapSubject map, IDialogs? dialogs = null) : Subject("campaign")
{
    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of("view", () => Edits.View()),
        Command.Do<SetCampaignArgs>("set", args => Edits.Set(args.Values)),
        Command.Of<AddButtonArgs, int>("addButton", args => Edits.AddButton(args.Map)),
        Command.Do<SetButtonArgs>("setButton", args => Edits.SetButton(args)),
        Command.Do<ButtonArgs>("removeButton", args => Edits.RemoveButton(args.Button)),
        Command.Do<MoveButtonArgs>("moveButton", args => Edits.MoveButton(args)),
        Command.OfNullable<AddMapsArgs, AddedImports>("addMaps", AddMaps),
        Command.Do<CampaignMapArgs>("removeMap", args => Closed(args.Map).RemoveMap(args.Map)),
        Command.Of<MapFileArgs, bool>("replaceMap", ReplaceMap),
        Command.Of<MapFileArgs, bool>("exportMap", ExportMap),
        Command.Do<RenameMapArgs>("renameMap", args => Closed(args.Map).RenameMap(args.Map, args.Name)),
        Command.Do<MoveMapArgs>("moveMap", args => Edits.MoveMap(args)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors =>
        [typeof(CampaignError), typeof(MapSettingsError), typeof(ObjectsError), typeof(ImportsError), typeof(MapError), typeof(DialogError)];

    private static readonly IReadOnlyList<string> OfMaps = [".w3x", ".w3m"];

    private CampaignEdits Edits => new(map.Need());

    // The same for what takes a map from its place, where a save of the map would look for it.
    private CampaignEdits Closed(string name) => map.IsOpen(MapInCampaign.PathOf(map.Need().Store.Path, name))
        ? throw new RefusedException(CampaignError.MapIsOpen, Texts.Get("campaign.mapIsOpen", ("map", name)))
        : Edits;

    private IDialogs Window => dialogs ?? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));

    // Null when the user chose none.
    private AddedImports? AddMaps(AddMapsArgs args) =>
        (args.Files ?? Window.AskFiles(Texts.Get("choose.campaignMaps"), OfMaps)) is { } files ? Edits.AddMaps(files) : null;

    // Whether the user chose one.
    private bool ReplaceMap(MapFileArgs args)
    {
        var edits = Closed(args.Map);
        if ((args.File ?? Window.AskFile(Texts.Get("choose.campaignMap"), OfMaps)) is not { } file)
        {
            return false;
        }

        edits.ReplaceMap(args.Map, file);
        return true;
    }

    private bool ExportMap(MapFileArgs args)
    {
        var bytes = Edits.Bytes(args.Map);
        if ((args.File ?? Window.AskNewFile(
            Texts.Get("choose.export"), Path.GetFileNameWithoutExtension(args.Map), [Path.GetExtension(args.Map)])) is not { } file)
        {
            return false;
        }

        DiskFiles.Write(file, bytes);
        return true;
    }
}

/// <summary>What <c>campaign.set</c> takes: values of its settings, all in one edit.</summary>
/// <param name="Values">The values, by the ids of their fields and level 0. When one is refused, none is set.</param>
public sealed record SetCampaignArgs(IReadOnlyList<NewValue> Values);

/// <summary>What <c>campaign.addButton</c> takes. It gives the button's place.</summary>
/// <param name="Map">The map that the button opens; null for the first that no button opens yet.</param>
public sealed record AddButtonArgs(string? Map = null);

/// <summary>A button of the campaign.</summary>
/// <param name="Button">Its place, from 0.</param>
public sealed record ButtonArgs(int Button);

/// <summary>What <c>campaign.setButton</c> takes. What is null stays as it is.</summary>
/// <param name="Button">Its place, from 0.</param>
/// <param name="Chapter">The line above its title.</param>
/// <param name="Title">Its title.</param>
/// <param name="Map">The map that it opens; empty for none.</param>
/// <param name="Visible">Whether it is there from the start.</param>
/// <param name="Cinematic">Whether it shows as a cinematic.</param>
public sealed record SetButtonArgs(
    int Button, string? Chapter = null, string? Title = null, string? Map = null, bool? Visible = null, bool? Cinematic = null);

/// <summary>What <c>campaign.moveButton</c> takes.</summary>
/// <param name="Button">Its place, from 0.</param>
/// <param name="To">Its place then.</param>
public sealed record MoveButtonArgs(int Button, int To);

/// <summary>What <c>campaign.addMaps</c> takes. All of it is one edit.</summary>
/// <param name="Files">The maps' paths on the computer; null to ask the user, where there is a window.</param>
public sealed record AddMapsArgs(IReadOnlyList<string>? Files = null);

/// <summary>A map of the campaign.</summary>
/// <param name="Map">Its name there.</param>
public sealed record CampaignMapArgs(string Map);

/// <summary>What <c>campaign.replaceMap</c> and <c>campaign.exportMap</c> take. They give whether the user chose a file.</summary>
/// <param name="Map">The map's name in the campaign.</param>
/// <param name="File">The file on the computer; null to ask the user, where there is a window.</param>
public sealed record MapFileArgs(string Map, string? File = null);

/// <summary>What <c>campaign.renameMap</c> takes.</summary>
/// <param name="Map">The map's name in the campaign.</param>
/// <param name="Name">Its name then, with or without its extension.</param>
public sealed record RenameMapArgs(string Map, string Name);

/// <summary>What <c>campaign.moveMap</c> takes.</summary>
/// <param name="Map">The map's name in the campaign.</param>
/// <param name="To">Its place among the maps then, from 0.</param>
public sealed record MoveMapArgs(string Map, int To);
