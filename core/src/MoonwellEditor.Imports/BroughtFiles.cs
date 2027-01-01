using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;

namespace MoonwellEditor.Imports;

/// <summary>
/// Brings files of one map into another: those that some names lead to, and what these name in turn, as a model does with its textures.
/// <para>
/// Where the other map has a different file by a name, the one that is brought gets another name, of the same length: the models have their
/// textures' names in places of a fixed size. The map that it is from has it by that name from then on, and its objects follow, so it
/// must be one that is only read. A file that stands for one of the game's cannot have another name: there the one stays that came first.
/// </para>
/// </summary>
public static class BroughtFiles
{
    // What a name's first letter becomes.
    private const string Others = "0123456789abcdefghijklmnopqrstuvwxyz";

    /// <summary>The files that some names lead to, and how many bytes they have: what <see cref="Bring"/> would bring.</summary>
    /// <param name="from">The map that they are from.</param>
    /// <param name="names">The names, as data have them.</param>
    /// <param name="game">The game's own files.</param>
    public static (int Count, long Size) Needed(OpenMap from, IEnumerable<string> names, IGameFiles game)
    {
        var files = Found(from.Part<ImportsPart>(), names, game);
        return (files.Count, files.Sum(file => (long)file.Bytes.Length));
    }

    /// <summary>
    /// Tells of some names of files whether one that they lead to is not in another map. One that stands for the game's own does not count:
    /// there that one shows in its place.
    /// </summary>
    /// <param name="from">The map that the files are from.</param>
    /// <param name="to">The map that would need them.</param>
    /// <param name="names">All names that will be asked of, as data have them.</param>
    /// <param name="game">The game's own files.</param>
    public static Func<IEnumerable<string>, bool> Lacking(OpenMap from, OpenMap to, IEnumerable<string> names, IGameFiles game)
    {
        var target = to.Part<ImportsPart>();
        var files = Found(from.Part<ImportsPart>(), names, game).ToLookup(file => IsGames(ImportsPart.NameOf(file.Path), game)
            || (MissingFiles.OrNull(() => target.ReadImport(file.Path)) is { } there && FileBytes.Same(there, file.Bytes)));
        var lacking = files[false].Select(KeyOf).ToHashSet(StringComparer.Ordinal);

        // A file that is there can name one that is not.
        while (files[true].Where(file => !lacking.Contains(KeyOf(file)) && IsLacking(file.Names)).ToList() is { Count: > 0 } more)
        {
            lacking.UnionWith(more.Select(KeyOf));
        }

        return IsLacking;

        bool IsLacking(IEnumerable<string> names) => lacking.Count > 0 && names.SelectMany(FileUsers.KeysOf).Any(lacking.Contains);

        static string KeyOf(Brought file) => FilePaths.Key(ImportsPart.NameOf(file.Path), null);
    }

    /// <summary>Those of some files of a map that stand for the game's own, by their paths.</summary>
    /// <param name="from">The map.</param>
    /// <param name="names">The names that lead to the files.</param>
    /// <param name="game">The game's own files.</param>
    public static IReadOnlyList<string> InPlaceOfGames(OpenMap from, IEnumerable<string> names, IGameFiles game) =>
        [.. Found(from.Part<ImportsPart>(), names, game).Select(file => file.Path).Where(path => IsGames(ImportsPart.NameOf(path), game))];

    /// <summary>Brings the files.</summary>
    /// <param name="from">The map that they are from, which is not saved.</param>
    /// <param name="to">The map that gets them.</param>
    /// <param name="names">The names, as data have them. Those of files that the map does not have count for nothing.</param>
    /// <param name="game">The game's own files.</param>
    /// <returns>The paths of those that could not come along.</returns>
    public static IReadOnlyList<string> Bring(OpenMap from, OpenMap to, IEnumerable<string> names, IGameFiles game)
    {
        var (source, target) = (from.Part<ImportsPart>(), to.Part<ImportsPart>());
        var left = new List<string>();
        var files = Found(source, names, game);
        var renamed = Renames(files, source, target, game);
        if (renamed.Count > 0)
        {
            try
            {
                from.Do(source, edit => source.Move(edit, renamed));
            }
            catch (RefusedException)
            {
                // It has one that cannot be moved, as an archive has with a file for each language.
                left.AddRange(renamed.Keys);
                files.RemoveAll(file => renamed.ContainsKey(file.Path));
                renamed.Clear();
            }
        }

        var stems = StemsOf(renamed);
        to.Do(target, edit =>
        {
            foreach (var file in files)
            {
                var path = renamed.GetValueOrDefault(file.Path, file.Path);
                var bytes = file.With(stems);
                if (target.ReadImport(path) is { } there ? !FileBytes.Same(there, bytes) : target.ProblemAt(path) != null || !CanPut(edit, path, bytes))
                {
                    left.Add(file.Path);
                }
            }
        });
        return left;

        // A folder there can have the name of a file here.
        bool CanPut(Edit edit, string path, byte[] bytes)
        {
            try
            {
                target.Put(edit, path, bytes);
                return true;
            }
            catch (RefusedException)
            {
                return false;
            }
        }
    }

