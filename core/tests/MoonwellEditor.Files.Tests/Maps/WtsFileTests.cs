using System.Text;

namespace MoonwellEditor.Files.Tests;

public class WtsFileTests
{
    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    public static TheoryData<string> WtsFixtures() =>
    [
        "we-3.0/war3map.wts",
        "moonwell-mymap/war3map.wts",
        "we-heavy/war3map.wts",
    ];

    private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    [Theory]
    [MemberData(nameof(WtsFixtures))]
    public void Round_trips_every_fixture(string file)
    {
        var bytes = Fixtures.Bytes(file);

        Assert.Equal(bytes, WtsFile.Read(bytes).ToBytes());
    }

    [Fact]
    public void Reads_entries()
    {
        var we = WtsFile.Read(Fixtures.Bytes("we-3.0/war3map.wts"));
        Assert.Equal("TypeScript Template", we.Get(1));
        Assert.Equal("Ability", we.Get(16));
        Assert.Null(we.Get(9999));

        var moonwell = WtsFile.Read(Fixtures.Bytes("moonwell-mymap/war3map.wts"));
        Assert.Equal("Moonwell Template", moonwell.Get(1));
    }

    [Fact]
    public void Set_keeps_bom_and_crlf()
    {
        var original = Fixtures.Bytes("we-3.0/war3map.wts");
        var file = WtsFile.Read(original);

        Assert.True(file.Set(16, "Line one\nLine two"));
        var bytes = file.ToBytes();

        Assert.Equal(Bom, bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.DoesNotContain("\n", text.Replace("\r\n", ""));
        Assert.DoesNotContain("\r", text.Replace("\r\n", ""));

        var expected = Encoding.UTF8.GetString(original, 3, original.Length - 3)
            .Replace("STRING 16\r\n// Abilities: A000 (Ability), Name (Name)\r\n{\r\nAbility\r\n}",
                "STRING 16\r\n// Abilities: A000 (Ability), Name (Name)\r\n{\r\nLine one\r\nLine two\r\n}");
        Assert.NotEqual(Encoding.UTF8.GetString(original, 3, original.Length - 3), expected);
        Assert.Equal(Bom.Concat(Utf8(expected)).ToArray(), bytes);

        var reread = WtsFile.Read(bytes);
        Assert.Equal("Line one\nLine two", reread.Get(16));
        Assert.Equal("TypeScript Template", reread.Get(1));
    }

    [Fact]
    public void Set_returns_false_for_a_missing_entry_and_for_a_closing_brace_line()
    {
        var bytes = Fixtures.Bytes("we-3.0/war3map.wts");
        var file = WtsFile.Read(bytes);

        Assert.False(file.Set(9999, "x"));
        Assert.False(file.Set(16, "before\n}\nafter"));
        Assert.Equal(bytes, file.ToBytes());
        Assert.True(file.Set(16, "a } b\n{"));
    }

    [Fact]
    public void Comments_and_padding_kept()
    {
        var source = "junk before\nSTRING 3\n  // a comment\n// another\n{\nold\ntext\n}\n\n\nodd   spacing\nSTRING 4\n{\nfour\n}";
        var bytes = Utf8(source);
        var file = WtsFile.Read(bytes);

        Assert.Equal(bytes, file.ToBytes());
        Assert.Equal("old\ntext", file.Get(3));
        Assert.Equal("four", file.Get(4));

        Assert.True(file.Set(3, "new\nlines"));
        Assert.True(file.Set(4, "FOUR"));

        // No final line end stays missing; the file's line end here is LF, and everything else is untouched.
        Assert.Equal(
            "junk before\nSTRING 3\n  // a comment\n// another\n{\nnew\nlines\n}\n\n\nodd   spacing\nSTRING 4\n{\nFOUR\n}",
            Encoding.UTF8.GetString(file.ToBytes()));
    }

    [Fact]
    public void A_file_without_any_line_end_uses_crlf_when_set()
    {
        var file = WtsFile.Read(Utf8("STRING 1\r\n{\r\nx\r\n}"));
        Assert.Equal(Utf8("STRING 1\r\n{\r\nx\r\n}"), file.ToBytes());
        Assert.True(file.Set(1, "a\nb"));
        Assert.Equal(Utf8("STRING 1\r\n{\r\na\r\nb\r\n}"), file.ToBytes());
    }

    [Fact]
    public void Empty_file_reads_with_no_entries()
    {
        var file = WtsFile.Read([]);
        Assert.Null(file.Get(1));
        Assert.Empty(file.ToBytes());
    }

    [Fact]
    public void An_entry_that_is_added_comes_last_with_the_next_number_and_goes_again()
    {
        var file = WtsFile.Read("STRING 9\n{\nNine\n}\nSTRING 2\n{\nTwo\n}"u8.ToArray());
        var bytes = file.ToBytes();

        Assert.Equal(10, file.Add("Ten\r\nand more"));
        Assert.Equal(11, file.Add(""));
        Assert.Null(file.Add("a\n}\nb"));
        Assert.True(file.Set(11, "Eleven"));

        Assert.Equal(("Ten\nand more", "Eleven"), (file.Get(10), file.Get(11)));
        Assert.Equal(
            "STRING 9\n{\nNine\n}\nSTRING 2\n{\nTwo\n}\nSTRING 10\n{\nTen\nand more\n}\n\nSTRING 11\n{\nEleven\n}\n\n"u8.ToArray(),
            file.ToBytes());
        Assert.Equal("Ten\nand more", WtsFile.Read(file.ToBytes()).Get(10));

        file.Remove(11);
        file.Remove(10);
        Assert.Null(file.Get(10));
        Assert.Equal(bytes, file.ToBytes());
    }

    [Fact]
    public void A_new_file_starts_as_World_Editors()
    {
        var file = WtsFile.New();
        Assert.True(file.IsNew);

        Assert.Equal(0, file.Add("First"));

        Assert.False(file.IsNew);
        Assert.Equal("\uFEFFSTRING 0\r\n{\r\nFirst\r\n}\r\n\r\n", System.Text.Encoding.UTF8.GetString(file.ToBytes()));
    }

    [Theory]
    [InlineData("TRIGSTR_016", 16)]
    [InlineData("TRIGSTR_1", 1)]
    [InlineData("TRIGSTR_000", 0)]
    [InlineData("TRIGSTR_", null)]
    [InlineData("trigstr_016", null)]
    [InlineData("TRIGSTR_1x", null)]
    [InlineData("TRIGSTR_-1", null)]
    [InlineData("TRIGSTR_99999999999", null)]
    [InlineData("", null)]
    [InlineData("Footman", null)]
    public void Trigger_string_parses(string value, int? expected)
    {
        Assert.Equal(expected, WtsFile.TriggerString(value));
    }

    // Each look-up went through all entries before that one: a map with tens of thousands of them took a second for every edit.
    [Fact]
    public void Texts_are_found_as_soon_in_a_large_file()
    {
        const int Count = 100_000;
        var file = WtsFile.Read(System.Text.Encoding.UTF8.GetBytes(string.Concat(
            Enumerable.Range(0, Count).Select(number => $"STRING {number}\r\n{{\r\nText {number}\r\n}}\r\n\r\n"))));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var number = 0; number < Count; number++)
        {
            Assert.Equal($"Text {number}", file.Get(number));
        }

        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 5);
    }

    // Each start was looked for its end through the rest of the file, which took minutes for a damaged file of 3 MB.
    [Theory]
    [InlineData("", null)]
    [InlineData("STRING 7\n{\nSeven\n}\n", "Seven")]
    public void Entries_that_never_end_are_passed_over_quickly(string before, string? seven)
    {
        var bytes = Utf8(before + string.Concat(Enumerable.Repeat("STRING 1\n{\nOne\n", 100_000)));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var file = WtsFile.Read(bytes);

        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 5);
        Assert.Null(file.Get(1));
        Assert.Equal(seven, file.Get(7));
        Assert.Equal(bytes, file.ToBytes());
    }
}
