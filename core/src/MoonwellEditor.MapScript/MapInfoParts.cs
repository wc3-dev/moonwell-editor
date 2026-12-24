using MoonwellEditor.Files;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Providers;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis.Jass;

namespace MoonwellEditor.MapScript;

/// <summary><c>main</c>'s <c>SetCameraBounds</c>.</summary>
internal sealed class CameraBoundsPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.cameraBounds");

    public override IReadOnlyList<string> Files => [MapInfo.FileName, MapEnvironment.FileName];

    protected override (string Function, IReadOnlyList<string> Natives)? Natives => ("main", ["SetCameraBounds"]);

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        // By the playable area, else by the info file's own four corners, which an older World Editor kept alone.
        var info = files.Info;
        string[] corners;
        if (info.CameraBoundsComplements != null && PlayableArea.Of(files.Terrain, info) is { } area)
        {
            static string From(float edge, string side) => $"{JassLiteral.Real(edge)} + GetCameraMargin(CAMERA_MARGIN_{side})";
            static string To(float edge, string side) => $"{JassLiteral.Real(edge)} - GetCameraMargin(CAMERA_MARGIN_{side})";
            var (left, bottom) = (From(area.Left, "LEFT"), From(area.Bottom, "BOTTOM"));
            var (right, top) = (To(area.Right, "RIGHT"), To(area.Top, "TOP"));
            corners = [left, bottom, right, top, left, top, right, bottom];
        }
        else
        {
            var bounds = info.CameraBounds;
            corners =
            [
                .. new[] { bounds.BottomLeft, bounds.TopRight, bounds.TopLeft, bounds.BottomRight }
                    .SelectMany(corner => new[] { JassLiteral.Real(corner.X), JassLiteral.Real(corner.Y) }),
            ];
        }

        return new Content { Lines = [LineOf(files, "SetCameraBounds", corners)] };
    }

    /// <summary>A line of <c>main</c> or <c>config</c> that calls a native, in the map's language.</summary>
    public static string LineOf(PlacedFiles files, string native, params string[] args) => files.Lua
        ? $"{native}({string.Join(", ", args)})"
        : $"    call {native}( {string.Join(", ", args)} )";
}

/// <summary>
/// <c>config</c>'s start locations, by the info file: on a new map its places are not quite those of the start location units.
/// </summary>
internal sealed class StartLocationsPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.startLocations");

    public override IReadOnlyList<string> Files => [MapInfo.FileName];

    protected override (string Function, IReadOnlyList<string> Natives)? Natives => ("config", ["DefineStartLocation"]);

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names) => new()
    {
        Lines =
        [
            .. files.Info.Players.Select((player, place) => CameraBoundsPart.LineOf(
                files,
                "DefineStartLocation",
                JassLiteral.Int(place),
                JassLiteral.Real(player.StartPosition.X),
                JassLiteral.Real(player.StartPosition.Y))),
        ],
    };
}

/// <summary>
/// <c>main</c>'s light and ambient sounds: the light is the map's own when it has one, else its tileset's, as the sounds are.
/// </summary>
internal sealed class SurroundingsPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.surroundings");

    public override IReadOnlyList<string> Files => [MapInfo.FileName];

    protected override (string Function, IReadOnlyList<string> Natives)? Natives =>
        ("main", ["SetDayNightModels", "SetAmbientDaySound", "SetAmbientNightSound"]);

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        var info = files.Info;
        var light = info.LightEnvironment == 0 ? info.Tileset : info.LightEnvironment;
        string Line(string native, params string[] texts) =>
            CameraBoundsPart.LineOf(files, native, [.. texts.Select(JassLiteral.String)]);
        return new Content
        {
            Lines =
            [
                Line(
                    "SetDayNightModels",
                    LightEnvironmentProvider.GetTerrainLightEnvironmentModel(light),
                    LightEnvironmentProvider.GetUnitLightEnvironmentModel(light)),
                Line("SetAmbientDaySound", SoundEnvironmentProvider.GetAmbientDaySound(info.Tileset)),
                Line("SetAmbientNightSound", SoundEnvironmentProvider.GetAmbientNightSound(info.Tileset)),
            ],
        };
    }
}
