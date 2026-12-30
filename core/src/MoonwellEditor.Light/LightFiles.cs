using Moonwell.ModelFiles;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Light;

/// <summary>Lights in files outside the map, as World Editor's Light Editor has them too.</summary>
internal static class LightFiles
{
    private const string Text = ".mdl";
    private const string Binary = ".mdx";

    /// <summary>What such a file can be.</summary>
    public static readonly IReadOnlyList<string> Extensions = [Text, Binary];

    /// <summary>Reads a light for a map, which has it as text.</summary>
    /// <exception cref="RefusedException"><see cref="LightError.NotALight"/>.</exception>
    public static byte[] Read(string path)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new RefusedException(LightError.NotALight, Texts.Get("light.noFile", ("path", path)), exception);
        }

        var model = LightDay.Read(bytes);
        if (model?.Lights.Any(light => light.Type == LightType.Directional) != true)
        {
            throw new RefusedException(LightError.NotALight, Texts.Get("light.notALight", ("name", Path.GetFileName(path))));
        }

        return model.Format == LightModelFormat.Mdl ? bytes : model.ConvertTo(LightModelFormat.Mdl).Write();
    }

    /// <summary>Writes a light, as text unless the path is a binary model's, and gives its path.</summary>
    /// <exception cref="RefusedException"><see cref="LightError.NotExported"/>.</exception>
    public static string Write(string path, LightModel model)
    {
        var format = Path.GetExtension(path).Equals(Binary, StringComparison.OrdinalIgnoreCase) ? LightModelFormat.Mdx : LightModelFormat.Mdl;
        if (format == LightModelFormat.Mdx && model.Lights.Any(light => LightDay.Changes(light.ShadowIntensity)))
        {
            throw new RefusedException(LightError.NotExported, Texts.Get("light.mdxShadow"));
        }

        try
        {
            File.WriteAllBytes(path, (model.Format == format ? model : model.ConvertTo(format)).Write());
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new RefusedException(LightError.NotExported, Texts.Get("light.notWritten", ("error", exception.Message)), exception);
        }
    }
}
