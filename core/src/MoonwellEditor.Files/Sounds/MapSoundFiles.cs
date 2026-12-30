namespace MoonwellEditor.Files.Sounds;

/// <summary>The sound files that a map has itself, by the paths that its sounds have.</summary>
/// <param name="read">Gives a file of the map, by its path with backslashes; null for none. One that cannot be read counts as none.</param>
/// <param name="all">Gives the paths of the map's files with an extension (<c>.wav</c>).</param>
public sealed class MapSoundFiles(Func<string, byte[]?> read, Func<string, IReadOnlyList<string>> all)
{
    // Those that are for one graphics mode, teenagers or a language, by the paths that a sound has for them.
    private readonly Lazy<ILookup<string, string>> _forSome = new(() => SoundFile.Extensions.SelectMany(all)
        .Select(path => (Path: path, ImportPath.Of(path).Name))
        .Where(file => file.Path.Length != file.Name.Length)
        .ToLookup(file => file.Name, file => file.Path, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// The file of a map that the game plays for a path; null when the map has none. The extension does not count, as seen in the game
    /// (3.0.1), and a map's file comes before the game's own. Of several it is Definitive Edition's, then the one for all, and then one
    /// for another graphics mode, teenagers or a language.
    /// </summary>
    /// <param name="path">The path, with either slash.</param>
    /// <returns>Its path, with backslashes, and what is in it.</returns>
    public (string Path, byte[] Bytes)? Find(string path)
    {
        var plain = GameSounds.PlainOf(path);
        var names = SoundFile.Extensions.Select(extension => plain + extension).Prepend(path).Select(each => each.Replace('/', '\\')).ToList();
        var forDe = names.Select(name => new ImportPath(ImportMode.De, Teen: false, Locale: "", name).ToString());
        foreach (var each in forDe.Concat(names).Concat(names.SelectMany(name => _forSome.Value[name])))
        {
            // An archive may not give a file it lists (a protected map's bogus entry).
            if (MissingFiles.OrNull(() => read(each)) is { } bytes)
            {
                return (each, bytes);
            }
        }

        return null;
    }
}
