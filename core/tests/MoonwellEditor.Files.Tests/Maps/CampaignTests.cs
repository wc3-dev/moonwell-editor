using Moonwell.GameData;
using Moonwell.MapFiles;
using War3Net.IO.Mpq;

namespace MoonwellEditor.Files.Tests;

/// <summary>A campaign's archive by a map's names for its files, and the maps in it.</summary>
public sealed class CampaignTests : IDisposable
{
    private readonly string _folder =
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "campaigns", Guid.NewGuid().ToString("N"));

    public CampaignTests()
    {
        Directory.CreateDirectory(_folder);
        CampaignFile.Make(Saga);
    }

    private string Saga => Path.Combine(_folder, "Saga.w3n");

    private static byte[] Sample => Fixtures.Bytes("moonwell-sample/Sample.w3x");

    public void Dispose() => Directory.Delete(_folder, true);

    [Theory]
    [InlineData("war3map.w3u", "war3campaign.w3u")]
    [InlineData("war3mapSkin.w3u", "war3campaignSkin.w3u")]
    [InlineData("war3map.w3t", "war3campaign.w3t")]
    [InlineData("war3map.w3b", "war3campaign.w3b")]
    [InlineData("war3map.w3d", "war3campaign.w3d")]
    [InlineData("war3map.w3a", "war3campaign.w3a")]
    [InlineData("war3map.w3h", "war3campaign.w3h")]
    [InlineData("war3map.w3q", "war3campaign.w3q")]
    [InlineData("war3map.wts", "war3campaign.wts")]
    [InlineData("war3map.imp", "war3campaign.imp")]
    [InlineData("war3mapMisc.txt", "war3campaignMisc.txt")]
    [InlineData("war3campaign.w3f", "war3campaign.w3f")]
    [InlineData(@"units\Guard.mdx", @"units\Guard.mdx")]
    [InlineData("One.w3x", "One.w3x")]
    [InlineData("war3map.w3e", null)]
    [InlineData("war3map.lua", null)]
    [InlineData("war3campaign.w3u", null)]
    [InlineData("war3campaign.w3q", null)]
    public void A_file_that_a_map_has_too_goes_by_the_campaigns_name(string name, string? inside) =>
        Assert.Equal(inside, CampaignStore.NameInside(name));

    [Fact]
    public void It_is_read_and_written_by_a_maps_names()
    {
        var store = MapStore.Open(Saga);

        store.Write([("war3map.w3u", [1, 2]), (@"war3campImported\a.txt", [3])]);

        Assert.True(store.IsCampaign);
        Assert.Equal([1, 2], MapArchive.Open(Saga).Read("war3campaign.w3u"));
        Assert.Equal([1, 2], store.Read("war3map.w3u"));
        Assert.Null(store.Read("war3campaign.w3u"));
        Assert.Null(store.ReadAll(["war3map.w3e"])["war3map.w3e"]);
        Assert.Contains("war3map.w3u", store.Sizes().Keys);
        Assert.Throws<InvalidOperationException>(() => store.Write([("war3map.w3e", [1])]));

        store.Write([("war3map.w3u", null), ("war3map.w3e", null)]);
        Assert.False(store.Has("war3map.w3u"));
    }

    [Fact]
    public void A_path_goes_on_from_the_campaign_into_its_maps()
    {
        Assert.Equal((Saga, "One.w3x"), MapInCampaign.Parted(MapInCampaign.PathOf(Saga, "One.w3x")));
        Assert.Null(MapInCampaign.Parted(Saga));
        Assert.Null(MapInCampaign.Parted(Path.Combine(_folder, "Other.w3n", "One.w3x")));
        Assert.Throws<FileNotFoundException>(() => MapStore.Open(MapInCampaign.PathOf(Saga, "One.w3x")));
    }

    [Fact]
    public void Its_maps_are_in_it_unpacked()
    {
        // World Editor says "Main map file could not be opened" of one that is packed (3.0.1).
        OpenOne().Write([("war3map.wts", [65])]);

        using var archive = MpqArchive.Open(Saga, loadListFile: true);
        Assert.Equal(MpqFileFlags.Exists, archive.Single(entry => entry.FileName == "One.w3x").Flags);
        Assert.Equal(MpqFileFlags.CompressedMulti | MpqFileFlags.Exists, archive.Single(entry => entry.FileName == "war3campaign.w3f").Flags);
    }

    [Fact]
    public void A_map_in_it_is_saved_into_it()
    {
        var map = OpenOne();

        map.Write([("war3map.wts", [65])]);

        Assert.Equal([65], OpenAlone().Read("war3map.wts"));
        Assert.Equal([65], map.Read("war3map.wts"));
        Assert.Equal([65], MapStore.Open(map.Path).Read("war3map.wts"));
    }

    [Fact]
    public void A_map_that_another_program_put_there_is_read()
    {
        var map = OpenOne();
        var stamp = map.Stamp("war3map.wts");
        var other = Path.Combine(_folder, "Other.w3x");
        File.WriteAllBytes(other, Sample);
        MapStore.Open(other).Write([("war3map.wts", [66])]);

        MapStore.Open(Saga).Write([("One.w3x", File.ReadAllBytes(other))]);

        Assert.NotEqual(stamp, map.Stamp("war3map.wts"));
        Assert.Equal([66], map.Read("war3map.wts"));

        MapStore.Open(Saga).Write([("One.w3x", null)]);
        Assert.False(map.IsThere);
        Assert.Throws<FileNotFoundException>(() => map.Read("war3map.wts"));
    }

    [Fact]
    public void A_save_goes_over_no_map_that_another_program_puts_there_meanwhile()
    {
        var map = (MapInCampaign)OpenOne();
        var other = Path.Combine(_folder, "Other.w3x");
        File.WriteAllBytes(other, Sample);
        MapStore.Open(other).Write([("war3map.wts", [66])]);
        map.BeforePutBack = () => MapStore.Open(Saga).Write([("One.w3x", File.ReadAllBytes(other))]);

        Assert.Throws<MapArchiveException>(() => map.Write([("war3map.wts", [65])]));

        Assert.Equal([66], OpenAlone().Read("war3map.wts"));
        Assert.Equal([66], map.Read("war3map.wts"));
    }

    [Fact]
    public void A_save_that_the_campaign_does_not_take_is_none()
    {
        var map = OpenOne();
        map.Write([("war3map.wts", [64])]);
        var before = File.ReadAllBytes(Saga);

        using (new FileStream(Saga, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Throws<MapArchiveException>(() => map.Write([("war3map.wts", [65])]));
            Assert.Equal([64], map.Read("war3map.wts"));
        }

        Assert.Equal(before, File.ReadAllBytes(Saga));
        map.Write([("war3map.wts", [65])]);
        Assert.Equal([65], OpenAlone().Read("war3map.wts"));
    }

    [Fact]
    public void A_map_is_told_of_a_save_of_its_campaign_that_was_cut_off()
    {
        var map = OpenOne();
        Assert.Null(CutOffSave.Problem(map));

        File.WriteAllBytes(Saga + ".replacing", [1]);

        Assert.Contains(Saga + ".replacing", CutOffSave.Problem(map), StringComparison.Ordinal);
    }

    /// <summary>A campaign's maps can have hundreds of MB, and a computer with 4 GB has to save them too.</summary>
    [Fact]
    public void A_large_map_is_read_and_saved_without_more_copies_of_it_than_are_needed()
    {
        const int Size = 32 * 1024 * 1024;
        var large = new byte[Size];
        new Random(1).NextBytes(large);
        var campaign = MapArchive.Open(Saga);

        // War3Net takes new bytes for each block of 4 KB that it reads, which are free again at once. They count here as two copies.
        Assert.InRange(Copies(() => campaign.Write([("One.w3x", large)])), 0, 2.5);
        Assert.InRange(Copies(() => Assert.Equal(Size, campaign.Read("One.w3x")!.Length)), 1, 3.5);

        static double Copies(Action act)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            act();
            return (double)(GC.GetAllocatedBytesForCurrentThread() - before) / Size;
        }
    }

    [Fact]
    public void A_campaign_of_before_the_skin_files_has_all_fields_in_one()
    {
        MapStore.Open(Saga).Write([("war3map.w3u", Units(("hfoo", "h600", [("unam", "Guard"), ("uico", "Guard.blp")])).ToBytes())]);
        var map = OpenOne();

        map.Write([("war3mapSkin.w3u", Units(("hfoo", "h600", [("uico", "Mine.blp")])).ToBytes())]);

        Assert.Equal(new FieldValue.Text("Guard.blp"), map.CampaignObjects!.Value(Kind.Unit, "h600", "hfoo", "uico", 0, skin: true));
        map = MapStore.Open(map.Path);
        Assert.Equal(["h600 unam Guard"], Mods(map.Read("war3map.w3u")!));
        Assert.Equal(["h600 uico Mine.blp"], Mods(map.Read("war3mapSkin.w3u")!));

        // The campaign's own value again.
        map.Write([("war3mapSkin.w3u", Units(("hfoo", "h600", [("uico", "Guard.blp")])).ToBytes())]);
        Assert.Empty(Mods(OpenAlone().Read("war3mapSkin.w3u")!));
    }

    [Fact]
    public void Its_objects_are_in_its_maps_which_keep_only_what_is_other_there()
    {
        var ofCampaign = Units(("hfoo", "h600", [("unam", "TRIGSTR_001"), ("upro", "Guard")]), ("hfoo", "", [("unam", "Footman")]));
        MapStore.Open(Saga).Write([("war3map.w3u", ofCampaign.ToBytes()), ("war3map.wts", "STRING 1\r\n{\r\nThe Guard\r\n}\r\n"u8.ToArray())]);
        var map = OpenOne(Units(("hfoo", "", [("unam", "Private")]), ("hpea", "h001", [("unam", "Digger")])));

        Assert.Equal(
            ["hfoo unam Private", "h600 unam The Guard", "h600 upro Guard", "h001 unam Digger"],
            Mods(map.Read("war3map.w3u")!));

        // The map changes one text of the campaign's unit, and gives the footman back the name that the campaign has.
        var joined = Read(map.Read("war3map.w3u")!);
        Assert.Single(joined.Custom, unit => unit.Id == "h600").Set("upro", 0, 0, new FieldValue.Text("Captain"));
        Assert.Single(joined.Original).Set("unam", 0, 0, new FieldValue.Text("Footman"));
        var given = joined.ToBytes();
        map.Write([("war3map.w3u", given)]);

        Assert.Equal(["h600 upro Captain", "h001 unam Digger"], Mods(OpenAlone().Read("war3map.w3u")!));
        Assert.Equal(given, map.Read("war3map.w3u"));
        Assert.Equal(ofCampaign.ToBytes(), MapArchive.Open(Saga).Read("war3campaign.w3u"));
    }

    // Custom ids start at h000 in every map, so a map that is put into a campaign can well have one of the campaign's for something else.
    [Fact]
    public void A_maps_object_by_the_id_of_one_of_the_campaigns_that_is_made_from_another_is_its_own()
    {
        MapStore.Open(Saga).Write(
        [
            ("war3map.w3u", Units(("hpea", "h600", [("unam", "Digger"), ("upro", "Same")]), ("hpea", "h601", [("unam", "Miner")])).ToBytes()),
            ("war3mapSkin.w3u", Units(("hpea", "h600", [("uico", "Digger.blp")])).ToBytes()),
        ]);
        var map = OpenOne(Units(("hfoo", "h600", [("unam", "Guard"), ("upro", "Same")]), ("hpea", "h001", [("unam", "Maid")])));

        Assert.Equal(["h601 unam Miner", "h600 unam Guard", "h600 upro Same", "h001 unam Maid"], Mods(map.Read("war3map.w3u")!));
        Assert.Empty(Mods(map.Read("war3mapSkin.w3u")!));

        // Another object is changed.
        var joined = Read(map.Read("war3map.w3u")!);
        Assert.Single(joined.Custom, unit => unit.Id == "h001").Set("unam", 0, 0, new FieldValue.Text("Nurse"));
        map.Write([("war3map.w3u", joined.ToBytes())]);

        var alone = OpenAlone().Read("war3map.w3u")!;
        Assert.Equal(["h600 unam Guard", "h600 upro Same", "h001 unam Nurse"], Mods(alone));
        Assert.Equal("hfoo", Assert.Single(Read(alone).Custom, unit => unit.Id == "h600").BaseId);
    }

    /// <summary>World Editor leaves objects that nothing of is changed in its files.</summary>
    [Fact]
    public void Only_the_campaigns_objects_go_from_a_map_that_has_nothing_of_its_own_for_them()
    {
        MapStore.Open(Saga).Write([("war3map.w3u", Units(("hfoo", "h600", [("unam", "Guard")])).ToBytes())]);
        var map = OpenOne(Units(("hpea", "h001", []), ("hfoo", "h002", [])));
        var joined = Read(map.Read("war3map.w3u")!);
        Assert.Equal(["h600", "h001", "h002"], joined.Custom.Select(unit => unit.Id));

        joined.AddCustom("hkni", "h003");
        map.Write([("war3map.w3u", joined.ToBytes())]);

        Assert.Equal(["h001", "h002", "h003"], Read(OpenAlone().Read("war3map.w3u")!).Custom.Select(unit => unit.Id));
    }

    [Theory]
    [InlineData("Crs")]
    [InlineData("Crs\0")]
    public void A_field_of_three_letters_is_found_with_the_zero_that_a_file_has_behind_it_or_without(string field)
    {
        MapStore.Open(Saga).Write([("war3map.w3u", Units(("hfoo", "h600", [("Crs", "1")])).ToBytes())]);

        Assert.Equal(new FieldValue.Text("1"), OpenOne().CampaignObjects!.Value(Kind.Unit, "h600", "hfoo", field, 0, skin: false));
    }

    [Theory]
    [InlineData("One.w3x", OpenArchive.MostMapBytes)]
    [InlineData("One.W3M", OpenArchive.MostMapBytes)]
    [InlineData(@"units\Guard.mdx", OpenArchive.MostFileBytes)]
    public void Its_maps_can_be_larger_than_any_other_file(string name, int most) => Assert.Equal(most, OpenArchive.MostOf(name));

    [Fact]
    public void An_object_file_that_cannot_be_read_stays_the_maps()
    {
        MapStore.Open(Saga).Write([("war3map.w3u", Units(("hfoo", "h600", [("unam", "Guard")])).ToBytes())]);
        var map = OpenOne();
        map.Write([("war3map.w3u", [9, 9])]);

        Assert.Equal([9, 9], map.Read("war3map.w3u"));
    }

    [Fact]
    public void A_copy_of_its_map_has_all_that_it_had_from_the_campaign()
    {
        MapStore.Open(Saga).Write(
        [
            ("war3map.w3u", Units(("hfoo", "h600", [("unam", "Guard")])).ToBytes()),
            ("war3map.wts", "STRING 4\r\n{\r\nLead\r\n}\r\n"u8.ToArray()),
            ("war3mapSkin.txt", "[CustomSkin]\r\nGold=TRIGSTR_004"u8.ToArray()),
            (@"war3campImported\a.txt", [3]),
            (@"war3campImported\own.txt", [4]),
        ]);
        var map = OpenOne();
        map.Write([(@"war3campImported\own.txt", [5])]);

        var files = map.InCopy([("war3map.wts", [65])]).ToDictionary(file => file.Name, file => file.Bytes);

        Assert.Equal([65], files["war3map.wts"]);
        Assert.Equal(["h600 unam Guard"], Mods(files["war3map.w3u"]!));
        Assert.Equal("[CustomSkin]\r\nGold=Lead"u8.ToArray(), files["war3mapSkin.txt"]);
        Assert.Equal([3], files[@"war3campImported\a.txt"]);
        Assert.Contains(@"war3campImported\a.txt", ImportList.Paths(files["war3map.imp"]));
        Assert.DoesNotContain("One.w3x", files.Keys);
        Assert.DoesNotContain(@"war3campImported\own.txt", files.Keys);
    }

    // A map of the campaign, which has these units itself.
    private IMapStore OpenOne(ObjectFile? units = null)
    {
        var path = Path.Combine(_folder, "One.w3x");
        File.WriteAllBytes(path, Sample);
        var kinds = MapStore.ObjectAndStringFiles.Where(name => name.EndsWith(".w3u", StringComparison.Ordinal));
        MapStore.Open(path).Write([.. kinds.Select(name => (name, name == "war3map.w3u" ? units?.ToBytes() : null))]);
        MapStore.Open(Saga).Write([("One.w3x", File.ReadAllBytes(path))]);
        return MapStore.Open(MapInCampaign.PathOf(Saga, "One.w3x"));
    }

    // The same map as it lies in the campaign, without what that one adds.
    private IMapStore OpenAlone()
    {
        var path = Path.Combine(_folder, "Alone.w3x");
        File.WriteAllBytes(path, MapArchive.Open(Saga).Read("One.w3x")!);
        return MapStore.Open(path);
    }

    private static ObjectFile Units(params (string Base, string Id, (string Field, string Value)[] Mods)[] units)
    {
        var file = ObjectFile.Empty(Kind.Unit);
        foreach (var (from, id, mods) in units)
        {
            var unit = id == "" ? file.AddOriginal(from) : file.AddCustom(from, id);
            foreach (var (field, value) in mods)
            {
                unit.Set(field, 0, 0, new FieldValue.Text(value));
            }
        }

        return file;
    }

    private static ObjectFile Read(byte[] bytes) => ObjectFile.ReadExact(Kind.Unit, bytes, "");

    private static IEnumerable<string> Mods(byte[] bytes) =>
        from entry in Read(bytes).Original.Concat(Read(bytes).Custom)
        from mod in entry.Mods
        select $"{(entry.Id == "" ? entry.BaseId : entry.Id)} {mod.Field} {((FieldValue.Text)mod.Value).Value}";
}