    // The files that some names lead to, each once: those that the names say, then those that these name, and so on.
    private static List<Brought> Found(ImportsPart source, IEnumerable<string> names, IGameFiles game)
    {
        var (found, seen) = (new List<Brought>(), new HashSet<string>(StringComparer.Ordinal));
        List<(string Name, string Key)> asked = Unseen(names);
        source.FindNamed(asked.Select(each => each.Name));
        bool? stands = null;
        while (asked.Count > 0)
        {
            var byKey = source.Files.Values.ToLookup(file => FilePaths.Key(ImportsPart.NameOf(file.Path), null), StringComparer.Ordinal);

            // Of the game's models it matters only what they show of the map's own, in the place of the game's.
            stands ??= byKey.Any(file => IsGames(ImportsPart.NameOf(file.First().Path), game));
            List<Import> files = [.. asked.SelectMany(each => byKey[each.Key])];
            var bytes = source.ReadReadable(files);
            var next = new List<string>();
            foreach (var file in files.Where(file => bytes.ContainsKey(file.Path)))
            {
                var named = ImportsPart.NamesFiles(file.Path) ? FileNamesIn.Bytes(bytes[file.Path]) : [];
                found.Add(new Brought(file.Path, bytes[file.Path], named));
                next.AddRange(named);
            }

            if (stands.Value)
            {
                next.AddRange(asked.Where(each => FilePaths.IsModel(each.Key) && !byKey.Contains(each.Key)).SelectMany(each => NamesInGames(each.Name, game)));
            }

            asked = Unseen(next);
            source.FindNamed(asked.Select(each => each.Name));
        }

        return found;

        List<(string, string)> Unseen(IEnumerable<string> names) =>
            [.. from name in names from key in FileUsers.KeysOf(name) where seen.Add(key) select (name, key)];
    }

    // What one of the game's models names, in any graphics mode.
    private static IEnumerable<string> NamesInGames(string model, IGameFiles game) => Enum.GetValues<GraphicsMode>()
        .Select(mode => game.File(Path.HasExtension(model) ? model : model + ".mdl", mode)).OfType<byte[]>()
        .SelectMany(bytes => FileNamesIn.Bytes(bytes)).Distinct(StringComparer.OrdinalIgnoreCase);

    private static bool IsGames(string name, IGameFiles game) => Enum.GetValues<GraphicsMode>().Any(mode => game.Has(name, mode));

    // The new paths of the files whose place in the other map is taken by a different one, by those that they have. One that names such a
    // file is a different one then too.
    private static Dictionary<string, string> Renames(IReadOnlyList<Brought> files, ImportsPart source, ImportsPart target, IGameFiles game)
    {
        var renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var taken = ImportsPart.NamesIn(target.Files);
        taken.UnionWith(ImportsPart.NamesIn(source.Files));
        while (true)
        {
            var stems = StemsOf(renamed);
            var other = files.FirstOrDefault(file => !renamed.ContainsKey(file.Path) && !IsGames(ImportsPart.NameOf(file.Path), game)
                && MissingFiles.OrNull(() => target.ReadImport(file.Path)) is { } there && !FileBytes.Same(there, file.With(stems)));
            if (other == null)
            {
                return renamed;
            }

            // The models of a type's variations keep names that differ by their number only, and what stands for a file in one graphics
            // mode goes with that.
            var family = files.Where(file => FamilyOf(file.Path) == FamilyOf(other.Path)).Select(file => file.Path).ToList();
            var letter = Others.Select(each => (char?)each).FirstOrDefault(each => family.TrueForAll(path =>
                !taken.Contains(FilePaths.Key(ImportsPart.NameOf(Lettered(path, each!.Value)), null)) && !target.Has(Lettered(path, each.Value))));
            foreach (var path in family)
            {
                // With no letter left it keeps its name, and stays behind.
                renamed[path] = letter is { } free ? Lettered(path, free) : path;
                taken.Add(FilePaths.Key(ImportsPart.NameOf(renamed[path]), null));
            }
        }
    }

    // A file's name with another first letter, in the same folder.
    private static string Lettered(string path, char letter)
    {
        var at = path.LastIndexOf('\\') + 1;
        return $"{path[..at]}{letter}{path[(at + 1)..]}";
    }

    private static string FamilyOf(string path) =>
        Path.ChangeExtension(ImportsPart.NameOf(path), null).TrimEnd([.. Others[..10]]).ToLowerInvariant();

    // The names without their extensions, before and after: a model can name a picture as one of another kind.
    private static Dictionary<string, string> StemsOf(Dictionary<string, string> renamed) => renamed
        .Where(each => each.Key != each.Value)
        .Select(each => (Before: StemOf(each.Key), Now: StemOf(each.Value)))
        .DistinctBy(each => each.Before, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(each => each.Before, each => each.Now, StringComparer.OrdinalIgnoreCase);

    private static string StemOf(string path) => Path.ChangeExtension(ImportsPart.NameOf(path), null);

    // A file that is brought, and the names of others in it.
    private sealed record Brought(string Path, byte[] Bytes, IReadOnlyCollection<string> Names)
    {
        // What is in it once some of the files that it names have other names.
        public byte[] With(Dictionary<string, string> stems) =>
            Names.Count > 0 && stems.Count > 0 ? FileNamesIn.Renamed(Bytes, stems) : Bytes;
    }
}
