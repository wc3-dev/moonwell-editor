namespace MoonwellEditor.TestSupport;

/// <summary>The map files in tests/fixtures, copied beside the test assembly.</summary>
public static class Fixtures
{
    /// <summary>The folder that holds one folder per fixture.</summary>
    public static string Root => Path.Combine(AppContext.BaseDirectory, "fixtures");

    /// <summary>The path of a fixture's folder or file, named "folder" or "folder/file".</summary>
    public static string PathOf(string name) => Path.Combine(Root, name);

    /// <summary>The bytes of a fixture's file, named "folder/file".</summary>
    public static byte[] Bytes(string file) => File.ReadAllBytes(PathOf(file));
}
