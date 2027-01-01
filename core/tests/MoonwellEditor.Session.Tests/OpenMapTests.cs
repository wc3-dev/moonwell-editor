namespace MoonwellEditor.Session.Tests;

/// <summary>Edits, undo and what is told of them, whatever the subjects.</summary>
public sealed class OpenMapTests
{
    [Fact]
    public void Undo_walks_back_over_every_subjects_edits_in_the_order_they_were_made()
    {
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b");
        Assert.True(map.State() is { Dirty: false, CanUndo: false, CanRedo: false });
        Assert.False(map.Undo());
        Assert.False(map.Redo());

        map.Text("a").Set("a1");
        map.Text("b").Set("b1");
        map.Text("a").Set("a2");
        Assert.True(map.State() is { Dirty: true, CanUndo: true, CanRedo: false });

        Assert.True(map.Undo());
        Assert.Equal(("a1", "b1"), (map.Text("a").Text, map.Text("b").Text));
        Assert.True(map.Undo());
        Assert.Equal(("a1", "old"), (map.Text("a").Text, map.Text("b").Text));
        Assert.True(map.State() is { Dirty: true, CanUndo: true, CanRedo: true });
        Assert.True(map.Undo());
        Assert.Equal(("old", "old"), (map.Text("a").Text, map.Text("b").Text));
        Assert.False(map.Undo());
        Assert.True(map.State() is { Dirty: false, CanUndo: false, CanRedo: true });

        Assert.True(map.Redo());
        Assert.True(map.Redo());
        Assert.Equal(("a1", "b1"), (map.Text("a").Text, map.Text("b").Text));

        // A new edit drops what could still be redone.
        map.Text("b").Set("b2");
        Assert.False(map.Redo());
        Assert.Equal(("a1", "b2"), (map.Text("a").Text, map.Text("b").Text));
    }

    [Fact]
    public void The_steps_of_an_edit_are_undone_from_the_last()
    {
        using var files = TextMap.Folder("a");
        var map = TextMap.Open(files, "a");
        var part = map.Text("a");

        map.Do(part, edit =>
        {
            part.Set(edit, "one");
            part.Set(edit, "two");
        });

        Assert.True(map.Undo());
        Assert.Equal("old", part.Text);
        Assert.False(map.Undo());
        Assert.True(map.Redo());
        Assert.Equal("two", part.Text);
    }

    [Fact]
    public void Edits_of_several_subjects_can_be_made_as_one_or_not_at_all()
    {
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b");
        var told = 0;
        map.Text("b").Set("b1");
        map.Changed += () => told++;

        map.Together(map.Text("a"), () =>
        {
            map.Text("a").Set("a1");
            map.Text("b").Set("b2");
            map.Text("a").Set("a2");
        });

        Assert.Equal(1, told);
        Assert.True(map.Undo());
        Assert.Equal(("old", "b1"), (map.Text("a").Text, map.Text("b").Text));
        Assert.Throws<InvalidOperationException>(() => map.Together(map.Text("a"), () =>
        {
            map.Text("a").Set("a3");
            map.Text("b").Set("b3");
            throw new InvalidOperationException();
        }));
        Assert.Equal(("old", "b1"), (map.Text("a").Text, map.Text("b").Text));

        // What was undone before can still be made again.
        Assert.True(map.Redo());
        Assert.Equal(("a2", "b2"), (map.Text("a").Text, map.Text("b").Text));
        map.Text("a").Set("a4");
        Assert.True(map.Undo());
        Assert.Equal("a2", map.Text("a").Text);
    }

    [Fact]
    public void Edits_that_go_on_with_each_other_are_undone_together()
    {
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b");
        void Stroke(int number, string text) => map.Do(map.Text("a"), edit => map.Text("a").Set(edit, text), number);

        Stroke(1, "one");
        Stroke(1, "two");
        Stroke(2, "three");
        Stroke(2, "four");

        Assert.True(map.Undo());
        Assert.Equal("two", map.Text("a").Text);
        Assert.True(map.Undo());
        Assert.Equal("old", map.Text("a").Text);
        Assert.False(map.Undo());
        Assert.True(map.Redo());
        Assert.Equal("two", map.Text("a").Text);
    }

