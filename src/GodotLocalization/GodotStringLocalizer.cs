using Microsoft.Extensions.Localization;

namespace HanumanInstitute.GodotLocalization;

/// <summary>
/// Reads Godot's translations, in the locale it uses, for the texts that C# code composes.
/// Register one instance as IStringLocalizer.
/// </summary>
/// <param name="domain">The translation domain to read, or null for the main one, which holds the translations of the project settings.</param>
/// <remarks>
/// It translates on any thread, as long as the language changes with GodotLanguage.
/// Placeholders such as {0} take their values in the current culture. A missing translation returns the name and reports ResourceNotFound.
/// An optimized translation, which Godot makes from a CSV file by default, doesn't keep its names, so GetAllStrings can't list it.
/// </remarks>
public class GodotStringLocalizer(StringName? domain = null) : IStringLocalizer
{
    // Godot separates the context from the message with this character in the names of a translation.
    private const char ContextSeparator = '\u0004';

    /// <inheritdoc />
    public LocalizedString this[string name] => InContext(name, "");

    /// <inheritdoc />
    public LocalizedString this[string name, params object[] arguments] => InContext(name, "", arguments);

    /// <summary>
    /// Translates a text in a context, which tells apart equal texts with different translations.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="context">The context that the translation declares, or an empty text for none.</param>
    /// <param name="arguments">The values of the placeholders.</param>
    /// <returns>The translation, or the text when there is none in that context.</returns>
    public virtual LocalizedString InContext(string text, string context, params object[] arguments)
    {
        string translated;
        bool isMissing;
        lock (GodotLanguage.Gate)
        {
            translated = Domain.Translate(text, context).ToString();
            isMissing = translated == text && !Exists(text, context);
        }
        return new(text, arguments.Length > 0 ? Place(translated, text, arguments) : translated, isMissing);
    }

    /// <summary>
    /// Translates the singular or plural form of a text that shows a count, such as "{0} coin" and "{0} coins".
    /// The rules of the locale choose the form, which takes the count as {0} followed by the arguments.
    /// </summary>
    /// <param name="singular">The text, and the name of its translation.</param>
    /// <param name="plural">The plural text, which shows when there is no translation.</param>
    /// <param name="count">The count that chooses the form.</param>
    /// <param name="arguments">The values of the placeholders after the count.</param>
    /// <returns>The translated form with its values.</returns>
    public virtual LocalizedString Plural(string singular, string plural, int count, params object[] arguments)
    {
        string translated;
        bool isMissing;
        lock (GodotLanguage.Gate)
        {
            translated = Domain.TranslatePlural(singular, plural, TextValues.PluralCount(count), "").ToString();
            isMissing = (translated == singular || translated == plural) && !Exists(singular, "");
        }
        return new(singular, Place(translated, count == 1 ? singular : plural, [count, .. arguments]), isMissing);
    }

    /// <summary>
    /// Lists the translations of the current locale that a name finds. Those with a context are left out.
    /// </summary>
    /// <param name="includeParentCultures">Whether to add those of a related locale, such as fr for fr_CA.</param>
    /// <returns>The names with their translation.</returns>
    public virtual IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
    {
        var seen = new HashSet<string>();
        var strings = new List<LocalizedString>();
        lock (GodotLanguage.Gate)
        {
            foreach (var translation in Translations(includeParentCultures))
            {
                foreach (var name in translation.GetMessageList())
                {
                    if (!name.Contains(ContextSeparator) && seen.Add(name))
                    {
                        strings.Add(new(name, translation.GetMessage(name).ToString()));
                    }
                }
            }
        }
        return strings;
    }

    private string Place(string translated, string original, object[] values) =>
        TextValues.Place(TextValues.Parse(translated, original), original, values, GodotLanguage.Culture, TranslateName);

    private string TranslateName(string name)
    {
        lock (GodotLanguage.Gate)
        {
            return Domain.Translate(name).ToString();
        }
    }

    // The caller holds the gate for the members below.
    // Whether a translation of the current locale defines the text, which may translate to itself.
    private bool Exists(string text, StringName context)
    {
        foreach (var translation in Translations(true))
        {
            if (translation.GetMessage(text, context).ToString().Length > 0)
            {
                return true;
            }
        }
        return false;
    }

    // The domain, which Godot can replace. An empty name is the main domain.
    private TranslationDomain Domain => TranslationServer.GetOrAddDomain(domain ?? "");

    // The translations of the current locale, or also those of a related one, such as fr for fr_CA.
    private IEnumerable<Translation> Translations(bool related)
    {
        var source = Domain;
        var locale = source.GetLocaleOverride();
        return source.FindTranslations(locale.Length > 0 ? locale : TranslationServer.GetLocale(), !related);
    }
}
