using System.Text.RegularExpressions;
using MoonwellEditor.Files;

namespace MoonwellEditor.Imports;

/// <summary>The graphics modes the game shows an imported file in.</summary>
public enum ImportMode
{
    /// <summary>All of them, unless there is another file for one.</summary>
    Any,

    /// <summary>Reforged.</summary>
    Hd,

    /// <summary>Definitive Edition.</summary>
    De,
}

/// <summary>
/// The path of an imported file in a map, taken apart: the game keeps the files for one graphics mode, for its version for
/// teenagers and for one language in folders of their own, in front of the path that object data names the file by.
/// </summary>
/// <param name="Mode">The graphics mode it is for.</param>
/// <param name="Teen">Whether it is for the version for teenagers.</param>
/// <param name="Locale">The language it is for (<c>deDE</c>); empty for all.</param>
/// <param name="Name">The path that the map's data name it by (<c>war3mapImported\BTNSword.blp</c>).</param>
public sealed partial record ImportPath(ImportMode Mode, bool Teen, string Locale, string Name)
{
    // The game takes no longer one.
    private const int Longest = 259;

    private const string Hd = @"_HD.w3mod\";
    private const string De = @"_DE.w3mod\";
    private const string ForTeens = @"_Teen.w3mod\";

    /// <summary>Takes a path apart. What is not as World Editor puts it together stays in the name.</summary>
    public static ImportPath Of(string path)
    {
        var rest = path;
        var mode = Take(Hd) ? ImportMode.Hd : Take(De) ? ImportMode.De : ImportMode.Any;
        var teen = Take(ForTeens);
        var locale = Language().Match(rest);
        return new ImportPath(mode, teen, locale.Groups[1].Value, rest[locale.Length..]);

        bool Take(string folder)
        {
            var there = rest.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
            rest = there ? rest[folder.Length..] : rest;
            return there;
        }
    }

    /// <summary>The whole path.</summary>
    public override string ToString() =>
        (Mode switch { ImportMode.Hd => Hd, ImportMode.De => De, _ => "" })
        + (Teen ? ForTeens : "")
        + (Locale.Length > 0 ? $@"_Locales\{Locale}.w3mod\" : "")
        + Name;

    /// <summary>A path as the map has it: with backslashes, and none in front.</summary>
    public static string Normal(string path) => path.Trim().Replace('/', '\\').TrimStart('\\');

    /// <summary>
    /// Whether a file is one of the map's own, which its editors write. <c>war3mapPreview.tga</c> is not: it is there only when the
    /// user imported it.
    /// </summary>
    public static bool IsOwn(string path) => Own().IsMatch(path);

    /// <summary>Why no file can be imported with a path, for the user; null when one can.</summary>
    /// <param name="path">The path, as <see cref="Normal"/> gives it.</param>
    public static string? ProblemOf(string path)
    {
        if (IsOwn(path))
        {
            return Texts.Get("imports.own", ("path", path));
        }

        // The game's archives find a file by the letters of its path, which are ASCII in every map that was looked at.
        var strange = path.FirstOrDefault(letter => letter is < ' ' or > '~' || "<>:\"|?*".Contains(letter));
        return path.Length > Longest ? Texts.Get("imports.long", ("path", path), ("most", Longest))
            : strange != default ? Texts.Get("imports.letter", ("path", path), ("letter", strange))
            : !IsSafe(path) ? Texts.Get("imports.badPath", ("path", path))
            : null;
    }

    /// <summary>
    /// Whether a path is below a folder that a file is written to, and can be a file's in Windows. A map from elsewhere can hold any.
    /// </summary>
    public static bool IsSafe(string path) => path.Split('\\').All(part =>
        part.Length > 0 && part[0] != '.' && part[^1] is not ('.' or ' ') && !Device().IsMatch(part)
        && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);

    [GeneratedRegex(@"^_Locales\\([a-z]{2}[a-z]{2})\.w3mod\\", RegexOptions.IgnoreCase)]
    private static partial Regex Language();

    [GeneratedRegex(
        @"^(war3map(skin|units|misc|extra|map|path)?\.[^\\]+|war3campaign\.[^\\]+|conversation\.json|scripts\\war3map\.(j|lua)|\((listfile|attributes|signature)\))$",
        RegexOptions.IgnoreCase)]
    private static partial Regex Own();

    [GeneratedRegex(@"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Device();
}
