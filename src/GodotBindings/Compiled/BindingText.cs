using System.ComponentModel;
using System.Globalization;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Shows the values of one binding as text: in the culture of the binding, through its format if it has one.
/// The node translates the format, and its plural form for a count, as it translates its own text:
/// a format is a translation key, or the source text of a translation.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public class BindingText
{
    private readonly LocalizedText? _text;

    /// <summary>
    /// Initializes the text of a binding.
    /// </summary>
    /// <param name="node">The node that shows it.</param>
    /// <param name="format">The text that places the values, or null to show the value alone.</param>
    /// <param name="plural">The plural form of the format, or null.</param>
    /// <param name="culture">The culture that writes numbers and dates, or null for the current culture.</param>
    /// <param name="context">The translation context of the format, or null.</param>
    public BindingText(Node node, string? format = null, string? plural = null, CultureInfo? culture = null, string? context = null)
    {
        _culture = culture;
        _text = format == null ? null : new(format, node, plural, context, culture);
    }

    private readonly CultureInfo? _culture;

    /// <summary>
    /// Shows a model value as text, without a format.
    /// </summary>
    /// <param name="value">The model value.</param>
    /// <param name="culture">The culture that formats numbers and dates, or null for the current culture.</param>
    /// <typeparam name="T">The type of the model value.</typeparam>
    /// <returns>The text, or null for a null value so that a fallback applies.</returns>
    public static string? Show<T>(T value, CultureInfo? culture = null) =>
        value is null ? null :
        value is IFormattable formattable ? formattable.ToString(null, culture ?? GodotLanguage.Culture) :
        value.ToString() ?? "";

    /// <summary>
    /// Reads the value that a player typed.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="culture">The culture that writes numbers and dates, or null for the current culture.</param>
    /// <typeparam name="T">The type of the model value.</typeparam>
    /// <returns>The value.</returns>
    /// <exception cref="FormatException">The text is not a value of the type, so the binding ignores the edit.</exception>
    /// <exception cref="OverflowException">The number is out of range, so the binding ignores the edit.</exception>
    public static T Parse<T>(string text, CultureInfo? culture = null)
        where T : IParsable<T> =>
        T.Parse(text, culture ?? GodotLanguage.Culture);

    /// <summary>
    /// Reads the value that a player typed, where an empty text means no value.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="culture">The culture that writes numbers and dates, or null for the current culture.</param>
    /// <typeparam name="T">The type of the model value.</typeparam>
    /// <returns>The value, or null.</returns>
    /// <exception cref="FormatException">The text is not a value of the type, so the binding ignores the edit.</exception>
    /// <exception cref="OverflowException">The number is out of range, so the binding ignores the edit.</exception>
    public static T? ParseOptional<T>(string text, CultureInfo? culture = null)
        where T : struct, IParsable<T> =>
        string.IsNullOrWhiteSpace(text) ? null : Parse<T>(text, culture);

    /// <summary>
    /// Gets the culture of the binding.
    /// </summary>
    public CultureInfo Culture => _culture ?? GodotLanguage.Culture;

    /// <summary>
    /// Shows a value as text.
    /// </summary>
    /// <param name="value">The value, or the ValueTuple of the values. The first one chooses the plural form.</param>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>The text, or null for a null value so that a fallback applies.</returns>
    public string? Format<T>(T value) => Format(value, value);

    /// <summary>
    /// Shows a value that a converter returned, whose plural form follows the value of the model.
    /// </summary>
    /// <param name="value">The converted value.</param>
    /// <param name="source">The value of the model, or the ValueTuple of the values whose first one is the count.</param>
    /// <typeparam name="T">The type of the converted value.</typeparam>
    /// <typeparam name="TSource">The type of the value of the model.</typeparam>
    /// <returns>The text, or null for a null value so that a fallback applies.</returns>
    public string? Format<T, TSource>(T value, TSource source) =>
        value is null ? null :
        _text == null ? Show(value, _culture) :
        _text.Format(value, LocalizedText.CountOf(source));
}
