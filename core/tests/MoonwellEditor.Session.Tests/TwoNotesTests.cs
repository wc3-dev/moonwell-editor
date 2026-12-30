namespace MoonwellEditor.Session.Tests;

/// <summary>A save that has something to tell of the archive and of what a part left out.</summary>
public sealed class TwoNotesTests
{
    [Fact]
    public void A_parts_note_is_told_beside_the_archives_each_on_a_line_of_its_own()
    {
        using var files = TempMap.OfArchive();
        var store = new SavedWithAnError(MapArchive.Open(files.Map));
        var map = new OpenMap(store, map =>
            [new TextPart(map, "war3map.txt", save => save.Note("The script was left as it was:\r\nodd.")), map.Strings]);
        map.Text("war3map.txt").Set("new");

        Assert.Equal("The old file could not be deleted.\nThe script was left as it was: odd.", map.Save().Note);
    }

    // An archive that is saved, though something went wrong afterwards.
    private sealed class SavedWithAnError(MapArchive archive) : IMapStore
    {
        public string Path => archive.Path;

        public bool IsArchive => true;

        public byte[]? Read(string name) => archive.Read(name);

        public string? WriteProblem(string name) => archive.WriteProblem(name);

        public string Stamp(string name) => archive.Stamp(name);

        public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
        {
            archive.Write(files, stamp);
            throw MapArchiveException.SavedWithError(Path, new IOException("Simulated"), "The old file could not be deleted.");
        }
    }
}
