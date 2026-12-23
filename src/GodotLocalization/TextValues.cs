using System.Runtime.CompilerServices;

namespace HanumanInstitute.GodotLocalization;

// Places values in translated texts, for scenes and C# code alike.
internal static class TextValues
{
    // Reads the placeholders of a translation, or those of the original text when the translation is malformed.
    internal static CompositeFormat Parse(string translated, string original)
    {
        try
        {
            return CompositeFormat.Parse(translated);
        }
        catch (FormatException error)
        {
            Report(translated, original, error);
            return CompositeFormat.Parse(original);
        }
    }

    // Places a value, the items of a tuple or those of an array. A translation that asks for more values shows the original text.
    internal static string Place<T>(CompositeFormat translated, string original, T value, CultureInfo culture, Func<string, string> translate)
    {
        try
        {
            return Compose(translated, value, culture, translate);
        }
        catch (FormatException error) when (translated.Format != original)
        {
            Report(translated.Format, original, error);
            return Compose(CompositeFormat.Parse(original), value, culture, translate);
        }
    }

    // The count that Godot's plural rules receive. They read the absolute value, and Godot refuses a negative one.
    // A count beyond the range of int keeps its last nine digits above a billion, so that it never equals a small one such as 1.
    internal static int PluralCount(decimal count)
    {
        var size = Math.Abs(decimal.Truncate(count));
        return size <= int.MaxValue ? (int)size : (int)(1_000_000_000 + size % 1_000_000_000);
    }

    private static string Compose<T>(CompositeFormat format, T value, CultureInfo culture, Func<string, string> translate) =>
        value is ITuple tuple ? string.Format(culture, format, Items(tuple.Length, x => tuple[x], translate)) :
        value is object?[] array ? string.Format(culture, format, Items(array.Length, x => array[x], translate)) :
        value is Enum member ? string.Format(culture, format, new TranslatedEnum(member, translate)) :
        string.Format(culture, format, value);

    private static object?[] Items(int count, Func<int, object?> get, Func<string, string> translate)
    {
        var items = new object?[count];
        for (var i = 0; i < count; i++)
        {
            items[i] = get(i) is Enum member ? new TranslatedEnum(member, translate) : get(i);
        }
        return items;
    }

    private static void Report(string translated, string original, FormatException error) =>
        GD.PushError($"The translation '{translated}' of '{original}' can't place its values: {error.Message}");

    // The translated name of an enum value. A format such as {0:D} shows its number. Other values are data, such as the name of a player.
    private class TranslatedEnum(Enum value, Func<string, string> translate) : IFormattable
    {
        public string ToString(string? format, IFormatProvider? provider) =>
            string.IsNullOrEmpty(format) || format is "G" or "g" ? translate(value.ToString()) : value.ToString(format);

        public override string ToString() => ToString(null, null);
    }
}
