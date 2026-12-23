using System;
using System.Globalization;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises bindings between different value types on live controls of an inherited scene.</summary>
public static class ValueConversionChecks
{
    public static void Run(Control parent)
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        var view = GeneratedScenes.Fixtures.StatsPanel.CreateScene();
        try
        {
            parent.AddChild(view);
            var model = new Stats();
            GeneratedScenes.Fixtures.StatsPanel.Bind(view, model);

            Check(Text("Level") == "Level 3,0", "A derived scene did not replace the inherited binding with its own format: " + Text("Level"));
            Check(Text("Difficulty") == "Normal", "An enum was not displayed by name.");
            Check(Text("Rival") == "", "A missing owner displayed a default number: " + Text("Rival"));
            model.Rival = new() { Level = 0 };
            model.Notify(nameof(Stats.Rival));
            Check(Text("Rival") == "Rival: 0", "An inherited binding did not follow its path: " + Text("Rival"));

            var help = view.GetNode<Control>("Help");
            var sound = view.GetNode<CheckButton>("Sound");
            Check(!help.Visible && !sound.ButtonPressed, "A negated flag displayed its own value.");
            sound.ButtonPressed = true;
            model.Notify(nameof(Stats.Muted));
            Check(!model.Muted && help.Visible, "Editing a negated flag did not write its opposite.");

            view.GetNode<SpinBox>("LevelEdit").Value = 6.6;
            Check(model.Level == 7 && view.GetNode<SpinBox>("LevelEdit").Value == 7, "A fractional edit did not round to the whole number shown.");
            view.GetNode<SpinBox>("SpeedEdit").Value = 2.3;
            Check(model.Speed == 2.3f, "An edit did not reach a float property.");

            var choices = view.GetNode<OptionButton>("Choices");
            Check(choices.Selected == 1, "An enum did not select its option.");
            choices.Select(2);
            choices.EmitSignal(OptionButton.SignalName.ItemSelected, 2);
            Check(model.Difficulty == Difficulty.Hard, "A selected option did not write its enum value.");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            view.QueueFree();
        }
        GD.Print("PASS numbers, enums, formats, negated flags and fallbacks in an inherited scene");

        string Text(string node) => view.GetNode<Label>(node).Text;
    }

    private static void Check(bool valid, string message)
    {
        if (!valid)
        {
            throw new Exception(message);
        }
    }
}
