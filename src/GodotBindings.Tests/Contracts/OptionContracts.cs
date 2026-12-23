using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The modes and targets of docs/bindings.md.</summary>
public static class OptionContracts
{
    public static Task Mode_ChoosesTheDirection(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "Modes", model);
        var (report, show) = (view.GetNode<HSlider>("Report"), view.GetNode<HSlider>("Show"));
        Equal((7, 7.0), (model.Slots, report.Value), "Value that the scene gives to the model");

        model.Coins = 5;
        model.Slots = 9;
        Shows(view, "Once", "3");
        Equal((7.0, 5.0), (report.Value, show.Value), "Sliders after a change of the model");
        report.Value = 12;
        show.Value = 20;
        Equal((12, 5), (model.Slots, model.Coins), "Model after the player moved both sliders");
        return Task.CompletedTask;
    }

    public static Task Target_WrongPath_WarnsOnceAndKeepsTheOthers(Control stage)
    {
        var warnings = new EngineErrors();
        OS.AddLogger(warnings);
        var view = Open(stage, "TargetTypo", new Shop());
        Open(stage, "TargetTypo", new Shop());
        OS.RemoveLogger(warnings);
        Shows(view, "Tint", "Mira");
        Equal(1, warnings.Warnings.Count(x => x.Contains("outline_sise", StringComparison.Ordinal)), "Warnings that name the target");
        return Task.CompletedTask;
    }
}
