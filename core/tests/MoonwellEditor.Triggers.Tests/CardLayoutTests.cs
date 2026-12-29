using System.Collections.Immutable;
using System.Text;

namespace MoonwellEditor.Triggers.Tests;

public sealed class CardLayoutTests
{
    // World Editor's flag for a file at a path of its own in the archive.
    private const byte OwnPath = 13;

    private static byte[] Imports(params (byte Flags, string Path)[] files)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(1);
            writer.Write(files.Length);
            foreach (var (flags, path) in files)
            {
                writer.Write(flags);
                writer.Write(Encoding.UTF8.GetBytes(path));
                writer.Write((byte)0);
            }
        }

        return stream.ToArray();
    }

    // The editor before this one reads and writes the same file.
    [Fact]
    public void The_file_has_the_form_it_always_had()
    {
        var places = ImmutableDictionary<int, CardPlace>.Empty
            .Add(50331649, new CardPlace(40, -80, true))
            .Add(33554432, new CardPlace(0, 20, false));

        var file = CardLayout.Write(places);

        Assert.Equal(
            """
            {
              "version": 1,
              "cards": {
                "33554432": {
                  "x": 0,
                  "y": 20,
                  "folded": false
                },
                "50331649": {
                  "x": 40,
                  "y": -80,
                  "folded": true
                }
              }
            }
            """.ReplaceLineEndings("\n"),
            Encoding.UTF8.GetString(file).ReplaceLineEndings("\n"));
        Assert.Equal(places, CardLayout.Read(file));
    }

    // What the script has while that is behind the triggers. An editor that does not know of it reads the places all the same.
    [Theory]
    [InlineData("c0de", "\"c0de\"")]
    [InlineData(null, "null")]
    public void The_triggers_the_script_has_kept_are_in_it_after_the_places(string? code, string written)
    {
        var places = ImmutableDictionary<int, CardPlace>.Empty.Add(33554432, new CardPlace(0, 20, false));

        var file = CardLayout.Write(places, new KeptTriggers(new HashSet<string> { "gg_trg_Two", "gg_trg_One" }, code, "5c1p7"));

        Assert.Equal(
            $$"""
            {
              "version": 1,
              "cards": {
                "33554432": {
                  "x": 0,
                  "y": 20,
                  "folded": false
                }
              },
              "kept": {
                "script": "5c1p7",
                "code": {{written}},
                "triggers": [
                  "gg_trg_One",
                  "gg_trg_Two"
                ]
              }
            }
            """.ReplaceLineEndings("\n"),
            Encoding.UTF8.GetString(file).ReplaceLineEndings("\n"));
        Assert.Equal(places, CardLayout.Read(file));
        var kept = CardLayout.Kept(file)!;
        Assert.Equal(("5c1p7", code), (kept.Script, kept.Code));
        Assert.Equal(["gg_trg_One", "gg_trg_Two"], kept.Names);
    }

    [Fact]
    public void The_users_functions_are_in_it_when_there_are_some()
    {
        var kept = new KeptTriggers(new HashSet<string> { "gg_trg_One" }, "c0de", "5c1p7") { Functions = new HashSet<string> { "Two", "One" } };

        var file = CardLayout.Write(ImmutableDictionary<int, CardPlace>.Empty, kept);

        Assert.EndsWith(
            """
                "triggers": [
                  "gg_trg_One"
                ],
                "functions": [
                  "One",
                  "Two"
                ]
              }
            }
            """.ReplaceLineEndings("\n"),
            Encoding.UTF8.GetString(file).ReplaceLineEndings("\n"));
        Assert.Equal(["One", "Two"], CardLayout.Kept(file)!.Functions);
    }

    [Theory]
    [InlineData("")]
    [InlineData(""","functions":7""")]
    [InlineData(""","functions":null""")]
    [InlineData(""","functions":{"One":1}""")]
    [InlineData(""","functions":["One",2]""")]
    public void Without_a_list_of_functions_the_rest_counts(string functions)
    {
        var file = $$$"""{"kept":{"script":"5c1p7","code":"c0de","triggers":["gg_trg_One"]{{{functions}}}}}""";

        var kept = CardLayout.Kept(Encoding.UTF8.GetBytes(file))!;

        Assert.Equal(("5c1p7", "c0de"), (kept.Script, kept.Code));
        Assert.Equal(["gg_trg_One"], kept.Names);
        Assert.Empty(kept.Functions);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{"cards":{"1":{"x":1}}}""")]
    public void A_file_of_another_form_has_no_places(string file)
    {
        Assert.Empty(CardLayout.Read(Encoding.UTF8.GetBytes(file)));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"cards":{}}""")]
    [InlineData("""{"kept":7}""")]
    [InlineData("""{"kept":{"script":"5c1p7","triggers":[]}}""")]
    [InlineData("""{"kept":{"script":7,"code":null,"triggers":[]}}""")]
    public void A_file_of_another_form_says_nothing_of_the_script(string file)
    {
        Assert.Null(CardLayout.Kept(Encoding.UTF8.GetBytes(file)));
    }

    [Fact]
    public void A_map_with_no_imports_gets_them_with_the_layout_file()
    {
        Assert.Equal(Imports((OwnPath, CardLayout.FileName)), CardLayout.ImportsWith(null));
    }

    [Fact]
    public void The_layout_file_goes_after_the_imports_a_map_has()
    {
        Assert.Equal(
            Imports((24, "Fire.mdx"), (29, @"UI\Hud.fdf"), (OwnPath, CardLayout.FileName)),
            CardLayout.ImportsWith(Imports((24, "Fire.mdx"), (29, @"UI\Hud.fdf"))));
    }

    [Theory]
    [InlineData(CardLayout.FileName)]
    [InlineData("War3Map.TriggerLayout.JSON")]
    public void Imports_that_name_the_layout_file_stay_as_they_are(string path)
    {
        Assert.Null(CardLayout.ImportsWith(Imports((24, "Fire.mdx"), (OwnPath, path))));
    }

    [Fact]
    public void Imports_that_cannot_be_read_stay_as_they_are()
    {
        Assert.Null(CardLayout.ImportsWith([9, 0, 0, 0, 1, 0, 0, 0]));
        Assert.Null(CardLayout.ImportsWith([1, 0, 0, 0, 5, 0, 0, 0]));
    }

    [Fact]
    public void Imports_that_would_not_come_back_the_same_bytes_stay_as_they_are()
    {
        Assert.Null(CardLayout.ImportsWith([.. Imports((24, "Fire.mdx")), 7, 7, 7]));
    }
}
