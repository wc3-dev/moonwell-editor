using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;

namespace MoonwellEditor.Imports;

/// <summary>
/// The files that the open map has besides its own, which World Editor shows in its Asset Manager: bringing them in, moving, replacing
/// and removing them, and writing them out.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="game">The game's own files.</param>
/// <param name="dialogs">Asks the user for files and folders; null where there is no window.</param>
public sealed class ImportsSubject(MapSubject map, IGameFiles game, IDialogs? dialogs = null) : Subject("imports")
{
    private FileUsers? _users;
    private readonly Dictionary<int, List<Kept>> _uploads = [];
    private readonly WeakReference<OpenMap?> _uploadsOf = new(null);
    private int _lastUpload;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of("list", List),
        Command.OfNullable<ChooseImportsArgs, IReadOnlyList<ChosenFile>>("choose", Choose),
        Command.Of<UploadArgs, int>("upload", Upload),
        Command.Of<AddImportsArgs, AddedImports>("add", Add),
        Command.Of<MoveImportsArgs, MovedImports>("move", Move),
        Command.Do<ImportPathsArgs>("remove", args => Edit((part, edit) => part.Remove(edit, args.Paths))),
        Command.Of<ImportPathsArgs, IReadOnlyList<ImportUses>>("uses", args => [.. args.Paths.Select(UsesOf)]),
        Command.OfNullable<ExportImportsArgs, ExportedImports>("export", Export),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(ImportsError), typeof(MapError), typeof(DialogError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(ImportRules)];

    private ImportsPart Part
    {
        get
        {
            var part = map.Need().Part<ImportsPart>();
            part.ReadAgain();
            return part;
        }
    }

    private FileUsers Users => _users?.Map == map.Need() ? _users : _users = new FileUsers(map.Need());

