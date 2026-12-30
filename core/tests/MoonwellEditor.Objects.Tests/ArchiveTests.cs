using War3Net.IO.Mpq;

namespace MoonwellEditor.Objects.Tests;

/// <summary>Objects of maps stored as an archive (<c>.w3x</c>).</summary>
public sealed class ArchiveTests
{
    [InstallFact]
    public void Archive_map_opens_edits_and_saves()
    {
        using var files = TempMap.OfArchive();
        var map = OpenedMap.Open(files.Map);
        Assert.Empty(map.Problems);

        map.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        map.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Captain");   // the skin file
        var report = map.Save();

        Assert.Equal(["war3map.w3u", "war3mapSkin.w3u"], report.Written);
        Assert.False(map.Dirty);
        var reopened = OpenedMap.Open(files.Map);
        Assert.Empty(reopened.Problems);
        Assert.Equal("500", reopened.Field(ObjectKind.Unit, "hfoo", "uhpm").Value);
        Assert.Equal("Captain", reopened.Object(ObjectKind.Unit, "hfoo").Name);
        Assert.Equal(map.Snapshot(), reopened.Snapshot());
    }

    [InstallFact]
    public void World_editors_own_archive_opens_edits_and_saves()
    {
        // Saved by World Editor from the template map with no object edits: it has no object files, and no kind of it is
        // read only.
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        var map = OpenedMap.Open(files.Map);
        Assert.Empty(map.Problems);
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            var standard = map.Tree(kind).First(entry => entry.BaseId == null);
            Assert.False(standard.Changed);
            Assert.Null(map.Object(kind, standard.Id).ReadOnly);
        }

        map.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        map.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Captain");       // the skin file
        map.Set(ObjectKind.Ability, "AHhb", "atp1", 1, "Healing");    // a level, the skin file
        var report = map.Save();

        Assert.Equal(["war3map.w3u", "war3mapSkin.w3a", "war3mapSkin.w3u"], report.Written.Order(StringComparer.Ordinal));
        Assert.Equal("", report.Note);
        var reopened = OpenedMap.Open(files.Map);
        Assert.Empty(reopened.Problems);
        Assert.Equal("500", reopened.Field(ObjectKind.Unit, "hfoo", "uhpm").Value);
        Assert.Equal("Captain", reopened.Object(ObjectKind.Unit, "hfoo").Name);
        Assert.Equal("Healing", reopened.Field(ObjectKind.Ability, "AHhb", "atp1", 1).Value);
    }

    [InstallFact]
    public void File_under_another_locale_is_read_only()
    {
        // we-3.0's files in an archive: war3map.w3a and war3map.wts under the German locale (0x407) only, every other file
        // under the neutral one. A save would write a neutral copy beside each.
        using var files = TempMap.Of(null);
        var path = Path.Combine(files.Folder, "localized.w3x");
        var german = (MpqLocale)0x407;
        BuildArchive(path, "we-3.0", name => name is "war3map.w3a" or "war3map.wts" ? german : MpqLocale.Neutral);

        var map = OpenedMap.Open(path);
        Assert.Equal(2, map.Problems.Count);
        Assert.Contains(map.Problems, problem => problem.Contains("war3map.w3a") && problem.Contains("0x0407"));
        Assert.Contains(map.Problems, problem => problem.Contains("war3map.wts") && problem.Contains("0x0407"));
        Assert.Equal(
            ObjectsError.ReadOnly,
            Assert.Throws<RefusedException>(() => map.Set(ObjectKind.Ability, "AHhb", "atp1", 1, "Heal")).Code);

        // The strings file is never written: a name that is a TRIGSTR in it is written into the object file.
        map.Set(ObjectKind.Unit, "h000", "unam", 0, "Knight");
        Assert.Equal("Knight", map.Object(ObjectKind.Unit, "h000").Name);
        Assert.Equal(["war3mapSkin.w3u"], map.Save().Written);

        Assert.Equal("Knight", OpenedMap.Open(path).Object(ObjectKind.Unit, "h000").Name);
        using var archive = MpqArchive.Open(new MemoryStream(File.ReadAllBytes(path)), loadListFile: true);
        var strings = archive.EnumerateHashes().Where(hash => hash.Name == MpqHash.GetHashedFileName("war3map.wts")).ToList();
        Assert.Equal(german, Assert.Single(strings).Locale);
        using var stream = archive.OpenFile(archive[(int)strings[0].BlockIndex]);
        var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        Assert.Equal(Fixtures.Bytes("we-3.0/war3map.wts"), bytes.ToArray());
    }

    // Writes a fixture folder's map files into a new archive, each under the locale given for its name.
    private static void BuildArchive(string path, string fixture, Func<string, MpqLocale> locale)
    {
        var files = new List<MpqFile>();
        foreach (var file in Directory.GetFiles(Fixtures.PathOf(fixture), "war3map*"))
        {
            var name = Path.GetFileName(file);
            files.Add(MpqFile.New(new MemoryStream(File.ReadAllBytes(file)), name, locale(name)));
        }

        using var archive = new MemoryStream();
        MpqArchive.Create(archive, files, new MpqArchiveCreateOptions(), leaveOpen: true).Dispose();
        File.WriteAllBytes(path, archive.ToArray());
    }
}
