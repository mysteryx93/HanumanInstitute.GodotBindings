using System;
using System.Globalization;
using System.Threading.Tasks;
using Godot;
using static HanumanInstitute.GodotLocalization.Tests.TestRunner;

namespace HanumanInstitute.GodotLocalization.Tests;

/// <summary>Checks that changes of the language reach the texts and their listeners.</summary>
public static class LanguageChecks
{
    public static async Task RunAsync(Node parent)
    {
        var changes = 0;
        var text = new LocalizedText("COINS_LABEL");
        GodotLanguage.Changed += Count;
        await parent.ToSignal(parent.GetTree(), SceneTree.SignalName.ProcessFrame);
        changes = 0;
        CheckText("Pièces : 3", text.Format(3));

        TranslationServer.SetLocale("en");
        Check(changes == 1, $"Changing Godot's locale notified {changes} times.");
        CheckText("COINS_LABEL", text.Format(3));

        GodotLanguage.Set("fr_CA");
        Check(changes == 2 && CultureInfo.CurrentCulture.Name == "fr-CA", $"The language notified {changes} times, with the culture {CultureInfo.CurrentCulture}.");
        Check(await Task.Run(() => CultureInfo.DefaultThreadCurrentCulture?.Name) == "fr-CA", "The culture did not reach other threads.");
        CheckText("Pièces : 3", text.Format(3));

        // The same locale with another culture changes numbers and dates.
        GodotLanguage.Set("fr_CA", CultureInfo.InvariantCulture);
        Check(changes == 3 && Equals(CultureInfo.CurrentCulture, CultureInfo.InvariantCulture), "Changing only the culture did not notify.");

        foreach (var change in new Action[] { GodotLanguage.Refresh, () => GodotLanguage.Set("en") })
        {
            var refused = false;
            await Task.Run(() =>
            {
                try
                {
                    change();
                }
                catch (InvalidOperationException)
                {
                    refused = true;
                }
            });
            Check(refused && TranslationServer.GetLocale() == "fr_CA", "Another thread changed the language or refreshed the texts.");
        }

        GodotLanguage.Changed -= Count;
        GodotLanguage.Refresh();
        Check(changes == 3, "A removed listener was notified.");
        GD.Print("PASS language and culture set together, notifications and threads");

        void Count() => changes++;
    }
}