    private IDialogs Window => dialogs ?? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));

    private ImportsView List()
    {
        var part = Part;
        var sizes = map.Need().Store.Sizes();
        return new ImportsView(
            [
                .. part.Files.Values
                    .Where(file => !map.Need().Store.IsMap(file.Path))
                    .OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
                    .Select(file => ImportedFile.Of(file, file.Content.SizeIn(sizes))),
            ],
            part.Problem,
            map.Need().Store.ImportFolder);
    }

    // Null when the user chose none.
    private IReadOnlyList<ChosenFile>? Choose(ChooseImportsArgs args)
    {
        return (args.Paths ?? Ask()) is { } paths ? [.. DiskFiles.Gather(paths, args.Into).Where(IsWanted)] : null;

        bool IsWanted(ChosenFile file) =>
            args.Extensions == null || args.Extensions.Contains(Path.GetExtension(file.Source), StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<string>? Ask()
        {
            if (!args.Folder)
            {
                return Window.AskFiles(Texts.Get("choose.imports"), args.Extensions);
            }

            string[]? folder = Window.AskFolder(Texts.Get("choose.importFolder")) is { } path ? [path] : null;
            return folder;
        }
    }

    // What the page has of a file it was given: a browser does not say where the file is. It waits outside the memory.
    private int Upload(UploadArgs args)
    {
        if (!IsOfUploads(map.Need()))
        {
            _uploadsOf.SetTarget(map.Need());
            _uploads.Clear();
        }

        var number = args.Upload ?? ++_lastUpload;
        if (args.Upload == null)
        {
            _uploads[number] = [];
        }
        else if (!_uploads.ContainsKey(number))
        {
            // The pieces before it went with another map. What is left is not the file.
            throw new RefusedException(ImportsError.Disk, Texts.Get("imports.notWhole"));
        }

        _uploads[number].Add(Part.Keep(args.Bytes));
        return number;
    }

    // One edit for all. A file that cannot be imported is left out, and the others are not held up by it.
    private AddedImports Add(AddImportsArgs args)
    {
        var added = new List<string>();
        var left = new List<LeftImport>();
        var come = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            Edit((part, edit) =>
            {
                foreach (var file in args.Files)
                {
                    try
                    {
                        // One may take the place of a file of the map, but not of one that comes with it.
                        var replace = args.Replace && !come.Contains(ImportPath.Normal(file.Path));
                        var path = part.Put(edit, file.Path, BytesOf(part, file), replace);
                        added.Add(path);
                        come.Add(path);
                    }
                    catch (RefusedException refused) when (refused.Code is ImportsError.BadPath or ImportsError.PathTaken or ImportsError.Disk)
                    {
                        left.Add(new LeftImport(file.Path, refused.Code is ImportsError.PathTaken, refused.Message));
                    }
                }
            });
        }
        finally
        {
            // The page gives a file anew when it asks again.
            args.Files.Select(file => file.Upload).OfType<int>().ToList().ForEach(number => _uploads.Remove(number));
        }

        return new AddedImports(added, left);
    }

    // The map is not kept from going when another one is opened.
    private bool IsOfUploads(OpenMap one) => _uploadsOf.TryGetTarget(out var of) && of == one;

    private byte[] BytesOf(ImportsPart part, NewImport file) =>
        file.Source is { } source ? DiskFiles.Read(source)
        : file.Upload is { } number && IsOfUploads(map.Need()) && _uploads.TryGetValue(number, out var parts)
            ? parts.Count == 1 ? part.Read(parts[0]) : [.. parts.SelectMany(part.Read)]
        : throw new RefusedException(ImportsError.Disk, Texts.Get("imports.notOnDisk", ("path", file.Path)));

    private ImportUses UsesOf(string path)
    {
        var name = ImportPath.Of(ImportPath.Normal(path)).Name;
        return new ImportUses(path, Users.Of(name), Enum.GetValues<GraphicsMode>().Any(mode => game.Has(name, mode)));
    }

    private MovedImports Move(MoveImportsArgs args)
    {
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in args.Files)
        {
            var place = ImportPath.Of(ImportPath.Normal(file.Path));
            paths[file.Path] = (place with
            {
                Mode = file.Mode ?? place.Mode,
                Teen = file.Teen ?? place.Teen,
                Locale = file.Locale ?? place.Locale,
                Name = file.Name == null ? place.Name : ImportPath.Normal(file.Name),
            }).ToString();
        }

        Edit((part, edit) => part.Move(edit, paths));

        // Another file can have the name still.
        var names = ImportsPart.NamesIn(Part.Files);
        var left = paths.Keys.Select(path => ImportPath.Of(ImportPath.Normal(path)).Name)
            .Where(name => !names.Contains(FilePaths.Key(name, null)))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return new MovedImports([.. paths.Values], [.. left.SelectMany(Users.OfPath)]);
    }

    // Null when the user did not say where to.
    private ExportedImports? Export(ExportImportsArgs args)
    {
        var part = Part;
        var files = args.Paths.Select(part.Need).ToList();
        if (files is [var only] && args.Folder == null)
        {
            var bytes = part.Read(only) ?? throw new RefusedException(ImportsError.NoFile, Texts.Get("imports.noFile", ("path", only.Path)));
            var name = only.Path[(only.Path.LastIndexOf('\\') + 1)..];
            if ((args.File ?? Window.AskNewFile(
                Texts.Get("choose.export"), Path.GetFileNameWithoutExtension(name), [Path.GetExtension(name)])) is not { } file)
            {
                return null;
            }

            DiskFiles.Write(file, bytes);
            return new ExportedImports(file, []);
        }

        if ((args.Folder ?? Window.AskFolder(Texts.Get("choose.exportFolder"))) is not { } folder)
        {
            return null;
        }

        var left = new List<LeftImport>();
        foreach (var file in files)
        {
            if (ProblemWith(file) is { } problem)
            {
                left.Add(new LeftImport(file.Path, false, problem));
            }
        }

        return new ExportedImports(folder, left);

        // One that cannot be read keeps no other from being exported.
        string? ProblemWith(Import file)
        {
            try
            {
                return part.Read(file) is { } bytes
                    ? DiskFiles.Write(folder, file.Path, bytes)
                    : Texts.Get("imports.noFile", ("path", file.Path));
            }
            catch (RefusedException refused) when (refused.Code is ImportsError.Disk)
            {
                return refused.Message;
            }
        }
    }

    private void Edit(Action<ImportsPart, Edit> make)
    {
        var part = Part;
        map.Need().Do(part, edit => make(part, edit));
    }
}

