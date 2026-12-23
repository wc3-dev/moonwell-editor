namespace MoonwellEditor.Objects.Tests;

/// <summary>Object files written and read back, in folders and archives.</summary>
public sealed class SaveTests
{
    private static readonly DateTime Old = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [InstallFact]
    public void Save_writes_only_changed_files()
    {
        using var map = TempMap.Of("we-3.0");
        var paths = Directory.GetFiles(map.Folder);
        var before = paths.ToDictionary(path => path, File.ReadAllBytes);
        foreach (var path in paths)
        {
            File.SetLastWriteTimeUtc(path, Old);
        }

        var session = OpenedMap.Open(map.Map);
        var standard = session.Field(ObjectKind.Ability, "AHhb", "acdn", 1).Base;
        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        session.Set(ObjectKind.Ability, "AHhb", "acdn", 1, "5");   // changed, then back to its bytes as read
        session.Set(ObjectKind.Ability, "AHhb", "acdn", 1, standard);

        var report = session.Save();

        Assert.Equal(new[] { "war3map.w3u" }, report.Written);
        var units = Path.Combine(map.Folder, "war3map.w3u");
        Assert.Equal(session.FileOf(ObjectKind.Unit, false)!.ToBytes(), File.ReadAllBytes(units));
        foreach (var path in paths.Where(path => path != units))
        {
            Assert.Equal(before[path], File.ReadAllBytes(path));
            Assert.Equal(Old, File.GetLastWriteTimeUtc(path));
        }

        Assert.Equal(paths.Order(), Directory.GetFiles(map.Folder).Order());

        // The backup sits beside the map folder and holds the file's bytes as they were.
        Assert.Equal(map.Folder + ".backup", Path.GetDirectoryName(report.Backup));
        var backedUp = Assert.Single(Directory.GetFiles(report.Backup));
        Assert.Equal("war3map.w3u", Path.GetFileName(backedUp));
        Assert.Equal(before[units], File.ReadAllBytes(backedUp));
    }

    [InstallFact]
    public void Saved_edit_reads_back()
    {
        using var map = TempMap.Of("we-3.0");
        var opened = OpenedMap.Open(map.Map);
        var session = OpenedMap.Open(map.Map);
        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");          // a new entry in war3map.w3u
        session.Set(ObjectKind.Unit, "h000", "unam", 0, "Knight");       // entry 12 of war3map.wts
        session.Set(ObjectKind.Ability, "A000", "acdn", 1, "5");         // the map's custom ability
        session.Set(ObjectKind.Doodad, "D000", "dvr1", 1, "100");        // a doodad's variation

        session.Save();
        var reopened = OpenedMap.Open(map.Map);

        Assert.Empty(reopened.Problems);
        Assert.Equal("500", reopened.Field(ObjectKind.Unit, "hfoo", "uhpm").Value);
        Assert.Equal("Knight", reopened.Object(ObjectKind.Unit, "h000").Name);
        Assert.Equal("5", reopened.Field(ObjectKind.Ability, "A000", "acdn", 1).Value);
        Assert.Equal("100", reopened.Field(ObjectKind.Doodad, "D000", "dvr1", 1).Value);

        // Every other modification is as it was, in the same order; so is every other strings entry.
        string[] edited = ["Unit main hfoo uhpm 0 ", "Ability main A000 acdn 1 ", "Doodad main D000 dvr1 1 "];
        bool Other(string line) => !edited.Any(line.StartsWith);
        Assert.Equal(Mods(opened).Where(Other), Mods(reopened).Where(Other));
        Assert.Equal(edited.Length, Mods(reopened).Count(line => !Other(line)));
        for (var number = 0; number < 40; number++)
        {
            if (number != 12)
            {
                Assert.Equal(opened.Strings.Get(number), reopened.Strings.Get(number));
            }
        }
    }

