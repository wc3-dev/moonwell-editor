using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Light;

/// <summary>
/// The open map's own lights of the day and the night, which World Editor makes in its Light Editor. How they light the map at an hour
/// is for the terrain to say (<c>terrain.lights</c>).
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="game">The game's files.</param>
/// <param name="dialogs">Asks the user for a light's file; null where there is no window.</param>
public sealed class LightSubject(MapSubject map, IGameFiles game, IDialogs? dialogs = null) : Subject("light")
{
    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<ShownLightsArgs, LightsView>("lights", args => Part.Shown(args.Mode)),
        Command.Of<ShownLightsArgs, IReadOnlyList<StockLight>>("stock", args =>
            [.. DayLights.StockLights(game, args.Mode).Select(light => new StockLight(light.Name, light.Tileset))]),
        Command.Do<TurnLightArgs>("turn", args => Part.Turn(args.Kind, args.On, args.Mode)),
        Command.Do<StartLightArgs>("start", args => Part.Start(args.Kind, args.Tileset, args.Mode)),
        Command.Do<CopyLightArgs>("copy", args => Part.Copy(args.From)),
        Command.Of<AddLightPointArgs, int>("addPoint", args => LightEdits.Add(Part, args)),
        Command.Do<SetLightPointArgs>("setPoint", args => LightEdits.Set(Part, args)),
        Command.Do<RemoveLightPointArgs>("removePoint", args => LightEdits.Remove(Part, args)),
        Command.Do<HoldLightArgs>("holdValue", args => LightEdits.Hold(Part, args)),
        Command.Do<ImportLightArgs>("import", Import),
        Command.OfNullable<ExportLightArgs, string>("export", Export),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(LightError), typeof(MapError), typeof(DialogError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(LightRules)];

    private LightPart Part => map.Need().Part<LightPart>();

    private void Import(ImportLightArgs args)
    {
        var part = Part;
        if ((args.Path ?? Window.AskFile(Texts.Get("choose.light"), LightFiles.Extensions)) is { } path)
        {
            part.Use(args.Kind, LightFiles.Read(path));
        }
    }

    // Gives where it went; null when the user did not say.
    private string? Export(ExportLightArgs args)
    {
        var part = Part;
        var name = args.Kind == LightKind.Terrain ? "TerrainLight" : "UnitLight";
        var path = args.Path ?? Window.AskNewFile(Texts.Get("choose.newLight"), name, LightFiles.Extensions);
        return path == null ? null : LightFiles.Write(path, part.ModelNow(args.Kind, args.Mode));
    }

    private IDialogs Window => dialogs ?? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));
}

/// <summary>What <c>light.turn</c> takes.</summary>
/// <param name="Kind">Which light.</param>
/// <param name="On">Whether the map has its own.</param>
/// <param name="Mode">The graphics mode the map shows in: a new one starts from the light it has there.</param>
public sealed record TurnLightArgs(LightKind Kind, bool On, GraphicsMode Mode);

/// <summary>What <c>light.start</c> takes: which of the game's lights the map's own goes on from.</summary>
/// <param name="Kind">Which light. The terrain's starts from a terrain's.</param>
/// <param name="Tileset">The letter of a tileset that has the game's.</param>
/// <param name="Mode">The graphics mode, as the game has other lights in each.</param>
public sealed record StartLightArgs(LightKind Kind, string Tileset, GraphicsMode Mode);

/// <summary>What <c>light.copy</c> takes: the light that the other one becomes the same as.</summary>
/// <param name="From">Which light.</param>
public sealed record CopyLightArgs(LightKind From);

/// <summary>What <c>light.addPoint</c> takes. It gives the point's number: that of the one there, when there is one at that hour.</summary>
/// <param name="Kind">Which light.</param>
/// <param name="Lamp">Which of its lamps, by its place.</param>
/// <param name="Quality">Which of the lamp's values.</param>
/// <param name="Hour">When. The point has the value the line has then.</param>
public sealed record AddLightPointArgs(LightKind Kind, int Lamp, LightQuality Quality, float Hour) : LightPlace(Kind, Lamp, Quality);

/// <summary>What <c>light.setPoint</c> takes.</summary>
/// <param name="Kind">Which light.</param>
/// <param name="Lamp">Which of its lamps, by its place.</param>
/// <param name="Quality">Which of the lamp's values.</param>
/// <param name="Point">Which of its points, by its place; 0 for a value that is the same all day.</param>
/// <param name="Hour">Its new hour, kept between the points beside it; null for the one it has. A point at midnight stays there.</param>
/// <param name="Value">Its new value, kept to what it can be; null for the one it has.</param>
/// <param name="Trail">The same number for each step of one drag, which is one edit then.</param>
public sealed record SetLightPointArgs(
    LightKind Kind, int Lamp, LightQuality Quality, int Point, float? Hour = null, float[]? Value = null, long? Trail = null)
    : LightPlace(Kind, Lamp, Quality);

/// <summary>What <c>light.removePoint</c> takes.</summary>
/// <param name="Kind">Which light.</param>
/// <param name="Lamp">Which of its lamps, by its place.</param>
/// <param name="Quality">Which of the lamp's values.</param>
/// <param name="Point">Which of its points, by its place. The first one of the day stays.</param>
public sealed record RemoveLightPointArgs(LightKind Kind, int Lamp, LightQuality Quality, int Point) : LightPlace(Kind, Lamp, Quality);

/// <summary>What <c>light.holdValue</c> takes: a value that is the same all day from now on.</summary>
/// <param name="Kind">Which light.</param>
/// <param name="Lamp">Which of its lamps, by its place.</param>
/// <param name="Quality">Which of the lamp's values.</param>
/// <param name="Hour">The hour whose value it has.</param>
public sealed record HoldLightArgs(LightKind Kind, int Lamp, LightQuality Quality, float Hour) : LightPlace(Kind, Lamp, Quality);

/// <summary>What <c>light.import</c> takes.</summary>
/// <param name="Kind">Which light becomes what the file has.</param>
/// <param name="Path">The file; null to ask the user, where there is a window.</param>
public sealed record ImportLightArgs(LightKind Kind, string? Path = null);

/// <summary>What <c>light.export</c> takes.</summary>
/// <param name="Kind">Which light, the tileset's when the map has none of its own.</param>
/// <param name="Mode">The graphics mode the map shows in.</param>
/// <param name="Path">Where to, <c>.mdl</c> or <c>.mdx</c>; null to ask the user, where there is a window.</param>
public sealed record ExportLightArgs(LightKind Kind, GraphicsMode Mode, string? Path = null);
