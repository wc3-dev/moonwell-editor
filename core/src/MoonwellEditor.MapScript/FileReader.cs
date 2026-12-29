namespace MoonwellEditor.MapScript;

/// <summary>
/// Reads no more than the file has. A script's length can be damaged, and room would be made for all of it, some gigabytes.
/// </summary>
public sealed class FileReader(Stream file) : BinaryReader(file)
{
    /// <inheritdoc/>
    public override byte[] ReadBytes(int count) => base.ReadBytes((int)Math.Min(count, BaseStream.Length - BaseStream.Position));
}