    [InstallFact]
    public void Save_creates_missing_skin_file()
    {
        using var map = TempMap.Of(null);
        var session = OpenedMap.Open(map.Map);
        var standard = session.Field(ObjectKind.Ability, "AHhb", "acdn", 1).Base;
        session.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Captain");     // the skin file only
        session.Set(ObjectKind.Ability, "AHhb", "acdn", 1, "5");        // makes war3map.w3a ...
        session.Set(ObjectKind.Ability, "AHhb", "acdn", 1, standard);   // ... which is left with no records

        var report = session.Save();

        Assert.Equal(new[] { "war3mapSkin.w3u" }, report.Written);
        Assert.Equal("", report.Backup);   // a new file has nothing to back up
        Assert.False(Directory.Exists(map.Folder + ".backup"));
        Assert.Equal(new[] { "war3mapSkin.w3u" }, Directory.GetFiles(map.Folder).Select(Path.GetFileName));
        var reopened = OpenedMap.Open(map.Map);
        Assert.Empty(reopened.Problems);
        Assert.Equal("Captain", reopened.Object(ObjectKind.Unit, "hfoo").Name);

        // Undone back to no skin file in memory: the saved file is emptied, not deleted.
        for (var i = 0; i < 3; i++)
        {
            Assert.True(session.Undo());
        }

        Assert.Null(session.FileOf(ObjectKind.Unit, true));
        Assert.Equal(new[] { "war3mapSkin.w3u" }, session.Save().Written);
        var path = Path.Combine(map.Folder, "war3mapSkin.w3u");
        Assert.Equal(ObjectFile.Empty(ObjectKind.Unit).ToBytes(), File.ReadAllBytes(path));
        Assert.Equal("Footman", OpenedMap.Open(map.Map).Object(ObjectKind.Unit, "hfoo").Name);
    }

    [InstallFact]
    public void Changed_objects_counts_objects_that_differ_from_the_last_save()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);
        Assert.Equal(0, session.Objects.Changes());

        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        session.Set(ObjectKind.Unit, "hfoo", "umvs", 0, "300");
        session.Set(ObjectKind.Unit, "h000", "unam", 0, "Knight");   // a TRIGSTR text: only war3map.wts changes
        session.Set(ObjectKind.Item, "ratf", "igol", 0, "77");
        Assert.Equal(3, session.Objects.Changes());

        Assert.True(session.Undo());
        Assert.Equal(2, session.Objects.Changes());

        session.Save();
        Assert.Equal(0, session.Objects.Changes());

        // Changed and changed back: nothing differs from the save, so nothing is unsaved (mdlsvensson, 2026-10-27).
        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "600");
        Assert.Equal(1, session.Objects.Changes());
        Assert.True(session.Dirty);
        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        Assert.False(session.Dirty);
        Assert.Equal(0, session.Objects.Changes());
    }

    [InstallFact]
    public void Read_only_kind_is_never_written()
    {
        // War3Net reads this war3map.w3a but (in this test) would drop its last 4 bytes on writing it back. An edit to
        // its records in memory makes them differ from the file, so a save would write it if read-only kinds were not
        // skipped.
        using var map = TempMap.Of("moonwell-mymap");
        var abilities = Path.Combine(map.Folder, "war3map.w3a");
        var lossy = File.ReadAllBytes(abilities);
        var skin = File.ReadAllBytes(Path.Combine(map.Folder, "war3mapSkin.w3a"));
        var session = OpenedMap.OpenLossy(map.Map);
        var inMemory = session.FileOf(ObjectKind.Ability, false)!;
        inMemory.Custom[0].Set("Htb1", 1, 1, new FieldValue.Real(999));
        Assert.NotEqual(lossy, inMemory.ToBytes());

        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        var report = session.Save();

        // A reload reads the file the same lossy way: still read only.
        Assert.NotNull(session.Reopened().Object(ObjectKind.Ability, "A001").ReadOnly);

        Assert.Equal(new[] { "war3map.w3u" }, report.Written);
        Assert.Equal(lossy, File.ReadAllBytes(abilities));
        Assert.Equal(skin, File.ReadAllBytes(Path.Combine(map.Folder, "war3mapSkin.w3a")));
    }

    /// <summary>Every modification of every object file, one line each, in file order.</summary>
    private static List<string> Mods(OpenedMap session)
    {
        var lines = new List<string>();
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            foreach (var skin in new[] { false, true })
            {
                var file = session.FileOf(kind, skin);
                foreach (var entry in (file?.Original ?? []).Concat(file?.Custom ?? []))
                {
                    var id = entry.Id == "" ? entry.BaseId : entry.Id;
                    foreach (var mod in entry.Mods)
                    {
                        lines.Add($"{kind} {(skin ? "skin" : "main")} {id} {mod.Field} {mod.Level} "
                            + $"from {entry.BaseId} at {mod.Pointer}: {mod.Value}");
                    }
                }
            }
        }

        return lines;
    }
}
