namespace MoonwellEditor.Imports.Tests;

public sealed class ImportPathTests
{
    [Theory]
    [InlineData(@"_hd.w3mod\_locales\dede.w3mod\a.blp", ImportMode.Hd, false, "dede", "a.blp")]
    [InlineData(@"_Teen.w3mod\_HD.w3mod\a.blp", ImportMode.Any, true, "", @"_HD.w3mod\a.blp")]
    [InlineData(@"_HD.w3mod", ImportMode.Any, false, "", "_HD.w3mod")]
    [InlineData("a.blp", ImportMode.Any, false, "", "a.blp")]
    public void A_path_is_taken_apart(string path, ImportMode mode, bool teen, string locale, string name)
    {
        var place = ImportPath.Of(path);

        Assert.Equal((mode, teen, locale, name), (place.Mode, place.Teen, place.Locale, place.Name));
        Assert.Equal(path, place.ToString(), ignoreCase: true);
    }

    [Theory]
    [InlineData(@"x\..\..\Startup\bad.exe")]
    [InlineData(@"C:\bad.exe")]
    [InlineData(@"\\server\bad.exe")]
    public void A_path_that_leaves_the_folder_is_not_safe(string path) => Assert.False(ImportPath.IsSafe(path));

    [Fact]
    public void A_name_of_another_alphabet_can_be_written_to_a_folder() => Assert.True(ImportPath.IsSafe(@"ui\音乐.mp3"));
}
