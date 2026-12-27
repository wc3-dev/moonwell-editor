using War3Net.Build.Extensions;
using War3Net.Build.Import;
using War3Net.IO.Mpq;

namespace MoonwellEditor.Imports.Tests;

public sealed class ImportsPartTests : IDisposable
{
    private const string Sword = @"war3mapImported\BTNSword.blp";
    private const string Shield = @"war3mapImported\Icons\BTNShield.blp";

    private TempMap _files = TempMap.Of(null);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_imported_file_is_in_the_map_and_in_its_list_after_a_save(bool archive)
    {
        var (map, imports) = Open(archive);
        var there = Paths(imports);

        Put(map, imports, "war3mapImported/BTNSword.blp", [1, 2, 3]);
        Put(map, imports, Shield, [4]);

        Assert.Equal([1, 2, 3], imports.ReadImport("WAR3MAPIMPORTED/btnsword.blp"));
        Assert.Null(OnDisk(Sword));
        Assert.Equal(2, map.State().Parts["imports"].Changes);

        var report = map.Save();

        Assert.Equal([ImportList.FileName, Sword, Shield], report.Written.Order(StringComparer.Ordinal));
        Assert.Equal([1, 2, 3], OnDisk(Sword));
        Assert.Equal([4], OnDisk(Shield));
        Assert.Equal([.. there, Sword, Shield], Listed());
        Assert.False(map.State().Dirty);
        Assert.Empty(map.Save().Written);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_removed_file_comes_back_with_an_undo_also_after_a_save(bool archive)
    {
        var (map, imports) = Open(archive);
        Put(map, imports, Sword, [1, 2, 3]);
        map.Save();
        var list = OnDisk(ImportList.FileName);

        map.Do(imports, edit => imports.Remove(edit, [Sword]));
        Assert.False(imports.Has(Sword));
        Assert.Null(imports.ReadImport(Sword));
        var report = map.Save();

        Assert.Equal([Sword], report.Removed);
        Assert.Equal([ImportList.FileName], report.Written);
        Assert.Null(OnDisk(Sword));
        Assert.DoesNotContain(Sword, Listed());

        map.Undo();
        Assert.Equal([1, 2, 3], imports.ReadImport(Sword));
        map.Save();
        Assert.Equal([1, 2, 3], OnDisk(Sword));
        Assert.Equal(list, OnDisk(ImportList.FileName));

        // Before the first save there was none.
        map.Undo();
        map.Save();
        Assert.Null(OnDisk(Sword));
        map.Redo();
        map.Save();
        Assert.Equal([1, 2, 3], OnDisk(Sword));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_moved_file_leaves_nothing_where_it_was(bool archive)
    {
        var (map, imports) = Open(archive);
        Put(map, imports, Shield, [4]);
        map.Save();

        Move(map, imports, (Shield, @"_HD.w3mod\ui\Shield.blp"));
        Assert.Equal(1, map.State().Parts["imports"].Changes);
        map.Save();

        Assert.Null(OnDisk(Shield));
        Assert.Equal([4], OnDisk(@"_HD.w3mod\ui\Shield.blp"));
        if (!archive)
        {
            Assert.False(Directory.Exists(Path.Combine(_files.Map, "war3mapImported")));
        }

        map.Undo();
        map.Save();
        Assert.Equal([4], OnDisk(Shield));
        Assert.Null(OnDisk(@"_HD.w3mod\ui\Shield.blp"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_files_can_change_places(bool archive)
    {
        var (map, imports) = Open(archive);
        Put(map, imports, Sword, [1]);
        Put(map, imports, Shield, [2]);
        map.Save();

        Move(map, imports, (Sword, Shield), (Shield, Sword));
        map.Save();
        Assert.Equal([2], OnDisk(Sword));
        Assert.Equal([1], OnDisk(Shield));

        map.Undo();
        map.Save();
        Assert.Equal([1], OnDisk(Sword));
        Assert.Equal([2], OnDisk(Shield));
    }

    [Fact]
    public void A_replaced_file_keeps_its_path_and_the_same_bytes_change_nothing()
    {
        var (map, imports) = Open();
        Put(map, imports, Sword, [1]);
        map.Save();

        Assert.Equal(ImportsError.PathTaken, Refused(() => Put(map, imports, Sword, [2])));
        map.Do(imports, edit => imports.Put(edit, Sword.ToUpperInvariant(), [1], replace: true));
        Assert.False(map.State().Dirty);

        map.Do(imports, edit => imports.Put(edit, Sword.ToUpperInvariant(), [2], replace: true));
        Assert.Equal([Sword], map.Save().Written);
        Assert.Equal([2], OnDisk(Sword));
        map.Undo();
        map.Save();
        Assert.Equal([1], OnDisk(Sword));
    }

    [Fact]
    public void A_path_that_no_file_can_have_is_refused_and_nothing_is_moved()
    {
        var (map, imports) = Open();
        Put(map, imports, Sword, [1]);
        Put(map, imports, "readme", [1]);

        foreach (var path in new[]
        {
            "", @"..\x.blp", @"a\\b.blp", "a\\", "a:b.blp", "épée.blp", ".hidden", "con.txt", @"nul\x.blp", "dot.", new string('a', 260),
            "war3map.w3i", "WAR3MAPSKIN.w3u", "war3mapMap.blp", "conversation.json", @"scripts\war3map.j", "(listfile)",
        })
        {
            Assert.Equal(ImportsError.BadPath, Refused(() => Move(map, imports, (Sword, path))));
        }

        Assert.Equal(ImportsError.PathTaken, Refused(() => Move(map, imports, (Sword, "README"))));
        Assert.Equal(ImportsError.PathTaken, Refused(() => Move(map, imports, (Sword, @"readme\x.blp"))));
        Assert.Equal(ImportsError.PathTaken, Refused(() => Move(map, imports, (Sword, "war3mapImported"), ("readme", @"war3mapImported\x"))));
        Assert.Equal(ImportsError.NoFile, Refused(() => Move(map, imports, (Shield, "x.blp"))));
        Assert.Equal(["readme", Sword], Paths(imports));

        // World Editor takes this one for the map's picture in the game's list.
        Move(map, imports, (Sword, "war3mapPreview.tga"));
        Assert.Equal(["readme", "war3mapPreview.tga"], Paths(imports));
    }

    [Fact]
    public void A_name_with_other_capitals_is_the_same_file()
    {
        var (map, imports) = Open();
        Put(map, imports, Sword, [1]);
        map.Save();

        Move(map, imports, (Sword, @"war3mapImported\btnsword.BLP"));
        map.Save();

        Assert.Equal([1], OnDisk(Sword));
        Assert.Equal([@"war3mapImported\btnsword.BLP"], Listed());
        Assert.Equal([@"war3mapImported\btnsword.BLP"], Paths(Open().Imports));
    }

    [Fact]
    public void World_Editors_list_is_read_as_it_wrote_it()
    {
        Write(ImportList.FileName, Fixtures.Bytes("we-imports/war3map.imp"));
        Write(@"Sound\Music\mp3Music\Credits.flac", [1, 2]);

        var (_, imports) = Open();
        var files = imports.Files.Values.Select(file => ImportedFile.Of(file, null)).ToDictionary(file => file.Path);

        Assert.Equal(9, files.Count);
        Assert.Equal(
            (@"war3mapImported\testtone.wav", ImportMode.Hd, true, "", ImportKind.Sound), PartsOf(@"_HD.w3mod\_Teen.w3mod\war3mapImported\testtone.wav"));
        Assert.Equal((@"war3mapImported\note.txt", ImportMode.Any, false, "enUS", ImportKind.Text), PartsOf(@"_Locales\enUS.w3mod\war3mapImported\note.txt"));
        Assert.Equal((@"war3mapImported\lamp.mdx", ImportMode.De, false, "", ImportKind.Model), PartsOf(@"_DE.w3mod\war3mapImported\lamp.mdx"));
        Assert.All(files.Keys, path => Assert.Equal(path, ImportPath.Of(path).ToString()));

        // It has this one with slashes. The others are in the list alone.
        Assert.Equal([1, 2], imports.ReadImport("Sound/Music/mp3Music/Credits.flac"));
        Assert.Null(imports.ReadImport(@"my\Folder\ODD name.xyz"));

        (string, ImportMode, bool, string, ImportKind) PartsOf(string path) =>
            files[path] is var file ? (file.Name, file.Mode, file.Teen, file.Locale, file.Kind) : default;
    }

    [Theory]
    [InlineData(@"\war3mapImported\BTNSword.blp")]
    [InlineData(@" war3mapImported/BTNSword.blp ")]
    public void A_path_that_the_list_has_otherwise_is_the_same_file(string listed)
    {
        Write(Sword, [1]);
        Write(ImportList.FileName, ListOf(listed, @"\war3mapImported\Gone.mdx"));
        var (map, imports) = Open();

        Assert.Equal([Sword, @"war3mapImported\Gone.mdx"], Paths(imports));
        Assert.Empty(imports.FileUses());

        map.Do(imports, edit => imports.Remove(edit, [Sword]));
        map.Save();
        Assert.Equal([@"war3mapImported\Gone.mdx"], Listed());
    }

    [Fact]
    public void A_path_in_the_list_that_no_file_can_have_is_only_not_there()
    {
        Write(ImportList.FileName, ListOf(@"war3mapImported\\Gone.mdx"));
        var (_, imports) = Open();

        Assert.Empty(imports.FileUses());
    }

    [Theory]
    [InlineData(@"war3mapImported\\Gone.mdx", "remove")]
    [InlineData(@"Textures\", "remove")]
    [InlineData("war3mapImported\\a?.mdx", "remove")]
    [InlineData(@"war3mapImported\\Gone.mdx", "rename")]
    [InlineData(@"war3mapImported\\Gone.mdx", "replace")]
    public void A_path_that_no_file_can_have_does_not_keep_the_map_from_being_saved(string gone, string how)
    {
        Write(ImportList.FileName, ListOf(gone));
        var (map, imports) = Open();

        switch (how)
        {
            case "rename":
                Move(map, imports, (gone, Sword));
                break;
            case "replace":
                map.Do(imports, edit => imports.Remove(edit, [gone]));
                Put(map, imports, Sword, [1]);
                break;
            default:
                map.Do(imports, edit => imports.Remove(edit, [gone]));
                break;
        }

        map.Copy();
        map.Save();

        Assert.Equal(how == "remove" ? [] : [Sword], Listed());
        Assert.Equal(how == "replace" ? [1] : null, OnDisk(Sword));
    }

    [Theory]
    [InlineData("Icons", @"Icons\a.blp")]
    [InlineData(@"Icons\a.blp", "Icons")]
    [InlineData(@"Icons\Units\a.blp", "Icons")]
    public void A_folder_and_a_file_can_change_places(string before, string after)
    {
        var (map, imports) = Open();
        Put(map, imports, before, [1]);
        map.Save();

        Move(map, imports, (before, after));
        map.Save();
        Assert.Null(OnDisk(before));
        Assert.Equal([1], OnDisk(after));

        map.Undo();
        map.Save();
        Assert.Equal([1], OnDisk(before));
        Assert.Null(OnDisk(after));
    }

    [Fact]
    public void A_file_for_one_language_of_the_archive_is_not_replaced()
    {
        _files.Dispose();
        _files = TempMap.OfArchive();
        var german = (MpqLocale)0x407;
        var archive = Path.Combine(_files.Folder, "german.w3x");
        var builder = new MpqArchiveBuilder();
        builder.AddFile(MpqFile.New(new MemoryStream([1]), Sword, german));
        builder.AddFile(MpqFile.New(new MemoryStream(ListOf(Sword)), ImportList.FileName));
        using (var file = File.Create(archive))
        {
            builder.SaveTo(file, new MpqArchiveCreateOptions());
        }

        var (map, imports) = Open(MapStore.Open(archive));

        Assert.Equal(ImportsError.BadPath, Refused(() => map.Do(imports, edit => imports.Put(edit, Sword, [2], replace: true))));
        map.Do(imports, edit => imports.Remove(edit, [Sword]));
        Assert.Equal(ImportsError.BadPath, Refused(() => Put(map, imports, Sword, [2])));
        Put(map, imports, Shield, [3]);
        Assert.Equal(ImportsError.BadPath, Refused(() => Move(map, imports, (Shield, Sword))));
    }

    [Fact]
    public void An_older_list_leaves_out_the_usual_folder()
    {
        // 8 is a file in the usual folder, 13 one whose path was typed.
        Write(ImportList.FileName, [1, 0, 0, 0, 2, 0, 0, 0, 8, .. "a.blp\0"u8, 13, .. "b.blp\0"u8]);
        Write(@"war3mapImported\a.blp", [1]);
        Write("b.blp", [2]);

        var (map, imports) = Open();
        Assert.Equal(["b.blp", @"war3mapImported\a.blp"], Paths(imports));

        Move(map, imports, (@"war3mapImported\a.blp", "c.blp"));
        map.Save();
        Assert.Equal(["b.blp", "c.blp"], Listed());
    }

    [Fact]
    public void Files_that_lie_in_the_map_are_there_too_and_a_save_lists_them()
    {
        Write("war3map.w3i", [1]);
        Write("war3mapSkin.w3u", [1]);
        Write("loose.mdx", [1, 2]);
        Write(@".git\config", [1]);
        Write(@"units\.keep", [1]);

        var (map, imports) = Open();
        Assert.Equal(["loose.mdx"], Paths(imports));
        Assert.True(imports.Has("war3map.w3i"));

        Put(map, imports, Sword, [1]);
        map.Save();
        Assert.Equal(["loose.mdx", Sword], Listed());
        Assert.True(File.Exists(Path.Combine(_files.Map, ".git", "config")));
    }

    [Fact]
    public void A_list_that_cannot_be_read_stays_and_so_do_the_files()
    {
        Write(ImportList.FileName, [9, 9, 9]);
        Write("loose.mdx", [1]);

        var (map, imports) = Open();

        Assert.NotNull(imports.Problem);
        Assert.Equal(["loose.mdx"], Paths(imports));
        Assert.Equal(ImportsError.ListFile, Refused(() => Put(map, imports, Sword, [1])));
    }

    [Fact]
    public void A_list_that_World_Editor_wrote_meanwhile_is_not_written_over()
    {
        var (map, imports) = Open();
        Assert.Empty(Paths(imports));
        Write(ImportList.FileName, Fixtures.Bytes("we-imports/war3map.imp"));

        Assert.Equal(MapError.ChangedOnDisk, Refused(() => Put(map, imports, Sword, [1])));

        (map, imports) = Open();
        Put(map, imports, Sword, [1]);
        Write(ImportList.FileName, [1, 0, 0, 0, 0, 0, 0, 0]);
        Assert.Equal(MapError.ChangedOnDisk, Refused(() => map.Save()));
        Assert.Null(OnDisk(Sword));
    }

    [Fact]
    public void Another_parts_edit_brings_a_file_with_it_and_one_undo_takes_back_both()
    {
        var (map, imports) = Open();
        var version = map.VersionOf(imports);

        Assert.Throws<InvalidOperationException>(() => map.Do(map.Strings, edit =>
        {
            imports.Put(edit, Sword, [1]);
            throw new InvalidOperationException();
        }));
        Assert.False(imports.Has(Sword));

        map.Do(map.Strings, edit => imports.Put(edit, Sword, [1]));
        Assert.True(imports.Has(Sword));
        Assert.NotEqual(version, map.VersionOf(imports));
        map.Undo();
        Assert.False(imports.Has(Sword));
        Assert.False(map.State().CanUndo);
    }

    [Fact]
    public void A_file_that_another_part_saved_is_there_after_the_save()
    {
        _files.Dispose();
        _files = TempMap.Of(null);
        var store = MapStore.Open(_files.Map);
        var map = new OpenMap(store, map => [map.Strings, new ImportsPart(map), new Lamp(map)]);
        var imports = map.Part<ImportsPart>();
        Assert.Empty(Paths(imports));
        map.Part<Lamp>().On = true;
        map.Do(map.Part<Lamp>(), edit => edit.Did(() => { }, () => { }));
        var version = map.VersionOf(imports);

        map.Save();

        Assert.Equal(["lamp.mdl"], Paths(imports));
        Assert.NotEqual(version, map.VersionOf(imports));
        Assert.Equal(0, imports.Changes());

        // An undo from before the save leaves it alone.
        Put(map, imports, Sword, [1]);
        map.Undo();
        map.Save();
        Assert.Equal(["lamp.mdl"], Listed());
    }

    [Fact]
    public void A_save_that_fails_part_way_loses_no_file()
    {
        var (map, imports) = Open();
        Put(map, imports, Sword, [1]);
        Put(map, imports, Shield, [2]);
        map.Save();
        Move(map, imports, (Sword, "a.blp"), (Shield, "b.blp"));

        using (new FileStream(Path.Combine(_files.Map, Shield), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(MapError.MapFile, Refused(() => map.Save()));
        }

        Assert.True(map.State().Dirty);
        map.Save();
        Assert.Equal([1], OnDisk("a.blp"));
        Assert.Equal([2], OnDisk("b.blp"));
        Assert.Null(OnDisk(Sword));
        Assert.Null(OnDisk(Shield));
        map.Undo();
        map.Save();
        Assert.Equal([1], OnDisk(Sword));
        Assert.Equal([2], OnDisk(Shield));
    }

    [Fact]
    public void The_backup_has_what_was_taken_away_and_a_copy_does_not()
    {
        var (map, imports) = Open();
        Put(map, imports, Shield, [2]);
        map.Save();
        map.Do(imports, edit => imports.Remove(edit, [Shield]));

        var copy = Assert.Single(map.Copy().Files, file => file.Name == Shield);
        Assert.Null(copy.Bytes);
        Assert.Equal([2], OnDisk(Shield));
        var report = map.Save();
        Assert.Equal([2], File.ReadAllBytes(Path.Combine(report.Backup, Shield)));
    }

    [Fact]
    public void Many_files_come_into_a_small_archive_and_leave_it_again()
    {
        var (map, imports) = Open(archive: true);
        var before = Paths(imports);
        map.Do(imports, edit =>
        {
            for (var i = 0; i < 1500; i++)
            {
                imports.Put(edit, $@"war3mapImported\{i}.blp", BitConverter.GetBytes(i));
            }
        });
        map.Save();

        var saved = MapStore.Open(_files.Map);
        Assert.Equal(1500 + before.Count, Paths(Open(saved).Imports).Count);
        Assert.Equal(BitConverter.GetBytes(1234), saved.Read(@"war3mapImported\1234.blp"));

        map.Undo();
        map.Save();
        Assert.Equal(before, Paths(Open(MapStore.Open(_files.Map)).Imports));
    }

    public void Dispose() => _files.Dispose();

    private static (OpenMap Map, ImportsPart Imports) Open(IMapStore store)
    {
        var map = new OpenMap(store, map => [map.Strings, new ImportsPart(map)]);
        return (map, map.Part<ImportsPart>());
    }

    private static void Put(OpenMap map, ImportsPart imports, string path, byte[] bytes) =>
        map.Do(imports, edit => imports.Put(edit, path, bytes));

    private static void Move(OpenMap map, ImportsPart imports, params (string From, string To)[] files) =>
        map.Do(imports, edit => imports.Move(edit, files.ToDictionary(file => file.From, file => file.To)));

    private static List<string> Paths(ImportsPart imports) => [.. imports.Files.Values.Select(file => file.Path).Order(StringComparer.Ordinal)];

    private static Enum Refused(Action call) => Assert.Throws<RefusedException>(call).Code;

    private (OpenMap Map, ImportsPart Imports) Open(bool archive = false)
    {
        if (archive)
        {
            _files.Dispose();
            _files = TempMap.OfArchive();
        }

        return Open(MapStore.Open(_files.Map));
    }

    private byte[]? OnDisk(string path) => MapStore.Open(_files.Map).Read(path);

    private IReadOnlyList<string> Listed() => ImportList.Paths(OnDisk(ImportList.FileName));

    // As a tool other than World Editor may write it.
    private static byte[] ListOf(params string[] paths)
    {
        var files = new ImportedFiles(ImportedFilesFormatVersion.v1);
        files.Files.AddRange(paths.Select(path => new War3Net.Build.Import.ImportedFile
        {
            Flags = ImportedFileFlags.UNK1 | ImportedFileFlags.UNK2, FullPath = path,
        }));
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(files);
        }

        return stream.ToArray();
    }

    private void Write(string path, byte[] bytes)
    {
        var file = Path.Combine(_files.Map, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, bytes);
    }

    // Stands in for a part that brings a file of its own into the map.
    private sealed class Lamp(OpenMap map) : IMapPart
    {
        public string Name => "lamp";

        public IReadOnlyList<string> Problems => [];

        public bool On { get; set; }

        public int Changes() => On && map.Store.Read("lamp.mdl") == null ? 1 : 0;

        public void Write(SaveFiles save)
        {
            if (On)
            {
                save.Put("lamp.mdl", [1]);
                save.Put(ImportList.FileName, ImportList.Changed(save.Read(ImportList.FileName), [], ["lamp.mdl"]) ?? save.Read(ImportList.FileName)!);
            }
        }

        public void Saved()
        {
        }
    }
}
