namespace MoonwellEditor.Ai.Tests;

/// <summary>The script of an AI, compared with what World Editor exports for it.</summary>
public sealed class AiScriptTests
{
    // Where ours is another on purpose: World Editor's has the name as it was typed, so a quote in it ends the text.
    private const string QuotedName = "a \"b\" 100% c\\d";

    [InstallTheory]
    [InlineData("")]
    [InlineData("questions")]
    [InlineData("made")]
    public void It_is_World_Editors_for_a_file(string folder)
    {
        var scripts = Directory.GetFiles(Path.Combine(Fixtures.PathOf("we-ai"), folder), "*.ai");

        Assert.InRange(scripts.Length, folder == "made" ? 1 : 13, 100);
        Assert.All(scripts, script => Assert.Equal(
            File.ReadAllText(script), ScriptOf(File.ReadAllBytes(Path.ChangeExtension(script, AiFile.Extension)))));
    }

    [InstallTheory]
    [InlineData(AiRace.Human)]
    [InlineData(AiRace.Orc)]
    [InlineData(AiRace.Undead)]
    [InlineData(AiRace.NightElf)]
    [InlineData(AiRace.Custom)]
    public void It_is_World_Editors_for_a_new_AI(AiRace race)
    {
        var name = char.ToLowerInvariant(race.ToString()[0]) + race.ToString()[1..] + ".ai";

        Assert.Equal(
            File.ReadAllText(Path.Combine(Fixtures.PathOf("we-ai"), "new", name)),
            AiScript.Of(NewAi.Of(race, InstallAis.Catalog), InstallAis.Catalog));
    }

    [InstallFact]
    public void It_is_the_one_that_Blizzard_exported()
    {
        var compared = 0;
        foreach (var (name, file) in InstallAis.All)
        {
            if (InstallAis.ScriptOf(name) is { } script)
            {
                Assert.Equal(WithoutDates(script), WithoutDates(ScriptOf(file)));
                compared++;
            }
        }

        Assert.Equal(17, compared);
    }

    [InstallFact]
    public void A_name_with_quotes_gives_a_script_that_works_all_the_same()
    {
        var script = AiScript.Of(NewAi.Of(AiRace.Orc, InstallAis.Catalog) with { Name = QuotedName }, InstallAis.Catalog);

        Assert.Contains("call SetPlayerName( ai_player, \"a \\\"b\\\" 100% c\\\\d\" )", script, StringComparison.Ordinal);
    }

    // The World Editor of those days wrote when it made the script, and one line was added by hand.
    private static string WithoutDates(string script) => string.Join('\n', script.ReplaceLineEndings("\n").Split('\n')
        .Where(line => !line.StartsWith("//   Date:", StringComparison.Ordinal) && !line.Contains("Reforged revision", StringComparison.Ordinal)));

    private static string ScriptOf(byte[] file) => AiScript.Of(AiFile.Read(file, InstallAis.Catalog), InstallAis.Catalog);
}
