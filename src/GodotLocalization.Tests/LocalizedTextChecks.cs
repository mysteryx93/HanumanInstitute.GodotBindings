using System.Globalization;
using Godot;
using static HanumanInstitute.GodotLocalization.Tests.TestRunner;

namespace HanumanInstitute.GodotLocalization.Tests;

/// <summary>Checks texts that are translated before their values are placed.</summary>
public static class LocalizedTextChecks
{
    public enum Visibility { Shown, Hidden }

    public static void Run(Node parent)
    {
        CheckText("1,5 pièces chez Mira", new LocalizedText("{0} keeps {1:N1} coins").Format(("Mira", 1.5)));
        CheckText("1.5 pièces chez Mira", new LocalizedText("{0} keeps {1:N1} coins", culture: CultureInfo.InvariantCulture).Format(("Mira", 1.5)));
        CheckText("Pièces : 3", new LocalizedText("COINS_LABEL").Format(3));
        CheckText("Près", new LocalizedText("Close", context: "distance").Format(0));

        // French writes zero in the singular, unlike English.
        var coins = new LocalizedText("{0} coin", plural: "{0} coins");
        CheckText("0 pièce", coins.Format(0));
        CheckText("2 pièces", coins.Format(2));
        CheckText("-2 pièces", coins.Format(-2));
        CheckText("3000000001 pièces", coins.Format(3_000_000_001));
        CheckText("II pièces", coins.Format("II", 2));

        // A value that has no count is zero, which French writes in the singular.
        CheckText("22/12/2026 00:00:00 pièce", coins.Format(new System.DateTime(2026, 12, 22)));
        CheckText("∞ pièce", coins.Format(double.PositiveInfinity));

        // The name of an enum value is translated, and a text is data.
        var mode = new LocalizedText("Mode: {0}");
        CheckText("Mode : Caché", mode.Format(Visibility.Hidden));
        CheckText("Mode : Hidden", mode.Format("Hidden"));
        CheckText("Mode: 1", new LocalizedText("Mode: {0:D}").Format(Visibility.Hidden));

        using var expected = EngineErrors.Expect("can't place its values");
        CheckText("Greedy 3", new LocalizedText("Greedy {0}").Format(3));
        CheckText("Malformed 3", new LocalizedText("Malformed {0}").Format(3));

        var label = new Label();
        parent.AddChild(label);
        var shown = new LocalizedText("COINS_LABEL", label);
        CheckText("Pièces : 3", shown.Format(3));
        label.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        CheckText("COINS_LABEL", shown.Format(3));
        label.Free();
        GD.Print("PASS translated texts with values, plurals, contexts, enum names, broken translations and nodes");
    }
}
