using System.Text.RegularExpressions;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.Session;

namespace MoonwellEditor.Imports;

/// <summary>What of an open map names which of its files. Each part is asked again only when it has changed.</summary>
internal sealed partial class FileUsers(OpenMap map)
{
    private const string Portrait = "_portrait";
    private const string Disabled = "dis";

    private readonly Dictionary<IMapPart, ((int Part, int Strings, int Uses) Version, ILookup<string, FileUse> Uses)> _uses = [];

    /// <summary>The map.</summary>
    public OpenMap Map => map;

    /// <summary>
    /// Whatever names a file. A portrait and a button that cannot be clicked are not named themselves: the game finds them by the model
    /// and the icon they belong to. A sound is also named by its path with the extension of another kind, where that stands for it.
    /// </summary>
    /// <param name="name">The path that the map's data name it by.</param>
    public IReadOnlyList<FileUse> Of(string name) => Of(name, withOwners: true);

    /// <summary>What names a path itself, and not only a model or an icon that the file at the path belongs to.</summary>
    /// <inheritdoc cref="Of(string)"/>
    public IReadOnlyList<FileUse> OfPath(string name) => Of(name, withOwners: false);

    private IReadOnlyList<FileUse> Of(string name, bool withOwners)
    {
        var key = FilePaths.Key(name, null);
        var file = key[(key.LastIndexOf('\\') + 1)..];
        var model = withOwners ? key.Replace(Portrait + "|", "|", StringComparison.Ordinal) : key;
        var button = withOwners && IsDisabled().IsMatch(key) ? @"\" + file[Disabled.Length..] : null;
        var imports = map.Part<ImportsPart>();
        var sounds = SoundFile.IsNamedSo(name)
            ? SoundFile.Extensions.Select(extension => Path.ChangeExtension(key, extension))
                .Where(other => other != key && FilePaths.OfSound(other).TakeWhile(each => each != key).All(each => !imports.Has(each)))
                .ToList()
            : [];
        return
        [
            .. from part in map.Parts
               let uses = UsesIn(part)
               from use in uses[key]
                   .Concat(model == key ? [] : uses[model])
                   .Concat(sounds.SelectMany(other => uses[other]))
                   .Concat(button == null ? [] : uses.Where(each => (@"\" + each.Key).EndsWith(button, StringComparison.Ordinal)).SelectMany(each => each))
               select use,
        ];
    }

    private ILookup<string, FileUse> UsesIn(IMapPart part)
    {
        var version = (map.VersionOf(part), map.VersionOf(map.Strings), part.FileUsesVersion);
        if (!_uses.TryGetValue(part, out var known) || known.Version != version)
        {
            var uses = from use in part.FileUses()
                       from key in KeysOf(use.File)
                       select (key, use);
            known = (version, uses.ToLookup(each => each.key, each => each.use, StringComparer.Ordinal));
            _uses.Remove(part);
            if (!part.MissedUses)
            {
                _uses[part] = known;
            }
        }

        return known.Uses;
    }

    /// <summary>The keys of a path that some data have. One without an extension can stand for a model or for a picture.</summary>
    internal static IEnumerable<string> KeysOf(string path) => Path.HasExtension(path)
        ? [FilePaths.Key(path, null)]
        : [FilePaths.Key(path, null), FilePaths.Key(path, AssetKind.Model), FilePaths.Key(path, AssetKind.Texture)];

    // The icon of a button that cannot be clicked: in the game's folder for those, or called as World Editor's are.
    [GeneratedRegex(@"(^|\\)(commandbuttonsdisabled\\dis|dis(btn|pas|atc|upg))[^\\]*\|picture$")]
    private static partial Regex IsDisabled();
}
