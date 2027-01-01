using System.Runtime.CompilerServices;
using MoonwellEditor.Files;

namespace MoonwellEditor.MapScript;

/// <summary>
/// Reads no more than the file has: a script's length can be damaged, and room would be made for all of it, some gigabytes. It also stops
/// before the stack is full. War3Net calls itself for what a file has in one another, and a stack that overflows ends the program.
/// </summary>
public sealed class FileReader(Stream file) : BinaryReader(file)
{
    /// <inheritdoc/>
    public override byte[] ReadBytes(int count) => base.ReadBytes((int)Math.Min(count, BaseStream.Length - BaseStream.Position));

    /// <inheritdoc/>
    public override int ReadInt32() => RuntimeHelpers.TryEnsureSufficientExecutionStack()
        ? base.ReadInt32()
        : throw new InvalidDataException(Texts.Get("file.tooDeep"));
}
