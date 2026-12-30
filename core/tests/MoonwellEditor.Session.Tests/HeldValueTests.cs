using MoonwellEditor.Bridge;

namespace MoonwellEditor.Session.Tests;

/// <summary>What a part has of the map's files as one value, whatever that is.</summary>
public sealed class HeldValueTests : IDisposable
{
    private readonly TempMap _files = TextMap.Folder("a");
    private readonly OpenMap _map;
    private readonly HeldValue<string> _value;
    private int _reads;
    private int _checks;
    private string? _problem;

    public HeldValueTests()
    {
        _map = TextMap.Open(_files, "a");
        _value = new HeldValue<string>(_map, _map.Text("a"), Read, Check);
    }

    public void Dispose() => _files.Dispose();

    [Fact]
    public void It_is_read_once_when_it_is_first_asked_for_and_held_from_the_first_edit()
    {
        Assert.Equal(0, _reads);
        Assert.Equal(("old", "old", false), (_value.Now, _value.Saved, _value.IsHeld));

        _value.Do((_, now) => now + "er");
        _value.Do((_, now) => now + "!");
        Assert.Equal(("older!", "old", true), (_value.Now, _value.Saved, _value.IsHeld));
        Assert.Equal((1, 1), (_reads, _checks));
    }

    [Fact]
    public void An_undo_takes_an_edit_back_and_a_redo_makes_it_again()
    {
        _value.Do((_, _) => "new");
        Assert.True(_map.Undo());
        Assert.Equal(("old", true), (_value.Now, _value.IsHeld));
        Assert.True(_map.Redo());
        Assert.Equal("new", _value.Now);
    }

    [Fact]
    public void An_edit_that_gives_the_same_changed_nothing()
    {
        _value.Do((_, now) => $"{now}");
        Assert.False(_map.State().CanUndo);
    }

    [Fact]
    public void It_is_as_saved_only_once_it_was_held()
    {
        _value.Do((_, _) => "new");
        _value.KeepSaved();
        Assert.Equal("new", _value.Saved);
        Assert.True(_map.Undo());
        Assert.Equal(("old", "new"), (_value.Now, _value.Saved));
    }

    [Fact]
    public void What_cannot_be_edited_is_not_held()
    {
        _problem = "Not this one.";
        Assert.Throws<RefusedException>(() => _value.Do((_, _) => "new"));
        Assert.Equal(("old", false), (_value.Now, _value.IsHeld));

        _problem = null;
        _value.Do((_, _) => "new");
        Assert.Equal("new", _value.Now);
    }

    [Fact]
    public void While_another_program_has_its_file_it_is_read_again_with_each_question()
    {
        var (isUnread, told) = (true, 0);
        var value = new HeldValue<string>(_map, _map.Text("a"), Read, Check, () => isUnread);
        _map.Changed += () => told++;
        Assert.Equal(("old", "old"), (value.Now, value.Now));
        Assert.Equal((2, 0), (_reads, told));

        isUnread = false;
        _ = value.Now;
        Assert.Equal(2, _reads);
    }

    private string Read()
    {
        _reads++;
        return "old";
    }

    private void Check()
    {
        _checks++;
        if (_problem != null)
        {
            throw new RefusedException(MapError.ChangedOnDisk, _problem);
        }
    }
}
