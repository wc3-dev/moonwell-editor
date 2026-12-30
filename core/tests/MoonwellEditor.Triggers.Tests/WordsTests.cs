namespace MoonwellEditor.Triggers.Tests;

/// <summary>The words that a typed line is read as. They need no game, which the lines of <see cref="ShorthandTests"/> do.</summary>
public sealed class WordsTests
{
    // A number is never read as another one.
    [Theory]
    [InlineData("wait 1.5s", "wait", "1.5s")]
    [InlineData("every 0.03sec", "every", "0.03sec")]
    [InlineData("wait 2s", "wait", "2s")]
    [InlineData("wait 1,2s", "wait", "1,2s")]
    [InlineData("wait 1.5,2.5sec", "wait", "1.5,2.5sec")]
    [InlineData("add +1.5 -2 7% 5. x2", "add", "+1.5", "-2", "7%", "5", "x2")]
    [InlineData("wait .5 -.25 x.5 .5s", "wait", ".5", "-.25", "x", "5", "5s")]
    public void A_number_with_letters_behind_it_is_one_word(string line, params string[] words)
    {
        Assert.Equal(words, Words.Typed(line).Select(word => word.Text));
        Assert.Equal(words.Select(word => word.TrimEnd('%')), Words.In(line));
    }

    [Theory]
    [InlineData("wave >= 5", "wave", ">=", "5")]
    [InlineData("wave!=5", "wave", "!=", "5")]
    [InlineData("set wave = wave * 2 / 3", "set", "wave", "=", "wave", "*", "2", "/", "3")]
    [InlineData("wave+1 wave - 1 wave -1", "wave", "+", "1", "wave", "-", "1", "wave", "-1")]
    [InlineData("chat -kill", "chat", "-", "kill")]
    [InlineData("unit-type on/off hello!", "unit", "type", "on", "off", "hello")]
    [InlineData("boss isn't dead", "boss", "not", "dead")]
    public void A_sign_is_a_word_too(string line, params string[] words) =>
        Assert.Equal(words, Words.Typed(line).Select(word => word.Text));

    [Theory]
    [InlineData("10,000", "10000")]
    [InlineData("1,000,000", "1000000")]
    [InlineData("1,000.5", "1000.5")]
    [InlineData("0,5", "0.5")]
    [InlineData("-1,25", "-1.25")]
    [InlineData("1000,500", "1000.500")]
    [InlineData("50%", "50")]
    [InlineData(".5", ".5")]
    [InlineData(".5,-.25", null)]
    [InlineData("1, 5", null)]
    [InlineData("(1,5)", null)]
    [InlineData("1.5,2.5", null)]
    [InlineData("1,-5", null)]
    public void A_comma_in_a_number_is_for_thousands_or_the_point(string typed, string? digits)
    {
        var word = Assert.Single(Words.Typed(typed));
        Assert.Equal((typed, digits), (word.Text, word.Digits));
    }

    [Fact]
    public void Three_numbers_with_commas_are_no_large_one() =>
        Assert.Equal([null, "50"], Words.Typed("50,50,50").Select(word => word.Digits));
}