/// <summary>What the page needs to know of imported files.</summary>
public static class ImportRules
{
    /// <summary>
    /// The folders that have a place of their own in a map. One that is imported goes there and not into another folder: its files
    /// come from a map, or are laid out for one.
    /// </summary>
    public static IReadOnlyList<string> Roots { get; } =
        [ImportList.Folder.TrimEnd('\\'), "war3campImported", "_HD.w3mod", "_DE.w3mod", "_Teen.w3mod", "_Locales"];

    /// <summary>The languages that a file can be for.</summary>
    public static IReadOnlyList<string> Locales { get; } =
        ["enUS", "deDE", "esES", "frFR", "itIT", "koKR", "plPL", "ruRU", "zhCN", "zhTW", "esMX", "ptBR"];
}

/// <summary>What <c>imports.choose</c> takes: what to look for on the computer. Nothing is imported yet.</summary>
/// <param name="Folder">Whether to ask for a folder with all that is in it, else for files.</param>
/// <param name="Into">The folder of the map the files go to (<c>war3mapImported</c>); empty for none.</param>
/// <param name="Paths">The files and folders; null to ask the user, where there is a window.</param>
/// <param name="Extensions">What the files can be (<c>.wav</c>), when only some kinds are of use. Others are left out.</param>
public sealed record ChooseImportsArgs(
    bool Folder, string Into, IReadOnlyList<string>? Paths = null, IReadOnlyList<string>? Extensions = null);

/// <summary>A file on the computer that can be imported.</summary>
/// <param name="Source">Its full path.</param>
/// <param name="Path">The path it gets in the map.</param>
public sealed record ChosenFile(string Source, string Path);

/// <summary>
/// What <c>imports.upload</c> takes: a file the page was given, such as one dropped on it, or a piece of it. It gives a number for the
/// file, which <c>imports.add</c> takes once all of it is there.
/// </summary>
/// <param name="Bytes">The piece.</param>
/// <param name="Upload">The number the first piece got; null for that one.</param>
public sealed record UploadArgs(byte[] Bytes, int? Upload = null);

/// <summary>What <c>imports.add</c> takes. All of it is one edit.</summary>
/// <param name="Files">The files.</param>
/// <param name="Replace">Whether they take the place of imported files with the same paths; one that may not is left out.</param>
public sealed record AddImportsArgs(IReadOnlyList<NewImport> Files, bool Replace = false);

/// <summary>A file to import: one on the computer, or one that the page sent.</summary>
/// <param name="Path">Its path in the map.</param>
/// <param name="Source">Its full path on the computer.</param>
/// <param name="Upload">The number that <c>imports.upload</c> gave it.</param>
public sealed record NewImport(string Path, string? Source = null, int? Upload = null);

/// <summary>What came of <c>imports.add</c>.</summary>
/// <param name="Added">The paths of the files that the map has now.</param>
/// <param name="Left">The files that were left out.</param>
public sealed record AddedImports(IReadOnlyList<string> Added, IReadOnlyList<LeftImport> Left);

/// <summary>A file that something was not done with.</summary>
/// <param name="Path">Its path in the map.</param>
/// <param name="Taken">Whether that is because the map has a file there already.</param>
/// <param name="Reason">Why, for the user.</param>
public sealed record LeftImport(string Path, bool Taken, string Reason);

/// <summary>
/// What <c>imports.move</c> takes. All of it is one edit; when one file cannot be moved, none is. What names a file follows it, but for
/// the user's own texts and what is in other files.
/// </summary>
/// <param name="Files">The files.</param>
public sealed record MoveImportsArgs(IReadOnlyList<MovedImport> Files);

/// <summary>Where an imported file goes. What is null stays as it is.</summary>
/// <param name="Path">Its path in the map.</param>
/// <param name="Name">The path that object data name it by.</param>
/// <param name="Mode">The graphics mode it is for.</param>
/// <param name="Teen">Whether it is for the game's version for teenagers.</param>
/// <param name="Locale">The language it is for; empty for all.</param>
public sealed record MovedImport(string Path, string? Name = null, ImportMode? Mode = null, bool? Teen = null, string? Locale = null);

/// <summary>What came of <c>imports.move</c>.</summary>
/// <param name="Paths">The new paths, in the order asked.</param>
/// <param name="Behind">What names a file by a path that it does not have any more.</param>
public sealed record MovedImports(IReadOnlyList<string> Paths, IReadOnlyList<FileUse> Behind);

