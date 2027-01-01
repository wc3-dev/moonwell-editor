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

    // It counts bytes, as the time depends on the machine.
    [Fact]
    public void To_replace_many_files_does_not_grow_with_the_square_of_their_number()
    {
        var (map, imports) = Open();
        var paths = Enumerable.Range(0, 1000).Select(number => $@"war3mapImported\BTN{number}.blp").ToList();
        map.Do(imports, edit => paths.ForEach(path => imports.Put(edit, path, [1])));

        var before = GC.GetAllocatedBytesForCurrentThread();
        map.Do(imports, edit => paths.ForEach(path => imports.Put(edit, path, [2], replace: true)));

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 50_000_000);
        Assert.All(paths, path => Assert.Equal([2], imports.ReadImport(path)));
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

    // This editor wrote such a list before 0.5 was finished. World Editor's can have the other one, when a user imported it once.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_post_processing_file_is_no_import_and_goes_from_the_list(bool archive)
    {
        const string PostProcessing = "war3mapPostProcessing.txt";
        Open(archive);
        MapStore.Open(_files.Map).Write(
            [(ImportList.FileName, ListOf("war3mapMisc.txt", Shield, PostProcessing)), (Shield, [4]), (PostProcessing, [5]), ("war3mapMisc.txt", [6])]);
        var (map, imports) = Open(MapStore.Open(_files.Map));
        Assert.Contains(Shield, Paths(imports));
        Assert.DoesNotContain(PostProcessing, Paths(imports));
        Assert.Equal(ImportsError.NoFile, Refused(() => map.Do(imports, edit => imports.Remove(edit, [PostProcessing]))));
        Assert.Empty(map.Save().Written);

        // The archive has one more file, which was not in the list.
        string[] others = archive ? [@"Moonwell\hello.txt"] : [];
        Put(map, imports, Sword, [1]);
        map.Save();

        Assert.Equal(["war3mapMisc.txt", Shield, .. others, Sword], Listed());
        map.Undo();
        map.Save();
        Assert.Equal(["war3mapMisc.txt", Shield, .. others], Listed());
        Assert.Equal([5], OnDisk(PostProcessing));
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

    [Theory]
    [InlineData(Sword)]
    [InlineData(Shield)]
    public void A_removal_that_was_saved_in_part_and_then_undone_loses_no_file(string held)
    {
        var store = new Held(MapStore.Open(_files.Map));
        var (map, imports) = Open(store);
        Put(map, imports, Sword, [1]);
        Put(map, imports, Shield, [2]);
        map.Save();
        map.Do(imports, edit => imports.Remove(edit, [Sword, Shield]));
        store.Name = held;
        Assert.Equal(MapError.MapFile, Refused(() => map.Save()));
        store.Name = null;

        map.Undo();
        map.Save();

        Assert.False(map.State().Dirty);
        Assert.Equal([1], OnDisk(Sword));
        Assert.Equal([2], OnDisk(Shield));
        Assert.Equal([Sword, Shield], Listed().Order());
    }

    [Theory]
    [InlineData("undo")]
    [InlineData("remove")]
    [InlineData("rename")]
    public void What_a_failed_save_wrote_is_taken_back_by_the_next(string how)
    {
        var store = new Held(MapStore.Open(_files.Map));
        var (map, imports) = Open(store);
        Put(map, imports, Sword, [1]);
        map.Save();
        map.Do(imports, edit => imports.Put(edit, Sword, [9, 9], replace: true));
        Put(map, imports, Shield, [2]);
        
        // It is written after the two.
        store.Name = ImportList.FileName;
        Assert.Equal(MapError.MapFile, Refused(() => map.Save()));
        store.Name = null;

        switch (how)
        {
            case "undo":
                map.Undo();
                map.Undo();
                break;
            case "remove":
                map.Do(imports, edit => imports.Remove(edit, [Shield]));
                break;
            default:
                Move(map, imports, (Shield, "c.blp"));
                break;
        }

        map.Save();

        Assert.Equal(how == "undo" ? [1] : [9, 9], OnDisk(Sword));
        Assert.Null(OnDisk(Shield));
    }

    [Fact]
    public void Files_that_changed_places_in_a_failed_save_can_be_put_back_by_hand()
    {
        var store = new Held(MapStore.Open(_files.Map));
        var (map, imports) = Open(store);
        Put(map, imports, Sword, [1]);
        Put(map, imports, Shield, [2]);
        map.Save();
        Move(map, imports, (Sword, Shield), (Shield, Sword));

        // It is written after the other one.
        store.Name = Shield;
        Assert.Equal(MapError.MapFile, Refused(() => map.Save()));
        store.Name = null;

        Move(map, imports, (Sword, Shield), (Shield, Sword));
        map.Save();

        Assert.Equal([1], OnDisk(Sword));
        Assert.Equal([2], OnDisk(Shield));
        Assert.Equal([Sword, Shield], Listed().Order());
    }

    [Fact]
    public void What_a_failed_save_left_in_the_folder_is_not_there_once_it_is_undone()
    {
        var store = new Held(MapStore.Open(_files.Map));
        var (map, imports) = Open(store);
        Put(map, imports, Sword, [1]);
        store.Name = ImportList.FileName;
        Assert.Equal(MapError.MapFile, Refused(() => map.Save()));

        map.Undo();

        Assert.Equal([1], OnDisk(Sword));
        Assert.False(imports.Has(Sword));
        Assert.Null(imports.ReadImport(Sword));
        Put(map, imports, Sword, [2]);
        store.Name = null;
        map.Save();
        Assert.Equal([2], OnDisk(Sword));
    }

    [Fact]
    public void A_file_that_came_into_the_folder_meanwhile_is_not_written_over_without_a_word()
    {
        var (map, imports) = Open();
        Assert.Empty(Paths(imports));
        Write(Sword, [7, 7, 7]);

        Assert.Equal(ImportsError.PathTaken, Refused(() => Put(map, imports, Sword, [1])));
    }

    [Fact]
    public void The_page_is_told_of_a_file_that_came_into_the_folder_meanwhile()
    {
        var (map, imports) = Open();
        Put(map, imports, Shield, [2]);
        Write(Sword, [7, 7, 7]);
        var version = map.VersionOf(imports);

        Assert.Equal(ImportsError.PathTaken, Refused(() => Move(map, imports, (Shield, Sword))));

        Assert.Equal([Sword, Shield], Paths(imports));
        Assert.NotEqual(version, map.VersionOf(imports));
        Assert.Equal(1, map.State().Parts["imports"].Changes);
        map.Do(imports, edit => imports.Put(edit, Sword, [1], replace: true));
        map.Save();
        Assert.Equal([1], OnDisk(Sword));
        map.Undo();
        map.Save();
        Assert.Equal([7, 7, 7], OnDisk(Sword));
    }

    [Fact]
    public void A_list_that_is_locked_right_after_a_save_does_no_harm()
    {
        var store = new LockedOnce(MapStore.Open(_files.Map));
        var (map, imports) = Open(store);
        Put(map, imports, Sword, [1]);
        Put(map, imports, Shield, [2]);
        map.Save();
        map.Do(imports, edit => imports.Remove(edit, [Sword]));
        store.IsNext = true;
        map.Save();

        Assert.Null(imports.Problem);
        Assert.Equal([Shield], Paths(imports));
    }

    [Fact]
    public void A_moved_file_is_not_lost_when_the_list_is_locked_right_after_the_save()
    {
        var store = new LockedOnce(MapStore.Open(_files.Map));
        var (map, imports) = Open(store);
        Put(map, imports, "a.wai", [1]);
        map.Save();
        Move(map, imports, ("a.wai", "b.wai"));
        store.IsNext = true;
        map.Save();
        map.Undo();

        Assert.Null(imports.Problem);

        Assert.Equal(["a.wai"], Paths(imports));
        map.Save();
        Assert.Equal([1], OnDisk("a.wai"));
        Assert.Null(OnDisk("b.wai"));
    }

    [Fact]
    public void A_list_that_was_locked_when_it_was_first_read_is_read_again()
    {
        Write(ImportList.FileName, ListOf(Sword));
        Write(Shield, [2]);
        var store = new LockedOnce(MapStore.Open(_files.Map)) { IsLocked = true };
        var (map, imports) = Open(store);
        Assert.Equal([Shield], Paths(imports));
        var version = map.VersionOf(imports);

        Assert.Null(imports.Problem);

        Assert.Equal([Sword, Shield], Paths(imports));
        Assert.NotEqual(version, map.VersionOf(imports));
        Put(map, imports, "c.blp", [3]);
        map.Save();
        Assert.Equal([Sword, "c.blp", Shield], Listed());
    }

    [Fact]
    public void An_import_in_the_place_of_a_missing_file_can_be_undone_after_a_save()
    {
        Write(ImportList.FileName, ListOf(Sword));
        var (map, imports) = Open();
        Assert.Null(imports.ReadImport(Sword));
        map.Do(imports, edit => imports.Put(edit, Sword, [5], replace: true));
        map.Save();

        map.Undo();
        Assert.Null(imports.ReadImport(Sword));
        map.Save();
        Assert.Null(OnDisk(Sword));
    }

    [Fact]
    public void An_empty_file_can_take_the_place_of_a_missing_one()
    {
        Write(ImportList.FileName, ListOf(Sword));
        var (map, imports) = Open();

        map.Do(imports, edit => imports.Put(edit, Sword, [], replace: true));
        map.Save();

        Assert.Empty(OnDisk(Sword)!);
    }

    [Fact]
    public void A_missing_file_does_not_stand_for_the_one_whose_place_it_takes()
    {
        Write(ImportList.FileName, ListOf("a.blp"));
        Write("b.blp", [2]);
        var (map, imports) = Open();

        Move(map, imports, ("b.blp", "c.blp"), ("a.blp", "b.blp"));
        map.Save();

        Assert.Null(OnDisk("b.blp"));
        Assert.Null(imports.ReadImport("b.blp"));
        Assert.Equal([2], OnDisk("c.blp"));
        map.Undo();
        map.Save();
        Assert.Equal([2], OnDisk("b.blp"));
        Assert.Null(imports.ReadImport("a.blp"));
    }

    [Fact]
    public void Whether_the_folder_has_a_file_is_asked_without_looking_through_it()
    {
        Write("war3map.w3i", [1]);
        Write("loose.mdx", [1]);
        var store = new Held(MapStore.Open(_files.Map));
        var (_, imports) = Open(store);
        Assert.Equal(["loose.mdx"], Paths(imports));
        var looks = store.Looks;

        Assert.True(imports.Has("war3map.w3i"));
        Assert.True(imports.Has("Loose.mdx"));
        Assert.False(imports.Has("Sound/Interface/Warning.flac"));
        Assert.False(imports.Has("war3mapImported"));

        Assert.Equal(looks, store.Looks);
    }

    [Fact]
    public void A_file_taken_away_is_on_the_disk_until_the_save_and_not_in_a_copy()
    {
        var (map, imports) = Open();
        Put(map, imports, Shield, [2]);
        map.Save();
        map.Do(imports, edit => imports.Remove(edit, [Shield]));

        var copy = Assert.Single(map.Copy().Files, file => file.Name == Shield);
        Assert.Null(copy.Bytes);
        Assert.Equal([2], OnDisk(Shield));
        map.Save();
        Assert.Null(OnDisk(Shield));
    }

    // As when the map is played, and an icon is painted over in its folder after that.
    [Theory]
    [InlineData("copy")]
    [InlineData("held")]
    [InlineData("changed")]
    public void What_a_copy_or_a_save_that_failed_did_not_take_from_the_folder_is_still_read_there(string how)
    {
        Write("icon.blp", [1]);
        var store = new Refusing(MapStore.Open(_files.Map));
        var (map, imports) = Open(store);
        Move(map, imports, ("icon.blp", "sword.blp"));
        if (how == "copy")
        {
            Assert.Equal([1], map.Copy().Files.Single(file => file.Name == "sword.blp").Bytes);
        }
        else if (how == "held")
        {
            store.IsHeld = true;
            Assert.Equal(MapError.MapFile, Refused(() => map.Save()));
            store.IsHeld = false;
        }
        else
        {
            Write("sword.blp", [7]);
            Assert.Equal(MapError.ChangedOnDisk, Refused(() => map.Save()));
            File.Delete(Path.Combine(_files.Map, "sword.blp"));
        }

        Write("icon.blp", [2, 2]);

        Assert.Equal([2, 2], imports.ReadImport("sword.blp"));
        map.Undo();
        Assert.Equal([2, 2], imports.ReadImport("icon.blp"));
        map.Redo();
        map.Save();
        Assert.Equal([2, 2], OnDisk("sword.blp"));
        Assert.Null(OnDisk("icon.blp"));
        map.Undo();
        Assert.Equal([2, 2], imports.ReadImport("icon.blp"));
    }

    // As in a map that a protector took the names from.
    [Fact]
    public void A_file_of_an_archive_whose_name_nobody_knew_is_in_the_way_of_an_import_and_can_be_replaced()
    {
        using var archive = Unnamed((Sword, [1, 2]), (Shield, [3]));
        var (map, imports) = Open(MapStore.Open(archive.Map));
        Assert.Empty(Paths(imports));

        Assert.Equal(ImportsError.PathTaken, Refused(() => Put(map, imports, Sword, [1, 2, 3])));

        Assert.Equal([Sword], Paths(imports));
        Assert.Equal(2, imports.Need(Sword).Content.SizeIn(map.Store.Sizes()));
        Put(map, imports, "new.blp", [4]);
        map.Undo();
        map.Save();
        Assert.Equal([Sword], Paths(imports));
        map.Do(imports, edit => imports.Put(edit, Sword, [1, 2, 3], replace: true));
        map.Save();
        Assert.Equal([1, 2, 3], MapStore.Open(archive.Map).Read(Sword));
        map.Undo();
        map.Save();
        Assert.Equal([1, 2], MapStore.Open(archive.Map).Read(Sword));
        Assert.Equal([3], MapStore.Open(archive.Map).Read(Shield));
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

    // A map one of whose files another program holds: it can be read, but not written or deleted. Those written before it stay so.
    private sealed class Held(IMapStore map) : IMapStore
    {
        public string? Name { get; set; }
        public int Looks { get; private set; }
        public string Path => map.Path;
        public bool IsArchive => map.IsArchive;
        public byte[]? Read(string name) => map.Read(name);
        public byte[]? ReadImport(string path) => map.ReadImport(path);
        public bool Has(string name) => map.Has(name);
        public string? WriteProblem(string name) => map.WriteProblem(name);
        public string Stamp(string name) => map.Stamp(name);

        public IReadOnlyDictionary<string, long> Sizes()
        {
            Looks++;
            return map.Sizes();
        }

        public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
        {
            var before = files.TakeWhile(file => file.Name != Name).ToList();
            map.Write(before, stamp);
            if (before.Count < files.Count)
            {
                throw new MapFolderException(Name!, [.. before.Select(file => file.Name)], new IOException("Another program has it."));
            }
        }
    }

    // An archive with files whose names it does not say.
    private static TempMap Unnamed(params (string Name, byte[] Bytes)[] files)
    {
        var map = TempMap.OfArchive();
        using var archive = new MemoryStream();
        MpqArchive.Create(
            archive,
            [.. files.Append(("war3map.w3i", [1])).Select(file => MpqFile.New(new MemoryStream(file.Bytes), file.Name))],
            new MpqArchiveCreateOptions { ListFileCreateMode = MpqFileCreateMode.None, AttributesCreateMode = MpqFileCreateMode.None },
            leaveOpen: true).Dispose();
        File.WriteAllBytes(map.Map, archive.ToArray());
        return map;
    }

    // A map that another program holds: a save of it writes nothing.
    private sealed class Refusing(IMapStore map) : IMapStore
    {
        public bool IsHeld { get; set; }
        public string Path => map.Path;
        public bool IsArchive => map.IsArchive;
        public byte[]? Read(string name) => map.Read(name);
        public byte[]? ReadImport(string path) => map.ReadImport(path);
        public bool Has(string name) => map.Has(name);
        public string? WriteProblem(string name) => map.WriteProblem(name);
        public string Stamp(string name) => map.Stamp(name);
        public IReadOnlyDictionary<string, long> Sizes() => map.Sizes();

        public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
        {
            if (IsHeld)
            {
                throw new MapFolderException(files[0].Name, [], new IOException("Another program has it."));
            }

            map.Write(files, stamp);
        }
    }

    // A map whose list of imports another program holds once, right after it was written.
    private sealed class LockedOnce(IMapStore map) : IMapStore
    {
        public bool IsLocked { get; set; }
        public bool IsNext { get; set; }
        public string Path => map.Path;
        public bool IsArchive => map.IsArchive;
        public byte[]? ReadImport(string path) => map.ReadImport(path);
        public IReadOnlyDictionary<string, long> Sizes() => map.Sizes();
        public string? WriteProblem(string name) => map.WriteProblem(name);
        public string Stamp(string name) => map.Stamp(name);

        public byte[]? Read(string name)
        {
            if (IsLocked && name == ImportList.FileName)
            {
                IsLocked = false;
                throw new IOException("The process cannot access the file because it is being used by another process.");
            }

            return map.Read(name);
        }

        public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
        {
            map.Write(files, stamp);
            if (IsNext && files.Any(file => file.Name == ImportList.FileName))
            {
                (IsLocked, IsNext) = (true, false);
            }
        }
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

    [Fact]
    public void Redoing_a_new_import_refuses_to_overwrite_a_file_that_appeared_on_disk()
    {
        var (map, imports) = Open(archive: false);
        Put(map, imports, Sword, [1, 2, 3]);
        Assert.True(map.Undo());

        var path = Path.Combine(_files.Map, Sword);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [9, 9, 9]);

        Assert.True(map.Redo());
        var refused = Assert.Throws<RefusedException>(() => map.Save());
        Assert.Equal(MapError.ChangedOnDisk, refused.Code);
        Assert.Contains(Sword, refused.Message);
        Assert.Equal([9, 9, 9], File.ReadAllBytes(path));
    }

    [Fact]
    public void Redo_does_not_put_an_import_over_a_file_that_a_save_found()
    {
        var (map, imports) = Open();
        Put(map, imports, Sword, [1]);
        map.Undo();
        Write(Sword, [7, 7]);
        map.Save();
        Assert.Equal([7, 7], imports.ReadImport(Sword));

        map.Redo();

        Assert.Equal([1], imports.ReadImport(Sword));
        Assert.Equal(MapError.ChangedOnDisk, Refused(() => map.Save()));

        // Nor is it taken away with what stands in its place.
        map.Do(imports, edit => imports.Remove(edit, [Sword]));
        Assert.Equal(MapError.ChangedOnDisk, Refused(() => map.Save()));

        map.Undo();
        map.Undo();
        Assert.Equal([7, 7], imports.ReadImport(Sword));
        Assert.False(map.State().Dirty);
        map.Save();
        Assert.Equal([7, 7], OnDisk(Sword));
    }

    [Fact]
    public void Undo_does_not_put_a_removed_file_over_one_that_a_save_found()
    {
        Write(Sword, [1]);
        var (map, imports) = Open();
        map.Do(imports, edit => imports.Remove(edit, [Sword]));
        map.Save();
        Write(Sword, [7, 7]);
        Put(map, imports, Shield, [2]);
        map.Save();
        map.Undo();

        map.Undo();

        Assert.Equal([1], imports.ReadImport(Sword));
        Assert.Equal(MapError.ChangedOnDisk, Refused(() => map.Save()));
        map.Redo();
        map.Redo();
        Assert.Equal([7, 7], imports.ReadImport(Sword));
        map.Save();
        Assert.Equal([7, 7], OnDisk(Sword));

        // To replace it is an edit that knows of it.
        map.Do(imports, edit => imports.Put(edit, Sword, [3], replace: true));
        map.Save();
        map.Undo();
        map.Save();
        Assert.Equal([7, 7], OnDisk(Sword));
    }

    [Fact]
    public void A_file_that_another_part_saved_can_make_way_for_the_one_before_it()
    {
        Write("lamp.mdl", [5]);
        var map = new OpenMap(MapStore.Open(_files.Map), map => [map.Strings, new ImportsPart(map), new Lamp(map)]);
        var imports = map.Part<ImportsPart>();
        map.Do(imports, edit => imports.Remove(edit, ["lamp.mdl"]));
        map.Part<Lamp>().On = true;
        map.Save();
        Assert.Equal([1], imports.ReadImport("lamp.mdl"));
        map.Part<Lamp>().On = false;

        map.Undo();
        map.Save();

        Assert.Equal([5], OnDisk("lamp.mdl"));
    }

    // A copy, as the one that is played, and a save that is refused write nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_file_that_came_into_the_folder_is_found_also_after_a_copy_and_a_refused_save(bool copy)
    {
        var (map, imports) = Open();
        Put(map, imports, Sword, [1]);
        if (copy)
        {
            map.Copy();
            map.Undo();
            Write(Sword, [7]);
        }
        else
        {
            Write(Sword, [7]);
            Assert.Equal(MapError.ChangedOnDisk, Refused(() => map.Save()));
            map.Undo();
        }

        Assert.True(imports.Has(Sword));
        Assert.Equal([7], imports.ReadImport(Sword));
        Assert.Equal(ImportsError.PathTaken, Refused(() => Put(map, imports, Sword, [1])));
        map.Do(imports, edit => imports.Put(edit, Sword, [1], replace: true));
        map.Save();
        Assert.Equal([1], OnDisk(Sword));
    }

    [Fact]
    public void Files_that_come_and_go_on_disk_are_told_of_as_changed()
    {
        Write(@"_HD.w3mod\old.blp", [1]);
        var (map, imports) = Open();
        Assert.Equal([@"_HD.w3mod\old.blp"], Paths(imports));
        Assert.Empty(imports.TakeTouched());
        File.Delete(Path.Combine(_files.Map, @"_HD.w3mod\old.blp"));
        Write("new.blp", [2]);
        Put(map, imports, Sword, [3]);
        Assert.Equal([Sword], imports.TakeTouched());

        map.Save();

        Assert.Equal(["new.blp", "old.blp"], imports.TakeTouched().Order());
        Write(Shield, [4]);
        Assert.True(imports.Finds(Shield));
        Assert.Equal([Shield], imports.TakeTouched());
    }
}
