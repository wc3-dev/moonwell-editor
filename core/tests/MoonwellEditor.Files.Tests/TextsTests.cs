using System.Text.Json;
using System.Text.RegularExpressions;

namespace MoonwellEditor.Files.Tests;

/// <summary>The core's own texts, and the file they are in; the page's test checks the page's.</summary>
public sealed partial class TextsTests
{
    private static readonly string Source =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src"));

    // Every key and its text in the file's order, _about first. A key written twice is here twice.
    private static readonly List<(string Key, string Text)> Written = Read();

    [Fact]
    public void Fills_the_placeholders_given_and_leaves_the_rest()
    {
        Assert.Equal("There is no unit hfoo.", Texts.Get("error.noObject", ("kind", "unit"), ("id", "hfoo")));
        Assert.Equal("There is no unit {id}.", Texts.Get("error.noObject", ("kind", "unit")));
        Assert.Equal("Above World Editor's limit of 1.5.", Texts.Get("limit.above", ("limit", 1.5)));
        Assert.Equal("There is no unit {kind}.", Texts.Get("error.noObject", ("kind", "unit"), ("id", "{kind}")));
    }

    [Fact]
    public void A_missing_key_throws()
    {
        Assert.Throws<KeyNotFoundException>(() => Texts.Get("no.such"));
    }

    [Fact]
    public void The_file_starts_with_how_to_edit_it_then_has_every_key_once_in_order()
    {
        var keys = Written.Skip(1).Select(each => each.Key).ToList();

        Assert.Equal("_about", Written[0].Key);
        Assert.Equal(keys.Distinct().Order(StringComparer.Ordinal), keys);
    }

    [Fact]
    public void Each_key_has_a_text_whose_only_braces_are_placeholders()
    {
        foreach (var (key, text) in Written.Skip(1))
        {
            Assert.Matches(@"^[a-z][A-Za-z]*(\.[a-z][A-Za-z]*)+$", key);
            Assert.True(text.Length > 0, $"{key} has no text.");
            Assert.False(Placeholder().Replace(text, "").AsSpan().ContainsAny('{', '}'), $"{key} has a stray brace.");
        }
    }

    [Fact]
    public void Every_key_the_code_asks_for_is_in_the_file_and_every_key_is_asked_for()
    {
        var keys = Written.Skip(1).Select(each => each.Key).ToHashSet(StringComparer.Ordinal);
        var asked = new HashSet<string>(StringComparer.Ordinal);
        var files = Directory.EnumerateFiles(Source, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            foreach (Match match in Asked().Matches(code))
            {
                asked.Add(match.Groups[1].Value);
            }

            // The folders' names are asked for by their last part (Folders.F).
            foreach (Match match in Folder().Matches(code))
            {
                asked.Add("folder." + match.Groups[1].Value);
            }
        }

        foreach (var key in asked)
        {
            Assert.True(keys.Contains(key), $"The strings file has no {key}.");
        }

        foreach (var key in keys)
        {
            Assert.True(asked.Contains(key), $"No code asks for {key}.");
        }
    }

    private static List<(string Key, string Text)> Read()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Source, "MoonwellEditor.Files", "strings.json")));
        return [.. file.RootElement.EnumerateObject().Select(each => (each.Name, each.Value.GetString()!))];
    }

    // A key in a call, on its line or the next.
    [GeneratedRegex(@"Texts\.Get\(\s*""([a-zA-Z.]*[a-zA-Z])""")]
    private static partial Regex Asked();

    [GeneratedRegex(@"\bF\(""(\w+)""\)")]
    private static partial Regex Folder();

    [GeneratedRegex(@"\{\w+\}")]
    private static partial Regex Placeholder();
}
