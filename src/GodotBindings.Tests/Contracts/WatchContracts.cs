using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The running bindings that docs/editor.md lists in the debugger.</summary>
public static class WatchContracts
{
    public static Task Read_TellsTheValueAndStateOfEachBinding(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "Watched", model);
        var root = view.GetPath() + "/";
        Equal(new BindingState(root + "Coins", "data_bind", "Coins | Format={0} coins", "3 coins", "Active"), Row(root + "Coins", "data_bind"), "Text");
        Equal(new BindingState(root + "Guild", "data_bind", "Guild.Name | FallbackValue=No guild", "No guild", "No value"), Row(root + "Guild", "data_bind"), "Missing value");
        Equal(new BindingState(root + "Motto", "data_bind", "Motto", "", "Null"), Row(root + "Motto", "data_bind"), "Null");
        Equal("Active", Row(root + "Coins", "data_bind_visible")?.State, "State before a failure");

        using var expected = EngineErrors.Expect("The shop is too rich.");
        model.Coins = 200;
        model.Announce(nameof(Shop.IsBroken));
        Equal(true, Row(root + "Coins", "data_bind_visible")?.State.Contains("The shop is too rich.", StringComparison.Ordinal), "State that tells the failure");
        model.Coins = 4;
        model.Announce(nameof(Shop.IsBroken));
        Equal("Active", Row(root + "Coins", "data_bind_visible")?.State, "State after the failure is over");
        return Task.CompletedTask;
    }

    public static Task Read_TellsTheFailureOfAnItemUntilTheListChanges(Control stage)
    {
        var model = new Shop();
        using var expected = EngineErrors.Expect("No scene displays Object.");
        var path = Open(stage, "WatchedItems", model).GetPath() + "/Shelf";
        Equal(true, Row(path, "data_items")?.State.Contains("No scene displays Object.", StringComparison.Ordinal), "State after the first display");
        model.Announce(nameof(Shop.Shelf));
        Equal(true, Row(path, "data_items")?.State.Contains("No scene displays Object.", StringComparison.Ordinal), "State while the item still fails");
        model.Shelf.Clear();
        Equal("Active", Row(path, "data_items")?.State, "State without the item");
        model.Shelf.Add(new());
        Equal(true, Row(path, "data_items")?.State.Contains("No scene displays Object.", StringComparison.Ordinal), "State after a change that fails");
        return Task.CompletedTask;
    }

    public static async Task Read_TellsTheFailureOfAnInstanceUntilItIsDrawn(Control stage)
    {
        var model = new Shop();
        using var expected = EngineErrors.Expect("Shield is sold.");
        var path = Open(stage, "WatchedInstances", model).GetPath() + "/Wares";
        await Frame(stage);
        model.Announce(nameof(Shop.Wares));
        model.Wares[0].Hint = "Blunt";
        await Frame(stage);
        Equal("Shield is sold.", Row(path, "data_items")?.State, "State while an instance fails");
        model.Wares[1].IsSold = false;
        await Frame(stage);
        Equal("Active", Row(path, "data_items")?.State, "State once it is drawn");
    }

    public static Task Read_TellsTheFailureOfAnEditUntilTheNextOne(Control stage)
    {
        var model = new Shop();
        var slider = Open(stage, "WatchedEdit", model).GetNode<HSlider>("Rent");
        using var expected = EngineErrors.Expect("The rent is too high.");
        slider.Value = 80;
        Equal((10.0, true), (slider.Value, Row(slider.GetPath(), "data_bind")?.State.Contains("The rent is too high.", StringComparison.Ordinal)), "Slider and state after a refused edit");
        slider.Value = 20;
        Equal((20.0, "Active"), (model.Rent, Row(slider.GetPath(), "data_bind")?.State), "Model and state after an accepted edit");
        return Task.CompletedTask;
    }

    public static Task Read_LeavesOutScenesThatEnded(Control stage)
    {
        var view = Open(stage, "Watched", new Shop());
        var path = view.GetPath() + "/Coins";
        Equal(true, Row(path, "data_bind") != null, "The scene is listed");
        view.Free();
        Equal(null, Row(path, "data_bind"), "Binding of a scene that ended");
        return Task.CompletedTask;
    }

    private static BindingState? Row(string node, string name) => BindingWatch.Read().SingleOrDefault(x => x.Node == node && x.Name == name);
}
