using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotLocalization;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The paths of docs/bindings.md that read another node.</summary>
public static class PathContracts
{
    public static Task NodePath_FollowsWhatThePlayerEdits(Control stage)
    {
        var view = Open(stage, "NodePath", new Shop());
        var stats = view.GetNode<Control>("Stats");
        var summary = view.GetNode<Label>("Summary");
        Equal((false, true), (stats.Visible, summary.Visible), "Panels before the player checks the box");

        view.GetNode<CheckBox>("Details").ButtonPressed = true;
        Equal((true, false), (stats.Visible, summary.Visible), "Panels after the player checks the box");
        view.GetNode<HSlider>("Slider").Value = 7;
        Shows(view, "Summary", "Mira 7");
        return Task.CompletedTask;
    }
}
