namespace MoonwellEditor.Contract;

/// <summary>This repository's folder.</summary>
public static class Repository
{
    /// <summary>The folder above the running program that holds the solution.</summary>
    public static string Root()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "MoonwellEditor.Core.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException("There is no MoonwellEditor.Core.slnx above " + AppContext.BaseDirectory);
    }
}
