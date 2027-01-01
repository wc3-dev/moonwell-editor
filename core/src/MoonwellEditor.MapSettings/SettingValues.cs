using System.Globalization;
using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Objects;

namespace MoonwellEditor.MapSettings;

/// <summary>What a typed value of a setting may be, how it is written, and what World Editor would have against it.</summary>
public static class SettingValues
{
    /// <summary>The kind of a value that is a color, <c>#rrggbb</c>.</summary>
    public const string Color = "color";

    /// <summary>The kind of a text with more than one line.</summary>
    public const string Lines = "lines";

    /// <summary>The kind of a value that names a file with objects.</summary>
    public const string ObjectFile = "objectFile";

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>
    /// A typed value as the setting has it: numbers as World Editor writes them, <c>1</c> or <c>0</c> for yes or no, one of its list.
    /// </summary>
    /// <param name="label">What the setting is called.</param>
    /// <param name="type">Its type.</param>
    /// <param name="meta">World Editor's own type for it, or one of those here.</param>
    /// <param name="choices">Its list; null for none.</param>
    /// <param name="value">What was typed.</param>
    /// <param name="before">What it was, as the file has it. A number that a list keeps stays as it was written.</param>
    /// <exception cref="RefusedException">
    /// <see cref="ObjectsError.NotNumber"/>, <see cref="ObjectsError.BadValue"/> or <see cref="ObjectsError.BadText"/>.
    /// </exception>
    public static string Parse(string label, FieldType type, string? meta, ChoiceList? choices, string value, string before = "")
    {
        switch (type)
        {
            case FieldType.Int:
                return Whole(label, value);
            case FieldType.Float:
                return Number(label, meta, value);
            case FieldType.Bool:
                return value is "0" or "1"
                    ? value
                    : throw new RefusedException(ObjectsError.BadValue, Texts.Get("error.notYesNo", ("field", label), ("value", value)));
            case FieldType.Choice when choices is { Flags: true }:
                return Whole(label, value);
            case FieldType.Choice:
                return choices?.Entries.FirstOrDefault(entry => entry.Value.Equals(value, StringComparison.OrdinalIgnoreCase))?.Value
                    ?? throw new RefusedException(ObjectsError.BadValue, Texts.Get(
                        "error.notListed",
                        ("field", label),
                        ("values", string.Join(", ", choices?.Entries.Take(12).Select(entry => entry.Value) ?? [])),
                        ("value", value)));
        }

        if (IsNumbers(meta))
        {
            var kept = meta == "unrealList" ? before.Split(',') : [];
            return value.Trim().Length == 0 ? "" : string.Join(',', value.Split(',').Select(each => each.Trim()).Select(each =>
                kept.Contains(each) ? each : meta == "intList" ? Whole(label, each) : Number(label, meta, each)));
        }

        if (meta == Color && !IsColor(value))
        {
            throw new RefusedException(ObjectsError.BadValue, Texts.Get("mapSettings.notColor", ("field", label), ("value", value)));
        }

        return CanHold(value) ? value : throw new RefusedException(ObjectsError.BadText, Texts.Get("error.badText"));
    }

    /// <summary>Whether a value of a type is a list of numbers, split by commas.</summary>
    public static bool IsNumbers(string? meta) => meta is "intList" or "unrealList" or "defenseTable" or "attackTable";

    /// <summary>Whether two values are the same: numbers are, in whatever way each is written, and none is 0.</summary>
    public static bool Same(FieldType type, string? meta, string one, string other)
    {
        if (one == other)
        {
            return true;
        }

        if (type is not (FieldType.Int or FieldType.Float or FieldType.Bool) && !IsNumbers(meta))
        {
            return false;
        }

        var (ones, others) = (one.Split(','), other.Split(','));
        return ones.Length == others.Length && ones.Zip(others).All(pair => NumberOf(pair.First) is { } number && number == NumberOf(pair.Second));

        static float? NumberOf(string text) => text.Trim().Length == 0 ? 0
            : float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number
            : null;
    }

