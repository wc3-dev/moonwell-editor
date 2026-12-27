using System.Globalization;
using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Objects;

/// <summary>What a typed value may be, and how an object file stores it.</summary>
internal static class FieldValues
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>
    /// A typed value as the field's file stores it: a whole number, a number with a <c>.</c>, or text. A yes/no field takes
    /// <c>1</c> or <c>0</c> only. A choice of one value takes one of its list's values (case does not matter, and the other
    /// spellings the game's data uses count too), and is stored as the list spells it; a label is not a value.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="ObjectsError.NotNumber"/>, <see cref="ObjectsError.BadValue"/> or <see cref="ObjectsError.BadText"/>.
    /// </exception>
    public static FieldValue Parse(GameData game, FieldInfo field, string value)
    {
        if (field.Type == FieldType.Bool)
        {
            return Whole(value) is 0 or 1
                ? new FieldValue.Int(Whole(value)!.Value)
                : throw new RefusedException(
                    ObjectsError.BadValue, Texts.Get("error.notYesNo", ("field", field.Label), ("value", value)));
        }

        if (SingleChoice(game, field) is { } list)
        {
            value = AsListed(field, list, value);
        }

        switch (field.Store)
        {
            case FieldStore.Int:
                return Whole(value) is { } whole
                    ? new FieldValue.Int(whole)
                    : throw new RefusedException(
                        ObjectsError.NotNumber, Texts.Get("error.notWhole", ("field", field.Label), ("value", value)));
            case FieldStore.Real or FieldStore.Unreal:
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var real)
                    || !float.IsFinite(real))
                {
                    throw new RefusedException(
                        ObjectsError.NotNumber, Texts.Get("error.notNumber", ("field", field.Label), ("value", value)));
                }

                // An upgrade's effect can take whole numbers where the file has room for any.
                if (field.Type == FieldType.Int && real != MathF.Truncate(real))
                {
                    throw new RefusedException(
                        ObjectsError.NotNumber, Texts.Get("error.notWhole", ("field", field.Label), ("value", value)));
                }

                return field.Store == FieldStore.Real ? new FieldValue.Real(real) : new FieldValue.Unreal(real);
            default:
                return CanHold(value)
                    ? new FieldValue.Text(value)
                    : throw new RefusedException(ObjectsError.BadText, Texts.Get("error.badText"));
        }
    }

    /// <summary>
    /// Whether a value is the standard one (shown as text): numbers are compared as numbers, and values of a list as the list spells
    /// them (the game's data spells some unlike World Editor's list: a doodad's occlusion is "no occlusion" there and "No occlusion"
    /// in the list, a target "enemy" and "enemies"). Several of a list are the same in any order. A number the data has no value for
    /// is 0 in the game, and a yes/no field No.
    /// </summary>
    public static bool IsStandard(GameData game, FieldInfo field, FieldValue value, string standard)
    {
        if (value is not FieldValue.Text && standard.Length == 0)
        {
            standard = "0";
        }

        return value switch
        {
            FieldValue.Int number => double.TryParse(standard, NumberStyles.Float, CultureInfo.InvariantCulture, out var other)
                && other == number.Value,
            FieldValue.Real real => SameReal(real.Value, standard),
            FieldValue.Unreal unreal => SameReal(unreal.Value, standard),
            FieldValue.Text text => ListOf(game, field) switch
            {
                null => text.Value == standard,
                { Flags: true } list => Flags(list, text.Value).SetEquals(Flags(list, standard)),
                { } list => Spelled(list, text.Value) == Spelled(list, standard),
            },
            _ => false,
        };
    }

    // The list that a field's values are from.
    private static ChoiceList? ListOf(GameData game, FieldInfo field) =>
        field is { Type: FieldType.Choice, Choice: { } type } ? game.Choices.GetValueOrDefault(type) : null;

    // A field's list when it holds one value of it, not several (flags).
    private static ChoiceList? SingleChoice(GameData game, FieldInfo field) => ListOf(game, field) is { Flags: false } list ? list : null;

    private static HashSet<string> Flags(ChoiceList list, string value) =>
        [.. value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(flag => Spelled(list, flag))];

    // A value as its list spells it; one that is not in the list as it is.
    private static string Spelled(ChoiceList list, string value) => EntryOf(list, value)?.Value ?? value;

    // The value of a list that a text stands for: by the list's spelling, else by another one that the game's data uses.
    private static ChoiceEntry? EntryOf(ChoiceList list, string value)
    {
        bool Same(string spelling) => string.Equals(spelling, value, StringComparison.OrdinalIgnoreCase);
        return list.Entries.FirstOrDefault(entry => Same(entry.Value)) ?? list.Entries.FirstOrDefault(entry => entry.Alternates.Any(Same));
    }

    // The list's spelling of a value; for a list stored as a whole number, the number as the list writes it.
    private static string AsListed(FieldInfo field, ChoiceList list, string value)
    {
        var text = list.Store == FieldStore.Int && Whole(value) is { } number
            ? number.ToString(CultureInfo.InvariantCulture)
            : value;
        if (EntryOf(list, text) is { } entry)
        {
            return entry.Value;
        }

        const int Shown = 12;
        var values = string.Join(", ", list.Entries.Take(Shown).Select(each => each.Value));
        var more = list.Entries.Count > Shown ? ", ..." : "";
        throw new RefusedException(
            ObjectsError.BadValue,
            Texts.Get("error.notListed", ("field", field.Label), ("values", values + more), ("value", value)));
    }

    private static int? Whole(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static bool SameReal(float value, string standard) =>
        float.TryParse(standard, NumberStyles.Float, CultureInfo.InvariantCulture, out var other) && other == value;

    // Object files store text as UTF-8 ended by a NUL, so it can hold neither a NUL nor broken Unicode.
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
