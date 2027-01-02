namespace MoonwellEditor.Files.Tests;

/// <summary>The copies of the install's maps, which the test programs that run side by side share.</summary>
public sealed class InstallMapsTests
{
    [Fact]
    public void A_copy_that_another_test_program_has_open_is_taken_as_it_is()
    {
        using var files = TempMap.Of(null);
        var target = Path.Combine(files.Folder, "copies", "map.w3x");
        FileStream? others = null;

        InstallMaps.WriteOnce(target, () =>
        {
            // The other program is done with the same one first, and reads it.
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, [1]);
            others = File.OpenRead(target);
            return [2];
        });

        others!.Dispose();
        Assert.Equal([1], File.ReadAllBytes(target));
        Assert.Equal([target], Directory.GetFiles(Path.GetDirectoryName(target)!));
    }
}
