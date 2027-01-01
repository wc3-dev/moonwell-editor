using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// <c>main</c>'s fog, water, weather and echo. Which lines there are goes by the info file: each but the last, the echo's, only when the
/// map has it. The weather needs a local variable too.
/// </summary>
internal sealed partial class EnvironmentPart : PlacedPart
{
    private const string Weather = "we";
    private const string Echo = "NewSoundEnvironment";

    public override string Title => Texts.Get("script.part.environment");

    public override IReadOnlyList<string> Files => [MapInfo.FileName, MapEnvironment.FileName];

    protected override (string Function, IReadOnlyList<string> Natives)? Natives =>
    (
        "main",
        [
            "SetTerrainFogExV", "SetTerrainFogEx", "BlzSetTerrainFogMaxLinearDensity", "BlzSetTerrainFogDrawOverSky", "SetWaterBaseColor",
            "SetHDWaterParamsEx", $"{Weather}=AddWeatherEffect", "EnableWeatherEffect", Echo,
        ]);

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        var info = files.Info;
        var isNew = info.FormatVersion >= MapInfoFormatVersion.v39;
        var lines = new List<string>();
        void Call(string native, params string[] args) => lines.Add(MainLines.Call(files, native, args));
        static string Part(int color) => JassLiteral.Real(color / 255f, 3);

        if (info.MapFlags.HasFlag(MapFlags.HasTerrainFog))
        {
            string[] style = [JassLiteral.Int((int)info.FogStyle), JassLiteral.Real(info.FogStartZ), JassLiteral.Real(info.FogEndZ), JassLiteral.Real(info.FogDensity, 3)];
            string[] color = [Part(info.FogColor.R), Part(info.FogColor.G), Part(info.FogColor.B)];
            if (isNew)
            {
                Call(
                    "SetTerrainFogExV",
                    [
                        .. style, JassLiteral.Real(info.FogHeightStart), JassLiteral.Real(info.FogHeightEnd),
                        JassLiteral.Real(info.FogLinearStart), JassLiteral.Real(info.FogLinearEnd), .. color,
                    ]);
                Call("BlzSetTerrainFogMaxLinearDensity", JassLiteral.Real(info.FogMaxOpacity));
                Call("BlzSetTerrainFogDrawOverSky", JassLiteral.Bool(info.FogDrawFogOverSky != 0));
            }
            else
            {
                Call("SetTerrainFogEx", [.. style, .. color]);
            }
        }

        if (info.MapFlags.HasFlag(MapFlags.HasWaterTintingColor))
        {
            var tint = info.WaterTintingColor;
            Call("SetWaterBaseColor", JassLiteral.Int(tint.R), JassLiteral.Int(tint.G), JassLiteral.Int(tint.B), JassLiteral.Int(tint.A));
        }

        if (isNew)
        {
            var color = info.HDWaterOverrideColor;
            Call(
                "SetHDWaterParamsEx",
                [
                    JassLiteral.Int(color.R), JassLiteral.Int(color.G), JassLiteral.Int(color.B),
                    JassLiteral.Bool(info.MapFlags.HasFlag(MapFlags.HasWaterColorHD)),
                    .. new[]
                    {
                        info.HDWaterWavesVertexDisplacement, info.HDWaterMinOpacity, info.HDWaterMaxOpacity, info.HDWaterReflectivity,
                        info.HDWaterEmissivity, info.HDWaterEdgeSoftness, info.HDWaterWavesNormalMapStrength, info.HDWaterEnvmapReflectivity,
                    }.Select(JassLiteral.Int),
                ]);
        }

        var hasWeather = info.GlobalWeather != WeatherType.None;
        if (hasWeather)
        {
            var terrain = files.Terrain;
            string[] corners = [.. new[] { terrain.Left, terrain.Bottom, terrain.Right, terrain.Top }.Select(edge => JassLiteral.Real(edge))];
            var id = (int)info.GlobalWeather;
            lines.Add(files.Lua
                ? $"{Weather} = AddWeatherEffect(Rect({string.Join(", ", corners)}), {RawCodes.OfLua(id)})"
                : $"    set {Weather} = AddWeatherEffect( Rect({string.Join(',', corners)}), {RawCodes.Of(id)} )");
            Call("EnableWeatherEffect", Weather, JassKeyword.True);
        }

        Call(Echo, JassLiteral.String(string.IsNullOrEmpty(info.SoundEnvironment) ? "Default" : info.SoundEnvironment));
        return new Content { Lines = lines, Locals = hasWeather ? [LocalIn(files.Lua)] : [] };
    }

    /// <inheritdoc/>
    public override Content Cut(Script script)
    {
        var lines = base.Cut(script).Lines;
        var at = LocalAt(script);
        var isOfWeather = at >= 0 && (lines.Any(line => Variable().IsMatch(line)) || !IsUsed(script, at));
        return new Content { Lines = lines, Locals = isOfWeather ? [script.Lines[at]] : [] };
    }

    /// <summary>
    /// The variable of the weather comes first in <c>main</c>, in Lua with a blank line after it. It stays without weather while a line that
    /// somebody wrote there uses it.
    /// </summary>
    /// <inheritdoc/>
    protected override bool PutLocals(Script script, IReadOnlyList<string> written)
    {
        var at = LocalAt(script);
        if (at >= 0 == written.Count > 0)
        {
            return true;
        }

        if (at >= 0)
        {
            if (IsUsed(script, at))
            {
                return true;
            }

            script.Lines.RemoveRange(at, script.Lua && script.Lines[at + 1].Length == 0 ? 2 : 1);
        }
        else if (script.Function("main") is { } main)
        {
            script.Lines.InsertRange(main.From + 1, script.Lua ? [.. written, ""] : written);
        }

        return true;
    }

    private static string LocalIn(bool lua) => lua ? $"local {Weather}" : $"    local weathereffect {Weather}";

    private static int LocalAt(Script script) => script.Function("main") is { } main
        ? script.Lines.FindIndex(main.From, main.To - main.From, line => Content.Plain(line) == Content.Plain(LocalIn(script.Lua)))
        : -1;

    // Whether main has the variable in another line than the one that declares it.
    private static bool IsUsed(Script script, int local) => script.Function("main") is { } main
        && Variable().IsMatch(ScriptCode.Of(script.Lines.Take(main.To).Skip(local + 1), script.Lua));

    [GeneratedRegex($@"(?<![\w.:]){Weather}(?!\w)")]
    private static partial Regex Variable();
}
