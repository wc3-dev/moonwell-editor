namespace MoonwellEditor.Ai.Tests;

/// <summary>Reading <c>.wai</c> files and writing them back.</summary>
public sealed class AiFileTests
{
    [InstallFact]
    public void Every_file_of_the_fixtures_comes_back_to_the_byte()
    {
        var files = Directory.GetFiles(Fixtures.PathOf("we-ai"), "*" + AiFile.Extension);

        Assert.True(files.Length >= 15);
        Assert.All(files, file => ComesBack(File.ReadAllBytes(file)));
    }

    [InstallFact]
    public void Every_AI_of_the_install_comes_back_to_the_byte()
    {
        Assert.Equal(19, InstallAis.All.Count());
        Assert.All(InstallAis.All, ai => ComesBack(ai.Bytes));
    }

    [InstallFact]
    public void It_reads_what_the_tabs_of_World_Editor_have()
    {
        var ai = Read("10");

        Assert.Equal("Just another Warcraft III AI", ai.Name);
        Assert.Equal(AiRace.Human, ai.Race);
        Assert.Equal((AiOptions)0x39FF, ai.Options);
        Assert.Equal(("hpea", "hpea", "htow", "htow"), (ai.GoldWorker, ai.LumberWorker, ai.Hall, ai.Mine));
        Assert.Equal(["HasGold", "Both"], ai.Conditions.Select(condition => condition.Name));
        Assert.Equal(["Hpal", "Hamg", "Hmkg"], ai.Heroes);
        Assert.Equal([50, 10, 10, 10, 10, 10], ai.Chances);
        Assert.Equal(9, ai.Skills.Count);
        Assert.Equal((AiBuildKind.Expansion, AiCodes.Expansion), (ai.Builds[^1].Kind, ai.Builds[^1].Code));
        Assert.Equal(new AiHarvest(AiResource.Gold, AiTowns.FirstMine, AiHarvest.All, AiWhen.Any), ai.Harvests[^1]);
        Assert.Contains(new AiTarget(AiTargetKind.CreepCamp, AiWhen.Any, 10, 100, true), ai.Targets);
        Assert.Equal((45, 1), (ai.InitialDelay, ai.MinimumForces));
        Assert.Equal(["All Units", "Untitled Attack Group"], ai.Groups.Select(group => group.Name));
        Assert.Equal([new AiWave(0, 0), new AiWave(1, 90)], ai.Waves);
        Assert.Equal(new AiSlot(0, 0, 32, 0, 100, 2, 1, ""), ai.Test.Slots[0]);
        Assert.Null(ai.Objects);
    }

    [InstallFact]
    public void It_reads_the_object_data_that_was_imported()
    {
        var objects = Read("11").Objects!;

        Assert.EndsWith(".w3o", objects.Path);
        Assert.NotEqual("", objects.Time);
        Assert.Equal([1, 0, 0, 0], objects.Data.Take(4));
    }

    [InstallFact]
    public void A_file_that_is_broken_is_not_read()
    {
        var file = Bytes("10");
        byte[] With(int at, byte value) => [.. file.Select((each, index) => index == at ? value : each)];

        Refused([]);
        Refused(file[..^1]);
        Refused([.. file, 0]);
        Refused(With(0, 3));

        // More of a thing than the file has room for: how many conditions there are.
        var conditions = 4 + ai().Name.Length + 1 + 4 + 4 + 4 + 16;
        Refused(With(conditions + 3, 0x7F));

        static AiData ai() => Read("10");
        static void Refused(byte[] bytes) => Assert.Throws<InvalidDataException>(() => AiFile.Read(bytes, InstallAis.Catalog));
    }

    [Theory]
    [InlineData("race")]
    [InlineData("build")]
    [InlineData("resource")]
    [InlineData("target")]
    public void A_number_without_a_name_is_not_read(string which)
    {
        var ai = NewAi.Of(AiRace.Human, NoFunctions.Catalog);
        var file = AiFile.Write(which switch
        {
            "race" => ai with { Race = (AiRace)5 },
            "build" => ai with { Builds = [ai.Builds[0] with { Kind = (AiBuildKind)9 }] },
            "resource" => ai with { Harvests = [ai.Harvests[0] with { Resource = (AiResource)9 }] },
            _ => ai with { Targets = [ai.Targets[0] with { Kind = (AiTargetKind)99 }] },
        });

        Assert.Throws<InvalidDataException>(() => AiFile.Read(file, NoFunctions.Catalog));
    }

    private static byte[] Bytes(string name) => File.ReadAllBytes(Fixtures.PathOf($"we-ai/{name}.wai"));

    private static AiData Read(string name) => AiFile.Read(Bytes(name), InstallAis.Catalog);

    private static void ComesBack(byte[] file) => Assert.Equal(file, AiFile.Write(AiFile.Read(file, InstallAis.Catalog)));
}
