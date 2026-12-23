using System;
using System.Globalization;
using Godot;
using HanumanInstitute.GodotLocalization;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>Shows the game in French until it is disposed.</summary>
public class ShopTranslations : IDisposable
{
    private readonly string _locale = TranslationServer.GetLocale();
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly Translation _french = new() { Locale = "fr" };

    public ShopTranslations()
    {
        _french.AddMessage("{1} keeps {0} coins", "{0} pièces chez {1}");
        _french.AddMessage("COINS_LABEL", "Pièces : {0}");
        _french.AddMessage("Close at {0}", "Près de {0}");
        _french.AddMessage("Close at {0}", "Ferme à {0}", "shop");
        _french.AddMessage("{0} coins in the shop", "{0} pièces en boutique");
        _french.AddMessage("{0:N1} kg", "{0:N1} kilos");
        _french.AddPluralMessage("{0} coin", ["{0} pièce", "{0} pièces"]);
        TranslationServer.AddTranslation(_french);
        GodotLanguage.Set("fr");
    }

    public void Dispose()
    {
        TranslationServer.RemoveTranslation(_french);
        GodotLanguage.Set(_locale, _culture);
    }
}
