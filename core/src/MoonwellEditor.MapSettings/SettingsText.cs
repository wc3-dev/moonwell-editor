using System.Collections.Immutable;
using System.Text;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// One of the map's text files with settings, such as <c>war3mapMisc.txt</c>: values by their keys, in sections. It never changes itself.
/// What the editor does not know stays in it. It is written as World Editor writes it: sections and keys in order, a blank line after each
/// section, no mark at the start (3.0.1, and so are all 628 such files of the install's maps).
/// </summary>
internal sealed class SettingsText
{
    /// <summary>One without a value, as which the map has no file.</summary>
    public static readonly SettingsText Empty = new(ImmutableSortedDictionary.Create<SettingKey, string>(SettingKey.Order));

    private const string LineEnd = "\n";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly ImmutableSortedDictionary<SettingKey, string> _values;

    private SettingsText(ImmutableSortedDictionary<SettingKey, string> values) => _values = values;

    /// <summary>Its values, in the order they are written.</summary>
    public IEnumerable<KeyValuePair<SettingKey, string>> Values => _values;

    /// <summary>Reads a file; null for none.</summary>
    /// <exception cref="DecoderFallbackException">It is no text in UTF-8.</exception>
    public static SettingsText Read(byte[]? bytes)
    {
        var values = Empty._values.ToBuilder();
        var section = "";
        foreach (var line in Utf8.GetString(bytes ?? []).TrimStart('\uFEFF').Split('\n').Select(line => line.TrimEnd('\r')))
        {
            if (line.StartsWith('[') && line.IndexOf(']') is > 0 and var end)
            {
                section = line[1..end];
            }
            else if (!line.StartsWith("//", StringComparison.Ordinal) && line.IndexOf('=') is > 0 and var at)
            {
                values.TryAdd(new SettingKey(section, line[..at].Trim()), line[(at + 1)..]);
            }
        }

        return new SettingsText(values.ToImmutable());
    }

    /// <summary>A value as the file has it; null for none.</summary>
    public string? Get(SettingKey key) => _values.GetValueOrDefault(key);

    /// <summary>The same with another value, or without one for null. One that it has already gives the same again.</summary>
    public SettingsText With(SettingKey key, string? value) =>
        Get(key) == value ? this : new SettingsText(value == null ? _values.Remove(key) : _values.SetItem(key, value));

    /// <summary>The file; null when there is nothing to have one for.</summary>
    public byte[]? Write()
    {
        if (_values.IsEmpty)
        {
            return null;
        }

        var text = new StringBuilder();
        string? section = null;
        foreach (var (key, value) in _values)
        {
            if (!key.Section.Equals(section, StringComparison.OrdinalIgnoreCase))
            {
                text.Append(section == null ? "" : LineEnd).Append('[').Append(key.Section).Append(']').Append(LineEnd);
                section = key.Section;
            }

            text.Append(key.Key).Append('=').Append(value).Append(LineEnd);
        }

        return Utf8.GetBytes(text.Append(LineEnd).ToString());
    }
}

/// <summary>Where a value is in a file of settings. The game takes both whatever their case.</summary>
/// <param name="Section">The section, without its brackets.</param>
/// <param name="Key">The key.</param>
internal readonly record struct SettingKey(string Section, string Key)
{
    /// <summary>
    /// The order that World Editor writes them in, by which two that differ only in their case are the same. It goes by the small letters,
    /// which come after <c>_</c>.
    /// </summary>
    public static readonly IComparer<SettingKey> Order = Comparer<SettingKey>.Create((one, other) =>
        Compare(one.Section, other.Section) is not 0 and var sections ? sections : Compare(one.Key, other.Key));

    private static int Compare(string one, string other)
    {
        for (var i = 0; i < Math.Min(one.Length, other.Length); i++)
        {
            if (char.ToLowerInvariant(one[i]) - char.ToLowerInvariant(other[i]) is not 0 and var order)
            {
                return order;
            }
        }

        return one.Length - other.Length;
    }
}
