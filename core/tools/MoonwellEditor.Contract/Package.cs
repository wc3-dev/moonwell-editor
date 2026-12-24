using System.Security.Cryptography;
using System.Text;
using MoonwellEditor.Core;

namespace MoonwellEditor.Contract;

/// <summary>
/// The bridge package, <c>contract/</c>: the types of every message, the rules both sides keep, samples of real answers for
/// the page's tests, and <c>bridge.id</c>, which is another one as soon as any of these is.
/// </summary>
public static class Package
{
    private const string Id = "bridge.id";

    /// <summary>Every file's text by its name (<c>samples/edit-a-unit.json</c>), with <c>\n</c> line ends.</summary>
    /// <param name="root">The repository's folder, whose map files and game data the samples are made from.</param>
    public static async Task<IReadOnlyDictionary<string, string>> Make(string root)
    {
        // It only says what its messages are, so it needs no settings.
        using var core = new EditorCore(new EditorHost { SettingsFolder = "" });
        var types = new TypeScriptWriter(core.Subjects, DocComments.OfProgram());
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["package.json"] = Manifest(),
            ["index.d.ts"] = types.Types(),
            ["index.js"] = types.Rules(),
        };
        foreach (var (name, text) in await Samples.Record(root))
        {
            files[$"samples/{name}.json"] = text;
        }

        var all = string.Concat(files.Select(file => $"{file.Key}\n{file.Value}\n"));
        files[Id] = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(all)));
        return files;
    }

    /// <summary>The names of the package's files in <paramref name="folder"/> now, as <see cref="Make"/> gives them.</summary>
    public static IReadOnlyList<string> Written(string folder) => !Directory.Exists(folder)
        ? []
        : [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))];

    private static string Manifest()
    {
        var version = typeof(EditorCore).Assembly.GetName().Version!.ToString(3);
        return $$"""
            {
              "name": "@wc3-dev/moonwell-editor-bridge",
              "version": "{{version}}",
              "description": "The messages between the Moonwell Editor's page and its core: types, shared rules and samples.",
              "license": "MIT",
              "type": "module",
              "exports": {
                ".": { "types": "./index.d.ts", "default": "./index.js" },
                "./samples/*.json": "./samples/*.json",
                "./bridge.id": "./bridge.id"
              }
            }

            """.ReplaceLineEndings("\n");
    }
}
