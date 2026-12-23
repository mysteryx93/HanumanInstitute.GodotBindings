using System.Linq;
using Godot;
using static HanumanInstitute.GodotLocalization.Tests.LocalizedTextChecks;
using static HanumanInstitute.GodotLocalization.Tests.TestRunner;

namespace HanumanInstitute.GodotLocalization.Tests;

/// <summary>Checks the texts of C# code, which follow the same rules as those of scenes.</summary>
public static class StringLocalizerChecks
{
    public static void Run()
    {
        var localizer = new GodotStringLocalizer();
        CheckText("1,5 pièces chez Mira", localizer["{0} keeps {1:N1} coins", "Mira", 1.5]);
        CheckText("Mode : Caché", localizer["Mode: {0}", Visibility.Hidden]);
        using (EngineErrors.Expect("can't place its values"))
        {
            CheckText("Greedy 3", localizer["Greedy {0}", 3]);
        }
        CheckText("Fermer", localizer["Close"]);
        CheckText("Près", localizer.InContext("Close", "distance"));
        CheckText("Close|distance", localizer["Close|distance"]);
        CheckText("Avide {0} {1}", localizer["Greedy {0}"]);

        Check(!localizer["Same"].ResourceNotFound, "A translation equal to its name was reported as missing.");
        Check(localizer["Absent"] is { ResourceNotFound: true, Value: "Absent" }, "A missing translation was not reported.");

        var coins = localizer.Plural("{0} coin", "{0} coins", 2);
        var gems = localizer.Plural("{0} gem", "{0} gems", 2);
        Check(coins is { Value: "2 pièces", ResourceNotFound: false }, "A plural form was not found: " + coins);
        Check(gems is { Value: "2 gems", ResourceNotFound: true }, "A missing plural form was not reported: " + gems);

        var all = localizer.GetAllStrings(true).Where(x => x.Name.StartsWith("Close")).ToArray();
        Check(all.Length == 1 && all[0].Value == "Fermer", "The list of translations must hold those that a name finds: " + string.Join(", ", all.Select(x => x.Value)));

        CheckText("Close", new GodotStringLocalizer("empty_domain")["Close"]);
        CheckText("Fermer", new GodotStringLocalizerFactory().Create(typeof(StringLocalizerChecks))["Close"]);
        GD.Print("PASS string localizer with values, contexts, plurals, missing texts, lists and domains");
    }
}
