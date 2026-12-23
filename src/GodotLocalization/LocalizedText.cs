using System.Runtime.CompilerServices;

namespace HanumanInstitute.GodotLocalization;

/// <summary>
/// A text that Godot translates before the values are placed in it, such as "{0} coins".
/// It follows changes of the language. Use it on the main thread.
/// </summary>
public class LocalizedText
{
    private readonly Node? _node;
    private readonly string _text;
    private readonly string? _plural;
    private readonly StringName _context;
    private readonly CultureInfo? _culture;
    // The last translation, and the state it was read in. Plural forms aren't kept, as the count chooses them.
    private CompositeFormat? _format;
    private int _version;
    private bool _translates;
    private StringName? _domain;

    /// <summary>
    /// Initializes a text.
    /// </summary>
    /// <param name="text">The text with its placeholders, or a translation key.</param>
    /// <param name="node">The node that shows it, whose translation domain and mode apply, or null for the main domain.</param>
    /// <param name="plural">The plural form of the text, or null when it has none.</param>
    /// <param name="context">The translation context, or null for none.</param>
    /// <param name="culture">The culture that writes numbers and dates, or null for the current culture.</param>
    public LocalizedText(string text, Node? node = null, string? plural = null, string? context = null, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        _text = text;
        _node = node;
        _plural = plural;
        _context = context ?? "";
        _culture = culture;
        GodotLanguage.Watch();
    }

    /// <summary>
    /// Translates a text that places no value, and shows its braces as written.
    /// </summary>
    /// <returns>The text to show.</returns>
    public string Format()
    {
        lock (GodotLanguage.Gate)
        {
            return _node?.Atr(_text, _context) ?? TranslationServer.Translate(_text, _context).ToString();
        }
    }

    /// <summary>
    /// Translates the text and places a value in it.
    /// </summary>
    /// <param name="value">The value, or a tuple of the values. The first one is the count of a text with a plural form.</param>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>The text to show.</returns>
    public string Format<T>(T value) => Format(value, _plural == null ? 0 : CountOf(value));

    /// <summary>
    /// Translates the text and places a value in it, with a count that isn't the first value.
    /// </summary>
    /// <param name="value">The value, or a tuple of the values.</param>
    /// <param name="count">The count that chooses the plural form.</param>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>The text to show.</returns>
    /// <remarks>A translation that can't place its values is reported as a Godot error, and the text shows untranslated.</remarks>
    public string Format<T>(T value, decimal count)
    {
        var original = _plural != null && count != 1 ? _plural : _text;
        return TextValues.Place(Translate(original, count), original, value, _culture ?? GodotLanguage.Culture, TranslateName);
    }

    /// <summary>
    /// Gets the count that a value gives to a plural form: the value itself, or the first item of a tuple. A value that isn't a number counts as zero.
    /// </summary>
    /// <param name="value">The value, or a tuple of the values.</param>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>The count.</returns>
    public static decimal CountOf<T>(T value) =>
        (value is ITuple { Length: > 0 } tuple ? tuple[0] : value) switch
        {
            // A decimal holds neither an infinity nor the largest fractions.
            double number => Math.Abs(number) < 1e28 ? (decimal)number : 0,
            float number => Math.Abs(number) < 1e28 ? (decimal)number : 0,
            IConvertible number when number.GetTypeCode() is >= TypeCode.SByte and <= TypeCode.Decimal => number.ToDecimal(CultureInfo.InvariantCulture),
            _ => 0
        };

    // Translates the text, and reads the placeholders of the translation again only when it can have changed.
    private CompositeFormat Translate(string original, decimal count)
    {
        if (_plural != null)
        {
            var size = TextValues.PluralCount(count);
            string form;
            lock (GodotLanguage.Gate)
            {
                form = _node?.AtrN(_text, _plural, size, _context) ?? TranslationServer.TranslatePlural(_text, _plural, size, _context).ToString();
            }
            return TextValues.Parse(form, original);
        }
        var translates = _node?.CanAutoTranslate() ?? true;
        var domain = _node?.GetTranslationDomain();
        if (_format != null && _version == GodotLanguage.Version && _translates == translates && domain == _domain && GodotLanguage.IsWatching)
        {
            domain?.Dispose();
            return _format;
        }
        _domain?.Dispose();
        _domain = domain;
        _translates = translates;
        _version = GodotLanguage.Version;
        _format = TextValues.Parse(Format(), original);
        return _format;
    }

    // Translates the name of an enum value, as Godot does for one shown alone.
    private string TranslateName(string name)
    {
        lock (GodotLanguage.Gate)
        {
            return _node?.Atr(name) ?? TranslationServer.Translate(name).ToString();
        }
    }
}
