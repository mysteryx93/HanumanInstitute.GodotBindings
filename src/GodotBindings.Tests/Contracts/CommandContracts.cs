using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The parameters and conditions of docs/commands.md.</summary>
public static class CommandContracts
{
    public static Task Parameter_ComesFromTheTextOrThePath(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "Commands", model);
        model.Ware = model.Wares[1];
        view.GetNode<Button>("Sell").EmitSignal(BaseButton.SignalName.Pressed);
        view.GetNode<Button>("Rate").EmitSignal(BaseButton.SignalName.Pressed);
        Equal((model.Wares[1], 5), (model.Sales.Single(), model.Stars), "Parameters that the commands received");

        model.Ware = new() { Name = "Relic" };
        Equal(true, view.GetNode<Button>("Sell").Disabled, "Button whose parameter the command refuses");
        return Task.CompletedTask;
    }

    public static Task ParameterPath_WithoutItsNumber_DisablesTheButton(Control stage)
    {
        var model = new Shop();
        var pay = Open(stage, "Commands", model).GetNode<Button>("Pay");
        Equal(true, pay.Disabled, "Button without a guild");
        pay.EmitSignal(BaseButton.SignalName.Pressed);
        Equal(0, model.Payments, "Payments without a fee");

        model.Guild = new() { Fee = 2 };
        pay.EmitSignal(BaseButton.SignalName.Pressed);
        Equal((false, 1, 1), (pay.Disabled, model.Payments, model.Coins), "Button, payments and coins with a fee");
        return Task.CompletedTask;
    }

    public static Task CanMethod_IsAskedAgainAfterItsProperty(Control stage)
    {
        var model = new Shop();
        var restock = Open(stage, "Commands", model).GetNode<Button>("Restock");
        Equal(false, restock.Disabled, "Button at first");
        restock.EmitSignal(BaseButton.SignalName.Pressed);
        Equal((13, true), (model.Coins, restock.Disabled), "Coins, and button after them");
        model.Coins = 0;
        Equal(false, restock.Disabled, "Button after a change");
        return Task.CompletedTask;
    }
}
