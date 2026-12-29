namespace MoonwellEditor.Files;

/// <summary>A write into a map's folder that failed at one file. The folder is as it was, but for what <see cref="Left"/> has.</summary>
/// <param name="name">The name of the file that could not be written or deleted.</param>
/// <param name="left">See <see cref="Left"/>.</param>
/// <param name="reason">What went wrong, whose message this one has.</param>
public sealed class MapFolderException(string name, IReadOnlyList<string> left, Exception reason) : IOException(reason.Message, reason)
{
    /// <summary>The name of the file that could not be written or deleted.</summary>
    public string Name { get; } = name;

    /// <summary>The names of the files that are as the write has them, as they could not be put back; none but for a second failure.</summary>
    public IReadOnlyList<string> Left { get; } = left;
}