/// <summary>What names an imported file.</summary>
/// <param name="Path">The file's path in the map.</param>
/// <param name="Uses">What names it.</param>
/// <param name="OfGame">Whether the game has a file of the same path, which this one takes the place of in the map.</param>
public sealed record ImportUses(string Path, IReadOnlyList<FileUse> Uses, bool OfGame);

/// <summary>Imported files, by their paths in the map.</summary>
/// <param name="Paths">The paths.</param>
public sealed record ImportPathsArgs(IReadOnlyList<string> Paths);

/// <summary>
/// What <c>imports.export</c> takes. One file goes to a file, and several to a folder, where they keep their paths in the map.
/// </summary>
/// <param name="Paths">The files' paths in the map.</param>
/// <param name="File">The file that one is written to, over one that is there. Null to ask the user, where there is a window.</param>
/// <param name="Folder">The folder that several go to, or one that keeps its path. A file that is there already stays.</param>
public sealed record ExportImportsArgs(IReadOnlyList<string> Paths, string? File = null, string? Folder = null);

/// <summary>What came of <c>imports.export</c>.</summary>
/// <param name="Path">The file or the folder written to.</param>
/// <param name="Left">The files that were not written.</param>
public sealed record ExportedImports(string Path, IReadOnlyList<LeftImport> Left);

/// <summary>The files the map has besides its own.</summary>
/// <param name="Files">The files, sorted by their paths.</param>
/// <param name="Problem">Why they cannot be edited, for the user; null when they can.</param>
/// <param name="Folder">The folder World Editor puts an imported file in, unless the user says otherwise.</param>
public sealed record ImportsView(IReadOnlyList<ImportedFile> Files, string? Problem, string Folder);

/// <summary>What an imported file is, by its extension.</summary>
public enum ImportKind
{
    /// <summary>A model.</summary>
    Model,

    /// <summary>An icon, a texture or another picture.</summary>
    Picture,

    /// <summary>A sound or a piece of music.</summary>
    Sound,

    /// <summary>The script of an AI.</summary>
    AiScript,

    /// <summary>What World Editor's AI Editor works on.</summary>
    AiData,

    /// <summary>Text: a script, a table, a layout of the game's interface.</summary>
    Text,

    /// <summary>What a script had the game write.</summary>
    Preload,

    /// <summary>Anything else.</summary>
    Other,
}

/// <summary>A file that the map has besides its own.</summary>
/// <param name="Path">Its whole path in the map, which tells it from the others.</param>
/// <param name="Name">The path that object data name it by: the whole one without the folders for a mode, teenagers and a language.</param>
/// <param name="Mode">The graphics mode it is for.</param>
/// <param name="Teen">Whether it is for the game's version for teenagers.</param>
/// <param name="Locale">The language it is for (<c>deDE</c>); empty for all.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Size">Its size in bytes; null when the map lists it and does not have it.</param>
public sealed record ImportedFile(string Path, string Name, ImportMode Mode, bool Teen, string Locale, ImportKind Kind, long? Size)
{
    internal static ImportedFile Of(Import file, long? size)
    {
        var place = ImportPath.Of(file.Path);

        // A path can have it in other letters.
        var locale = ImportRules.Locales.FirstOrDefault(each => each.Equals(place.Locale, StringComparison.OrdinalIgnoreCase)) ?? place.Locale;
        return new ImportedFile(file.Path, place.Name, place.Mode, place.Teen, locale, KindOf(file.Path), size);
    }

    internal static ImportKind KindOf(string path) => System.IO.Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".mdx" or ".mdl" => ImportKind.Model,
        ".blp" or ".dds" or ".tga" or ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff" or ".gif" => ImportKind.Picture,
        ".wav" or ".mp3" or ".ogg" or ".flac" => ImportKind.Sound,
        ".ai" => ImportKind.AiScript,
        ".wai" => ImportKind.AiData,
        ".txt" or ".slk" or ".j" or ".lua" or ".fdf" or ".toc" or ".ini" or ".json" or ".xml" or ".html" or ".md" => ImportKind.Text,
        ".pld" => ImportKind.Preload,
        _ => ImportKind.Other,
    };
}