    [Fact]
    public void An_edit_goes_on_with_none_before_another_an_undo_or_a_save()
    {
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b");
        void Stroke(string text) => map.Do(map.Text("a"), edit => map.Text("a").Set(edit, text), "stroke");

        Stroke("one");
        map.Text("b").Set("new");
        Stroke("two");
        map.Undo();
        Assert.Equal(("one", "new"), (map.Text("a").Text, map.Text("b").Text));

        map.Undo();
        Stroke("three");
        map.Save();
        Stroke("four");
        Assert.True(map.Dirty());
        map.Undo();
        Assert.Equal("three", map.Text("a").Text);
        Assert.False(map.Dirty());
    }

    [Fact]
    public void An_edit_that_changed_nothing_is_not_kept()
    {
        using var files = TextMap.Folder("a");
        var map = TextMap.Open(files, "a");
        var told = 0;
        map.Changed += () => told++;

        map.Text("a").Set("old");

        Assert.False(map.State().CanUndo);
        Assert.Equal(0, told);
    }

    [Fact]
    public void An_edit_that_fails_half_way_is_taken_back()
    {
        using var files = TextMap.Folder("a");
        var map = TextMap.Open(files, "a");
        var part = map.Text("a");
        var told = 0;
        map.Changed += () => told++;

        Assert.Throws<InvalidOperationException>(() => map.Do(part, edit =>
        {
            part.Set(edit, "one");
            throw new InvalidOperationException();
        }));

        Assert.Equal("old", part.Text);
        Assert.False(map.State().CanUndo);
        Assert.Equal(0, told);
    }

    [Fact]
    public void An_edit_gives_the_parts_it_changed_a_new_version()
    {
        using var files = TextMap.Folder("a", "b", "c");
        var map = TextMap.Open(files, "a", "b", "c");
        var (a, b, c) = (map.Version("a"), map.Version("b"), map.Version("c"));
        var told = 0;
        map.Changed += () => told++;

        map.Do(map.Text("a"), edit =>
        {
            map.Text("a").Set(edit, "new");
            map.Text("b").Set(edit, "new");
            edit.Touch(map.Text("b"));
        });
        var made = (map.Version("a"), map.Version("b"), map.Version("c"));
        Assert.True(made.Item1 > a && made.Item2 > b);
        Assert.Equal(c, made.Item3);

        // An undo and a redo change them too: a version never comes back.
        map.Undo();
        var undone = (map.Version("a"), map.Version("b"), map.Version("c"));
        Assert.True(undone.Item1 > made.Item1 && undone.Item2 > made.Item2);
        Assert.Equal(c, undone.Item3);
        map.Redo();
        Assert.True(map.Version("a") > undone.Item1);
        Assert.Equal(3, told);
    }

    [Fact]
    public void An_edit_changed_back_leaves_nothing_unsaved()
    {
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b");

        map.Text("a").Set("new");
        map.Text("b").Set("new");
        Assert.Equal([1, 1, 0], map.State().Parts.Values.Select(part => part.Changes));
        map.Text("a").Set("old");
        Assert.True(map.Dirty());
        map.Text("b").Set("old");

        Assert.False(map.Dirty());
        Assert.True(map.State().CanUndo);
    }

    [Fact]
    public void The_problems_are_every_parts_after_the_note_on_a_build_folder()
    {
        const string Note = "This is Moonwell's build output, rewritten by every build: edit the project's map/ folder";
        using var built = TempMap.Of(null, Path.Combine("MyMap", "build", "MyMap"));
        File.WriteAllText(Path.Combine(built.Root, "MyMap", "MyMap.csproj"), "<Project />\n");
        File.WriteAllText(built.File("a"), "bad");
        using var archive = TempMap.OfArchive(inside: Path.Combine("Sample", "build"));
        File.WriteAllText(Path.Combine(archive.Root, "Sample", "Sample.csproj"), "<Project />\n");
        using var other = TempMap.OfArchive(inside: Path.Combine("Other", "build"));

        Assert.Equal([Note, "a is bad."], TextMap.Open(built, "a").Problems);
        Assert.Equal([Note], TextMap.Open(archive).Problems);
        Assert.Empty(TextMap.Open(other).Problems);
    }
}
