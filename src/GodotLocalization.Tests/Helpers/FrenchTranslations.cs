using System;
using System.Globalization;
using Godot;

namespace HanumanInstitute.GodotLocalization.Tests;

/// <summary>Adds the French texts of the checks, and restores the language when disposed.</summary>
public class FrenchTranslations : IDisposable
{
    private readonly string _locale = TranslationServer.GetLocale();
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly Translation _french = new() { Locale = "fr" };

    public FrenchTranslations()
    {
        _french.AddMessage("{0} keeps {1:N1} coins", "{1:N1} pièces chez {0}");
        _french.AddMessage("COINS_LABEL", "Pièces : {0}");
        _french.AddMessage("Same", "Same");
        _french.AddMessage("Close", "Fermer");
        _french.AddMessage("Close", "Près", "distance");
        _french.AddMessage("Greedy {0}", "Avide {0} {1}");
        _french.AddMessage("Malformed {0}", "Mal formé {0");
        _french.AddMessage("Mode: {0}", "Mode : {0}");
        _french.AddMessage("Hidden", "Caché");
        _french.AddMessage("Closes at {0}", "Ferme à {0}", "shop");
        _french.AddPluralMessage("{0} coin", ["{0} pièce", "{0} pièces"]);
        _french.AddPluralMessage("{0} coin of {1}", ["{0} pièce de {1}", "{0} pièces de {1}"]);
        _french.AddPluralMessage("{0} bar", ["{0} barre", "{0} barres"], "metal");
        TranslationServer.AddTranslation(_french);
        GodotLanguage.Set("fr");
    }

    public void Dispose()
    {
        TranslationServer.RemoveTranslation(_french);
        GodotLanguage.Set(_locale, _culture);
    }
}
