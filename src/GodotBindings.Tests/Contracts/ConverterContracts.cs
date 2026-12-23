using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotLocalization;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The converters of docs/converters.md.</summary>
public static class ConverterContracts
{
    public static Task Parameter_ReachesTheConstructor(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "ConverterParameter", model);
        Shows(view, "Upper", "III");
        Shows(view, "Lower", "iii");
        Equal(false, view.GetNode<Label>("Hard").Visible, "Label of another difficulty");
        model.Difficulty = Difficulty.Hard;
        Equal(true, view.GetNode<Label>("Hard").Visible, "Label of the difficulty");
        return Task.CompletedTask;
    }

    public static Task Converter_BelongsToOneBinding(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "ConverterState", model);
        model.Coins = 4;
        Shows(view, "First", "4:2");
        Shows(view, "Second", "4:2");
        return Task.CompletedTask;
    }

    public static Task TwoWay_ConvertsEditsAndRefusesSome(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "ConverterEdit", model);
        var health = view.GetNode<HSlider>("Health");
        Equal(50.0, health.Value, "Slider");
        health.Value = 25;
        Equal(.25f, model.Health, "Model after an edit");
        Equal(new Color(.75f, .25f, 0), view.GetNode<ColorRect>("Tint").Modulate, "Color");
        health.Value = 95;
        Equal((.25f, 25.0), (model.Health, health.Value), "ViewModel and slider after a refused edit");
        return Task.CompletedTask;
    }

    public static Task Format_PlacesWhatTheConverterReturns(Control stage)
    {
        var view = Open(stage, "ConverterFormat", new Shop { Slots = 4 });
        Shows(view, "Since", "令和8年12月22日");
        Shows(view, "Ledger", "3 coins since 令和8");
        Equal(75.0, view.GetNode<ProgressBar>("Ratio").Value, "Two values in one");
        return Task.CompletedTask;
    }
}