    /// <summary>
    /// What World Editor has against a value that the map sets; null for nothing. It is kept all the same. The numbers that the standard one
    /// has too are never wrong. World Editor takes no value for any of them, whatever its tables say (<c>canBeEmpty</c>).
    /// </summary>
    public static string? Warning(
        double? min, double? max, int? maxLength, FieldType type, string? meta, string value, string standard)
    {
        List<string> warnings = [];
        var numbers = type is FieldType.Int or FieldType.Float || IsNumbers(meta)
            ? value.Split(',').Except(standard.Split(',')).Select(each => double.TryParse(each, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : (double?)null).OfType<double>().ToList()
            : [];
        if (max is { } most && numbers.Exists(number => number > most))
        {
            warnings.Add(Texts.Get("limit.above", ("limit", most)));
        }

        if (min is { } least && numbers.Exists(number => number < least))
        {
            warnings.Add(Texts.Get("limit.below", ("limit", least)));
        }

        if (maxLength is { } length && value.Length > length)
        {
            warnings.Add(Texts.Get("limit.tooLong", ("limit", length)));
        }

        return warnings.Count == 0 ? null : string.Join(' ', warnings);
    }

    /// <summary>What sorts a setting among the others of its group, by its place there.</summary>
    public static string Place(int place) => place.ToString("0000", CultureInfo.InvariantCulture);

    /// <summary>A number as the page has it.</summary>
    public static string Shown(float number) => number.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>A whole number as the page has it.</summary>
    public static string Shown(int number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>A color as the page has it.</summary>
    public static string Shown(System.Drawing.Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    /// <summary>The color that the page has so, with nothing of what is behind it to be seen.</summary>
    public static System.Drawing.Color ColorOf(string text)
    {
        var bytes = Convert.FromHexString(text.AsSpan(1));
        return System.Drawing.Color.FromArgb(byte.MaxValue, bytes[0], bytes[1], bytes[2]);
    }

    /// <summary>The number that a value which was parsed is.</summary>
    public static float FloatOf(string text) => float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>The whole number that a value which was parsed is.</summary>
    public static int IntOf(string text) => int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);

    private static bool IsColor(string text) => text.Length == 7 && text[0] == '#' && text.AsSpan(1).IndexOfAnyExcept(System.Buffers.SearchValues.Create("0123456789abcdefABCDEF")) < 0;

    private static string Whole(string label, string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? Shown(number)
            : throw new RefusedException(ObjectsError.NotNumber, Texts.Get("error.notWhole", ("field", label), ("value", text)));

    // World Editor writes a number of a list or a table with two decimals, a "real" with six and any other with as many of six as it
    // needs, one at least.
    private static string Number(string label, string? meta, string text)
    {
        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !float.IsFinite(number))
        {
            throw new RefusedException(ObjectsError.NotNumber, Texts.Get("error.notNumber", ("field", label), ("value", text)));
        }

        return meta switch
        {
            "defenseTable" or "attackTable" or "unrealList" => With(2, "0.00"),
            "real" => With(6, "0.000000"),
            "unreal" => With(6, "0.0#####"),
            _ => Shown(number),
        };

        // By the number that the text comes to, which is seldom just what was typed, and to the even one from halfway, as in C.
        string With(int decimals, string format) => MathF.Abs(number) < 1e15f
            ? Math.Round((decimal)(double)number, decimals, MidpointRounding.ToEven).ToString(format, CultureInfo.InvariantCulture)
            : number.ToString(format, CultureInfo.InvariantCulture);
    }

    // A line of a file ends with a zero in some, and none has half a letter.
    private static bool CanHold(string text)
    {
        try
        {
            StrictUtf8.GetByteCount(text);
            return !text.Contains('\0');
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }
}
