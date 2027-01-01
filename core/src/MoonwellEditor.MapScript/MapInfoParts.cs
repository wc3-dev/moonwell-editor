using Moonwell.MapFiles;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Providers;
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

        return new Content { Lines = [MainLines.Call(files, "SetCameraBounds", corners)] };
    }
}

/// <summary>
/// <c>config</c>'s start locations, by the info file: on a new map its places are not quite those of the start location units.
/// </summary>
internal sealed class StartLocationsPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.startLocations");

    public override IReadOnlyList<string> Files => [MapInfo.FileName];

    protected override (string Function, IReadOnlyList<string> Natives)? Natives => ("config", ["DefineStartLocation"]);

    // A map whose last player went has none.
    protected override string? Before => "SetGamePlacement";

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names) => new()
    {
        Lines =
        [
            .. files.Info.Players.Select((player, place) => MainLines.Call(
                files,
                "DefineStartLocation",
                JassLiteral.Int(place),
                JassLiteral.Real(player.StartPosition.X),
                JassLiteral.Real(player.StartPosition.Y))),
        ],
    };
}

/// <summary>
/// <c>main</c>'s lights and ambient sounds. Each light is one the map has of its own, else that of the tileset the map is lit by; the
/// sounds are the map's tileset's.
/// </summary>
internal sealed class SurroundingsPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.surroundings");

    public override IReadOnlyList<string> Files => [MapInfo.FileName, LightFile.FileName];

    protected override (string Function, IReadOnlyList<string> Natives)? Natives =>
        ("main", ["SetDayNightModels", "SetAmbientDaySound", "SetAmbientNightSound"]);

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        var info = files.Info;
        var light = info.LightEnvironment == 0 ? info.Tileset : info.LightEnvironment;
        var own = files.Lights;

        // World Editor has the paths of one light with other slashes than those of the rest.
        string Model(string path) => light == Tileset.Misc ? path.Replace('\\', '/') : path;
        string Line(string native, params string[] texts) =>
            MainLines.Call(files, native, [.. texts.Select(JassLiteral.String)]);
        return new Content
        {
            Lines =
            [
                Line(
                    "SetDayNightModels",
                    own is { TerrainCustomLightOn: true } ? own.TerrainModelPath : Model(LightEnvironmentProvider.GetTerrainLightEnvironmentModel(light)),
                    own is { UnitCustomLightOn: true } ? own.UnitModelPath : Model(LightEnvironmentProvider.GetUnitLightEnvironmentModel(light))),
                Line("SetAmbientDaySound", SoundEnvironmentProvider.GetAmbientDaySound(info.Tileset)),
                Line("SetAmbientNightSound", SoundEnvironmentProvider.GetAmbientNightSound(info.Tileset)),
            ],
        };
    }
}

/// <summary>Writes the lines of <c>main</c> and <c>config</c>.</summary>
internal static class MainLines
{
    /// <summary>A line that calls a native or a function, in the map's language.</summary>
    public static string Call(PlacedFiles files, string native, params string[] args) => files.Lua
        ? $"{native}({string.Join(", ", args)})"
        : $"    call {native}( {string.Join(", ", args)} )";
}
