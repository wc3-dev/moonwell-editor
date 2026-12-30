using System.Buffers.Binary;
using System.Globalization;
using War3Net.CodeAnalysis.Jass;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>An object's id in a map's script.</summary>
internal static class RawCodes
{
    /// <summary>
    /// An id between single quotes in JASS, or, where one of its signs would end or change what is between them (<c>h'01</c>), the
    /// number that it is.
    /// </summary>
    public static string Of(int id) => IsNumber(id) ? "$" + Number(id) : JassLiteral.FourCC(id);

    /// <summary>The same as <see cref="JassToLua"/> makes it.</summary>
    public static string OfLua(int id) => IsNumber(id) ? "0x" + Number(id) : $"FourCC({JassLiteral.String(id.ToRawcode())})";

    private static bool IsNumber(int id) => id.ToRawcode().AsSpan().ContainsAny('\'', '\\');

    private static string Number(int id) => BinaryPrimitives.ReverseEndianness(id).ToString("X8", CultureInfo.InvariantCulture);
}
