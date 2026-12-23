using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using static HanumanInstitute.GodotLocalization.Tests.TestRunner;

namespace HanumanInstitute.GodotLocalization.Tests;

/// <summary>The uses that docs/localization.md shows. The game starts each one in French.</summary>
public static class UsageContracts
{
    public static Task Text_WithoutValues_IsTranslated(Control stage)
    {
        CheckText("Fermer", new LocalizedText("Close").Format());
        CheckText("Près", new LocalizedText("Close", context: "distance").Format());
        CheckText("Avide {0} {1}", new LocalizedText("Greedy {0}").Format());
        return Task.CompletedTask;
    }

    public static Task Text_WithPlural_TakesCountFromFirstValue(Control stage)
    {
        var coins = new LocalizedText("{0} coin of {1}", plural: "{0} coins of {1}");
        CheckText("1 pièce de Mira", coins.Format((1, "Mira")));
        CheckText("5 pièces de Mira", coins.Format((5, "Mira")));
        CheckText("2 barres", new LocalizedText("{0} bar", plural: "{0} bars", context: "metal").Format(2));
        CheckText("2 bars", new LocalizedText("{0} bar", plural: "{0} bars").Format(2));
        return Task.CompletedTask;
    }

    public static Task Text_OfNode_UsesDomainOfNearestParent(Control stage)
    {
        var shop = new Translation { Locale = "fr" };
        shop.AddMessage("Close", "Clore");
        TranslationServer.GetOrAddDomain("shop").AddTranslation(shop);
        var label = new Label();
        stage.AddChild(label);
        var text = new LocalizedText("Close", label);
        CheckText("Fermer", text.Format(0));

        stage.SetTranslationDomain("shop");
        CheckText("Clore", text.Format(0));
        label.SetTranslationDomain("");
        CheckText("Fermer", text.Format(0));
        TranslationServer.RemoveDomain("shop");
        return Task.CompletedTask;
    }

    public static Task Set_WithCulture_ChoosesTheCalendar(Control stage)
    {
        var date = new DateTime(2026, 12, 22);
        GodotLanguage.Set("ar", new CultureInfo("ar-SA") { DateTimeFormat = { Calendar = new UmAlQuraCalendar() } });
        CheckText(new UmAlQuraCalendar().GetYear(date).ToString(CultureInfo.InvariantCulture), new LocalizedText("{0:yyyy}").Format(date));
        return Task.CompletedTask;
    }

    public static Task Set_ByName_UsesCultureOfLocale(Control stage)
    {
        GodotLanguage.Set("fr_CA");
        Check(CultureInfo.CurrentCulture.Name == "fr-CA" && TranslationServer.GetLocale() == "fr_CA", $"Set chose {CultureInfo.CurrentCulture} and {TranslationServer.GetLocale()}.");
        GodotLanguage.Set("sr_Latn_RS");
        CheckText("sr-Latn-RS", CultureInfo.CurrentCulture.Name);
        CheckText("sr_Latn_RS", TranslationServer.GetLocale());
        return Task.CompletedTask;
    }

    public static Task Changed_OccursAfterLocaleAndCultureChange(Control stage)
    {
        var seen = "";
        GodotLanguage.Changed += Read;
        GodotLanguage.Set("de");
        GodotLanguage.Changed -= Read;
        CheckText("de de;", seen);
        return Task.CompletedTask;

        void Read() => seen += $"{TranslationServer.GetLocale()} {CultureInfo.CurrentCulture.Name};";
    }

    public static Task Localizer_RegisteredAsDocumented_Translates(Control stage)
    {
        using var services = new ServiceCollection().AddSingleton<IStringLocalizer, GodotStringLocalizer>().BuildServiceProvider();
        CheckText("Fermer", services.GetRequiredService<IStringLocalizer>()["Close"]);
        return Task.CompletedTask;
    }

    public static Task Localizer_OfType_ComesFromTheFactory(Control stage)
    {
        using var services = new ServiceCollection()
            .AddSingleton<IStringLocalizerFactory>(_ => new GodotStringLocalizerFactory())
            .AddSingleton(typeof(IStringLocalizer<>), typeof(StringLocalizer<>))
            .BuildServiceProvider();
        CheckText("Fermer", services.GetRequiredService<IStringLocalizer<EngineErrors>>()["Close"]);
        return Task.CompletedTask;
    }

    public static async Task Localizer_OnWorkers_TranslatesWhileTheLanguageChanges(Control stage)
    {
        var localizer = new GodotStringLocalizer();
        var running = true;
        var calls = 0;
        var workers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            while (Volatile.Read(ref running))
            {
                var close = localizer["Close"].Value;
                Check(close is "Fermer" or "Close", $"A worker read '{close}'.");
                var plural = localizer.Plural("{0} coin", "{0} coins", 2).Value;
                Check(plural is "2 pièces" or "2 coins", $"A worker read '{plural}'.");
                var mode = localizer["Mode: {0}", LocalizedTextChecks.Visibility.Hidden].Value;
                Check(mode.StartsWith("Mode", StringComparison.Ordinal), $"A worker read '{mode}'.");
                Check(localizer.GetAllStrings(true).All(x => x.Value.Length > 0), "A worker listed an empty translation.");
                Interlocked.Increment(ref calls);
            }
        })).ToArray();

        // The main thread translates too, with plurals, as a node script does.
        var coins = new LocalizedText("{0} coin", plural: "{0} coins");
        for (var i = 0; i < 300; i++)
        {
            GodotLanguage.Set(i % 2 == 0 ? "en" : "fr");
            CheckText(i % 2 == 0 ? "2 coins" : "2 pièces", coins.Format(2));
            await stage.ToSignal(stage.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        Volatile.Write(ref running, false);
        await Task.WhenAll(workers);
        Check(calls > 300, $"The workers translated only {calls} times.");
        CheckText("Fermer", await Task.Run(() => localizer["Close"].Value));
    }

    public static async Task Language_ChangedWhileATaskRuns_ReachesItsNumbers(Control stage)
    {
        GodotLanguage.Set("en_US");
        var localizer = new GodotStringLocalizer();
        var text = new LocalizedText("{0}");
        var changed = new TaskCompletionSource();
        var worker = Task.Run(async () =>
        {
            await changed.Task;
            return localizer["{0}", 1.5].Value;
        });
        var chosen = Task.Run(async () =>
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            await Task.Yield();
            return localizer["{0}", 1.5].Value;
        });
        CheckText("1.5", await chosen);
        // Async code of the main thread also keeps the culture it started with.
        var running = Continue();

        GodotLanguage.Set("fr_FR");
        CheckText("1,5", localizer["{0}", 1.5]);
        changed.SetResult();
        CheckText("1,5", await worker);
        CheckText("1,5", await running);

        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CheckText("1.5", localizer["{0}", 1.5]);

        async Task<string> Continue()
        {
            await changed.Task;
            await stage.ToSignal(stage.GetTree(), SceneTree.SignalName.ProcessFrame);
            return text.Format(1.5);
        }
    }

    public static Task Localizer_ContextAndPlural_PlaceOtherValues(Control stage)
    {
        var localizer = new GodotStringLocalizer();
        CheckText("Ferme à 8", localizer.InContext("Closes at {0}", "shop", 8));
        CheckText("3 pièces de Mira", localizer.Plural("{0} coin of {1}", "{0} coins of {1}", 3, "Mira"));
        return Task.CompletedTask;
    }
}
