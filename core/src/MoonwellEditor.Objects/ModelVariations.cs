using System.Globalization;

namespace MoonwellEditor.Objects;

/// <summary>
/// The models of a doodad's or a destructable's variations. A type with more than one has a file for each, with its number before the
/// extension, and its field names none of them: <c>Oak.mdl</c> stands for <c>Oak0.mdl</c>, <c>Oak1.mdl</c> and so on.
/// </summary>
public static class ModelVariations
{
    /// <summary>
    /// A model's path with its variation's number before the extension when there is more than one, and <c>.mdl</c> when it
    /// has none of a model's extensions.
    /// </summary>
    public static string PathOf(string path, int count, int variation)
    {
        var (stem, extension) = Split(path);
        return stem + (count > 1 ? variation.ToString(CultureInfo.InvariantCulture) : "") + (extension.Length > 0 ? extension : ".mdl");
    }

    /// <summary>The path that a field has for a variation's; null when that one does not have the number.</summary>
    /// <param name="path">The variation's path.</param>
    /// <param name="variation">Its number.</param>
    /// <param name="like">What the field has, which may be without an extension.</param>
    internal static string? FieldOf(string path, int variation, string like)
    {
        var (stem, extension) = Split(path);
        var number = variation.ToString(CultureInfo.InvariantCulture);
        return stem.EndsWith(number, StringComparison.Ordinal) ? stem[..^number.Length] + (Split(like).Extension.Length > 0 ? extension : "") : null;
    }

    /// <summary>The field that names the models of a kind's variations, and the one with how many there are; null for other kinds.</summary>
    internal static (string Model, string Count)? FieldsOf(ObjectKind kind) => kind switch
    {
        ObjectKind.Destructable => ("bfil", "bvar"),
        ObjectKind.Doodad => ("dfil", "dvar"),
        _ => null,
    };

    private static (string Stem, string Extension) Split(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.ToLowerInvariant() is ".mdl" or ".mdx" ? (path[..^extension.Length], extension) : (path, "");
    }
}
