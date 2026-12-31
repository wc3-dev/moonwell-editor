using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>The regions: a variable for each, which <c>CreateRegions</c> sets, with their weather and ambient sounds.</summary>
internal sealed class RegionsPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.regions");

    public override IReadOnlyList<string> Files => [MapRegions.FileName, MapEnvironment.FileName];

    protected override IReadOnlyList<Section> Sections => [Section.Regions];

    protected override IReadOnlyList<string> Calls => ["CreateRegions"];

    protected override string Kind => "gg_rct_";

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        if (files.Regions.Count == 0)
        {
            return new Content();
        }

        return new Content
        {
            Variables = ScriptLines.Variables(
                files, "rect", files.Regions.Select(region => TriggerNames.Region(region.Name)).Distinct(StringComparer.Ordinal)),
            Calls = Calls,
        }.With(Section.Regions, ScriptLines.Functions(files, writer =>
        {
            writer.WriteFunction("CreateRegions");
            writer.WriteLocal("weathereffect", "we");
            writer.WriteLine();
            foreach (var region in files.Regions)
            {
                Region(writer, files, region);
            }

            writer.EndFunction();
            writer.WriteLine();
        }));
    }

    private static void Region(IndentedTextWriter writer, PlacedFiles files, Region region)
    {
        var name = TriggerNames.Region(region.Name);
        writer.WriteSet(name, JassExpression.InvokeSpaced(
            "Rect", JassLiteral.Real(region.Left), JassLiteral.Real(region.Bottom), JassLiteral.Real(region.Right), JassLiteral.Real(region.Top)));
        if (region.WeatherType != WeatherType.None)
        {
            writer.WriteSet("we", JassExpression.InvokeSpaced("AddWeatherEffect", name, JassLiteral.FourCC((int)region.WeatherType)));
            writer.WriteCall("EnableWeatherEffect", "we", JassKeyword.True);
        }

        if (!string.IsNullOrEmpty(region.AmbientSound))
        {
            writer.WriteCall(
                "SetSoundPosition",
                region.AmbientSound,
                JassLiteral.Real(region.CenterX),
                JassLiteral.Real(region.CenterY),
                JassLiteral.Real(files.GroundAt(region.CenterX, region.CenterY)));
            writer.WriteCall(
                "RegisterStackedSound", region.AmbientSound, JassKeyword.True, JassLiteral.Real(region.Width), JassLiteral.Real(region.Height));
        }

        if (region.CameraBlocker != 0)
        {
            writer.WriteCall("AddCameraBlocker", name);
        }
    }
}

/// <summary>The cameras: a variable for each, which <c>CreateCameras</c> sets.</summary>
internal sealed class CamerasPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.cameras");

    public override IReadOnlyList<string> Files => [MapCameras.FileName];

    protected override IReadOnlyList<Section> Sections => [Section.Cameras];

    protected override IReadOnlyList<string> Calls => ["CreateCameras"];

    protected override string Kind => "gg_cam_";

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        if (files.Cameras is not { Cameras.Count: > 0 } cameras)
        {
            return new Content();
        }

        var lines = ScriptLines.Functions(files, writer =>
        {
            writer.WriteFunction("CreateCameras");
            writer.WriteLine();
            foreach (var camera in cameras.Cameras)
            {
                Camera(writer, cameras, camera);
            }

            writer.EndFunction();
            writer.WriteLine();
        });

        // World Editor's Lua has no blank lines in CreateCameras.
        return new Content
        {
            Variables = ScriptLines.Variables(
                files, "camerasetup", cameras.Cameras.Select(camera => TriggerNames.Camera(camera.Name)).Distinct(StringComparer.Ordinal)),
            Calls = Calls,
        }.With(Section.Cameras, files.Lua ? [.. lines.Where(line => line.Trim().Length > 0), ""] : lines);
    }

    private static void Camera(IndentedTextWriter writer, MapCameras cameras, Camera camera)
    {
        var name = TriggerNames.Camera(camera.Name);
        void Field(string field, float value) =>
            writer.WriteCall("CameraSetupSetField", name, "CAMERA_FIELD_" + field, JassLiteral.Real(value), "0.0");

        writer.WriteSet(name, JassExpression.InvokeSpaced("CreateCameraSetup"));
        Field("ZOFFSET", camera.ZOffset);
        Field("ROTATION", camera.Rotation);
        Field("ANGLE_OF_ATTACK", camera.AngleOfAttack);
        Field("TARGET_DISTANCE", camera.TargetDistance);
        Field("ROLL", camera.Roll);
        Field("FIELD_OF_VIEW", camera.FieldOfView);
        Field("FARZ", camera.FarClippingPlane);
        if (cameras.UseNewFormat)
        {
            Field("NEARZ", camera.NearClippingPlane);
            Field("LOCAL_PITCH", camera.LocalPitch);
            Field("LOCAL_YAW", camera.LocalYaw);
            Field("LOCAL_ROLL", camera.LocalRoll);
        }

        if (cameras.FormatVersion >= MapCamerasFormatVersion.v3)
        {
            Field("DEPTH_OF_FIELD_DISTANCE", camera.DofDistance);
            Field("DEPTH_OF_FIELD_SCALE", camera.DofScale);
            Field("ZABSOLUTE", camera.PosAbsoluteZ);
        }

        writer.WriteCall(
            "CameraSetupSetDestPosition", name, JassLiteral.Real(camera.TargetPosition.X), JassLiteral.Real(camera.TargetPosition.Y), "0.0");
        if (cameras.FormatVersion >= MapCamerasFormatVersion.v3)
        {
            writer.WriteCall("BlzCameraSetupSetCameraType", name, JassLiteral.Int(camera.CameraType));
        }

        writer.WriteLine();
    }
}
