using System.Text;

namespace MoonwellEditor.Session.Tests;

/// <summary>A part of a map that stands in for a subject's: one file, as text of one character per byte.</summary>
internal sealed class TextPart : IMapPart
{
    private readonly OpenMap _map;
    private readonly Action<SaveFiles>? _onWrite;
    private string? _saved;

    public TextPart(OpenMap map, string file, Action<SaveFiles>? onWrite = null)
    {
        _map = map;
        _onWrite = onWrite;
        Name = file;
        Text = _saved = map.Read(file) is { } bytes ? Encoding.Latin1.GetString(bytes) : null;
    }

    public string Name { get; }

    public IReadOnlyList<string> Problems => Text == "bad" ? [$"{Name} is bad."] : [];

    public string? Text { get; private set; }

    public void Set(string text) => _map.Do(this, edit => Set(edit, text));

    public void Set(Edit edit, string text)
    {
        var before = Text;
        if (before != text)
        {
            Text = text;
            edit.Did(() => Text = text, () => Text = before);
        }
    }

    public int Changes() => Text == _saved ? 0 : 1;

    public void Write(SaveFiles save)
    {
        _onWrite?.Invoke(save);
        if (Text != null)
        {
            save.Put(Name, Encoding.Latin1.GetBytes(Text));
        }
    }

    public void Saved() => _saved = Text;
}

/// <summary>A map of the tests, with a <see cref="TextPart"/> for each file named.</summary>
internal static class TextMap
{
    public static OpenMap Open(TempMap map, params string[] files) => Open(MapStore.Open(map.Map), files);

    public static OpenMap Open(IMapStore store, params string[] files) =>
        new(store, map => [.. files.Select(file => new TextPart(map, file)), map.Strings]);

    public static TextPart Text(this OpenMap map, string file) => map.Parts.OfType<TextPart>().Single(part => part.Name == file);

    public static bool Dirty(this OpenMap map) => map.State().Dirty;

    public static int Version(this OpenMap map, string part) => map.State().Parts[part].Version;

    /// <summary>A folder map with these files, each holding "old".</summary>
    public static TempMap Folder(params string[] files)
    {
        var map = TempMap.Of(null);
        foreach (var file in files)
        {
            System.IO.File.WriteAllText(map.File(file), "old");
        }

        return map;
    }

    /// <summary>The path of a file of a folder map.</summary>
    public static string File(this TempMap map, string name) => Path.Combine(map.Folder, name);

    /// <summary>The code a refused call was refused with.</summary>
    public static Enum Refused(Action call) => Assert.Throws<RefusedException>(call).Code;
}
