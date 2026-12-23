using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotLocalization;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>How the texts of a scene follow the language, in docs/localization.md.</summary>
public static class LanguageContracts
{
    public static async Task FormatText_TranslatesTheTextOfTheScene(Control stage)
    {
        using var _ = new ShopTranslations();
        var model = new Shop();
        var view = Open(stage, "FormatText", model);
        Shows(view, "Coins", "3 pièces chez Mira");
        Shows(view, "Key", "Pièces : 3");
        Shows(view, "Hours", "Ferme à 3");
        Shows(view, "Plural", "3 pièces");
        Shows(view, "Tooltip", "Shop");
        Equal("3 pièces en boutique", view.GetNode<Label>("Tooltip").TooltipText, "Tooltip");
        Shows(view, "Raw", "Mira keeps 3 coins");

        // The scene shows a translated text now, which must not become the format.
        view.Reparent(stage.GetParent());
        await Frame(stage);
        model.Coins = 4;
        Shows(view, "Coins", "4 pièces chez Mira");
        GodotLanguage.Set("en");
        Shows(view, "Coins", "Mira keeps 4 coins");
        view.Free();
    }

    public static Task Set_ChangesTranslationsAndNumbers(Control stage)
    {
        using var _ = new ShopTranslations();
        var view = Open(stage, "Language", new Shop());
        Shows(view, "Price", "0,5 kilos");
        Shows(view, "Fixed", "0.5 kilos");

        GodotLanguage.Set("en");
        Shows(view, "Price", "0.5 kg");
        GodotLanguage.Set("en", CultureInfo.GetCultureInfo("de-DE"));
        Shows(view, "Price", "0,5 kg");
        return Task.CompletedTask;
    }

    public static async Task Set_ReachesAnAsyncMethodThatStartedBefore(Control stage)
    {
        using var _ = new ShopTranslations();
        GodotLanguage.Set("en_US");
        var model = new Shop();
        var view = Open(stage, "Language", model);
        var changed = new TaskCompletionSource();
        var running = Continue();

        GodotLanguage.Set("fr_FR");
        changed.SetResult();
        await running;

        async Task Continue()
        {
            await changed.Task;
            await Frame(stage);
            model.Rent = 2.5;
            Equal("2,5 2,5 fr-FR", string.Join(" ", new[] { "Rent", "RentEdit", "Culture" }.Select(x => view.GetNode(x).Get("text").AsString())), "Number, text box and converter");
            Type(view.GetNode<LineEdit>("RentEdit"), "7,5");
            Equal(7.5, model.Rent, "Model after an edit");
        }
    }
}
