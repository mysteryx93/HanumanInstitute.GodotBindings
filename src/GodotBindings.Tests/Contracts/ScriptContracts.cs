using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotLocalization;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The members of a GDScript script that docs/gdscript.md binds.</summary>
public static class ScriptContracts
{
    public static Task Variables_ShowTheModel(Control stage)
    {
        var model = new Shop();
        var gauge = Open(stage, "ScriptVariables", model).GetNode<ProgressBar>("Health");
        Equal((3.0, .5, "3 coins"), (gauge.Value, gauge.Get("glow").AsDouble(), gauge.Get("caption").AsString()), "Gauge");
        model.Health = .75f;
        Equal(.75, gauge.Get("glow").AsDouble(), "Variable after a change");
        return Task.CompletedTask;
    }

    public static Task Variable_WithSignal_WritesEdits(Control stage)
    {
        var model = new Shop();
        var gauge = Open(stage, "ScriptEdit", model).GetNode("Health");
        Equal(3, gauge.Get("rating").AsInt32(), "Variable");
        gauge.Set("rating", 9);
        model.Announce(nameof(Shop.Coins));
        Equal(3, gauge.Get("rating").AsInt32(), "Variable that the script changed without its signal");
        gauge.Call("rate", 5);
        Equal(5, model.Coins, "Model after an edit");
        return Task.CompletedTask;
    }

    public static Task Signals_RunCommandsWithTheirArgument(Control stage)
    {
        var model = new Shop();
        var gauge = Open(stage, "ScriptSignals", model).GetNode("Health");
        gauge.EmitSignal("emptied");
        gauge.Call("rate", 4);
        Equal((1, 4), (model.Defeats, model.Stars), "Defeats and stars");
        return Task.CompletedTask;
    }

    public static Task UnknownName_WarnsOnceAndKeepsTheOthers(Control stage)
    {
        var warnings = new EngineErrors();
        OS.AddLogger(warnings);
        var gauge = Open(stage, "ScriptTypo", new Shop()).GetNode<ProgressBar>("Health");
        Open(stage, "ScriptTypo", new Shop());
        OS.RemoveLogger(warnings);
        Equal(3.0, gauge.Value, "Another binding of the node");
        Equal(1, warnings.Warnings.Count(x => x.Contains("glwo", StringComparison.Ordinal)), "Warnings that name the variable");
        return Task.CompletedTask;
    }

    public static Task UnknownSignal_WarnsOnce(Control stage)
    {
        var warnings = new EngineErrors();
        OS.AddLogger(warnings);
        var gauge = Open(stage, "ScriptSignalTypo", new Shop()).GetNode<ProgressBar>("Health");
        Open(stage, "ScriptSignalTypo", new Shop());
        OS.RemoveLogger(warnings);
        Equal(3.0, gauge.Value, "Another binding of the node");
        Equal(1, warnings.Warnings.Count(x => x.Contains("rating_chagned", StringComparison.Ordinal)), "Warnings that name the signal");
        return Task.CompletedTask;
    }
}
