using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotLocalization;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>When docs/bindings.md says that an edit is written.</summary>
public static class EditContracts
{
    public static async Task Delay_WritesOnceAfterThePause(Control stage)
    {
        var (model, search) = await Search(stage, "Delay");
        Type(search, "S");
        Type(search, "Sw");
        Equal(("Mira", 0), (model.Name, model.Writes), "Model while the player types");

        await Wait(stage, .3);
        Equal(("Sw", 1), (model.Name, model.Writes), "Model after the pause");
        Equal("Sw", search.Text, "Text box after the pause");
    }

    public static async Task Delay_Enter_WritesAtOnce(Control stage)
    {
        var (model, search) = await Search(stage, "Delay");
        Type(search, "Sword");
        search.EmitSignal(LineEdit.SignalName.TextSubmitted, search.Text);
        Equal(("Sword", 1), (model.Name, model.Writes), "Model after Enter");

        await Wait(stage, .3);
        Equal(1, model.Writes, "Writes after the pause");
    }

    public static async Task Delay_LeavingTheControl_WritesAtOnce(Control stage)
    {
        var (model, search) = await Search(stage, "Delay");
        Type(search, "Sword");
        search.GetParent().GetNode<Button>("Other").GrabFocus();
        Equal(("Sword", 1), (model.Name, model.Writes), "Model after leaving");
    }

    public static async Task Delay_Slider_WritesTheLastValue(Control stage)
    {
        var model = new Shop();
        var slider = Open(stage, "Delay", model).GetNode<HSlider>("Slots");
        slider.Value = 20;
        slider.Value = 40;
        Equal(0, model.SlotWrites, "Writes while the player drags");

        await Wait(stage, .3);
        Equal((40, 1), (model.Slots, model.SlotWrites), "Model after the pause");
    }

    public static async Task Delay_Cancel_DropsTheEdit(Control stage)
    {
        var (model, search) = await Search(stage, "Delay");
        Type(search, "Sword");
        await Cancel(stage);
        Equal("Mira", search.Text, "Text box after the cancel key");

        await Wait(stage, .3);
        Equal(0, model.Writes, "Writes after the cancel key");
    }

    public static async Task FocusExited_WritesOnlyWhenThePlayerLeaves(Control stage)
    {
        var (model, search) = await Search(stage, "FocusExited");
        Type(search, "Sw");
        Type(search, "Sword");
        Equal(("Mira", 0), (model.Name, model.Writes), "Model while the player types");

        search.GetParent().GetNode<Button>("Other").GrabFocus();
        Equal(("Sword", 1), (model.Name, model.Writes), "Model after leaving");
    }

    public static async Task FocusExited_Cancel_DropsTheEdit(Control stage)
    {
        var (model, search) = await Search(stage, "FocusExited");
        Type(search, "Sword");
        await Cancel(stage);
        Equal("Mira", search.Text, "Text box after the cancel key");

        search.GetParent().GetNode<Button>("Other").GrabFocus();
        Equal("Mira", model.Name, "Model after leaving");
    }

    public static async Task Cancel_ThatDropsAnEdit_DoesNothingElse(Control stage)
    {
        var (_, search) = await Search(stage, "Delay");
        var dialog = new CancelListener();
        stage.AddChild(dialog);
        Type(search, "Sword");
        await Cancel(stage);
        Equal("Mira", search.Text, "Text box after the cancel key");
        Equal(0, dialog.Cancels, "Cancel keys that a dialog received");
    }

    public static async Task Delay_ModelChanges_DropsTheEdit(Control stage)
    {
        var (model, search) = await Search(stage, "Delay");
        Type(search, "Sword");
        model.Name = "Bea";
        Equal("Bea", search.Text, "Text box after the change");

        await Wait(stage, .3);
        Equal("Bea", model.Name, "Model after the pause");
    }

    public static async Task Delay_ModelAnnouncesTheSameValue_KeepsTheEdit(Control stage)
    {
        var (model, search) = await Search(stage, "Delay");
        Type(search, "Sword");
        model.Announce("");
        Equal("Sword", search.Text, "Text box after a change of another property");

        await Wait(stage, .3);
        Equal("Sword", model.Name, "Model after the pause");
    }

    public static async Task Delay_SceneLeaves_WritesTheEdit(Control stage)
    {
        var (model, search) = await Search(stage, "Delay");
        Type(search, "Sword");
        search.GetParent().Free();
        Equal("Sword", model.Name, "Model after the scene left");
    }

    public static async Task PendingEdit_ObjectReplaced_LeavesTheNewObject(Control stage)
    {
        foreach (var name in new[] { "Delayed", "Left" })
        {
            foreach (var onWorker in new[] { false, true })
            {
                var first = new Guild { Name = "Traders" };
                var second = new Guild { Name = "Traders" };
                var model = new Shop { Guild = first };
                var view = Open(stage, "ReplacedEdit", model);
                var edit = view.GetNode<LineEdit>(name);
                edit.GrabFocus();
                edit.Edit();
                await Frame(stage);
                Type(edit, "Smugglers");
                if (onWorker)
                {
                    // The notification still waits for the main thread when the player leaves.
                    Task.Run(() => model.Guild = second).Wait();
                }
                else
                {
                    model.Guild = second;
                }
                view.GetNode<Button>("Other").GrabFocus();
                await Wait(stage, .3);
                Equal(("Traders", "Traders", "Traders"), (first.Name, second.Name, edit.Text), $"Guilds and text box of {name}, worker {onWorker}");
                view.Free();
            }
        }
    }

    public static async Task SpinBox_CancelBeforeEnter_DropsTheTypedText(Control stage)
    {
        foreach (var scene in new[] { "SpinBoxFocusExited", "SpinBoxDelay" })
        {
            var (model, box) = await TypeNumber(stage, scene, true);
            Equal("7", box.GetLineEdit().Text, "Typed text");
            await Press(stage, Key.Escape);
            box.GetParent().GetNode<Button>("Other").GrabFocus();
            await Frame(stage);
            Equal((0.0, "0", 0), (box.Value, box.GetLineEdit().Text, model.SlotWrites), $"Box, text and writes of {scene}");
            box.GetParent().Free();
        }
    }

    public static async Task SpinBox_FocusExited_WritesWhenThePlayerLeaves(Control stage)
    {
        var (model, box) = await TypeNumber(stage, "SpinBoxFocusExited");
        box.GetLineEdit().EmitSignal(LineEdit.SignalName.TextSubmitted, "7");
        await Frame(stage);
        Equal((7.0, 0), (box.Value, model.Slots), "Box and model after Enter");

        box.GetParent().GetNode<Button>("Other").GrabFocus();
        await Frame(stage);
        Equal((7, 1), (model.Slots, model.SlotWrites), "Model after leaving");
    }

    public static async Task SpinBox_FocusExited_WritesTheTypedTextWithoutEnter(Control stage)
    {
        var (model, box) = await TypeNumber(stage, "SpinBoxFocusExited");
        box.GetParent().GetNode<Button>("Other").GrabFocus();
        await Frame(stage);
        Equal((7.0, 7), (box.Value, model.Slots), "Box and model after leaving");
    }

    public static async Task SpinBox_FocusExited_WritesTheValueOfTheArrows(Control stage)
    {
        var model = new Shop();
        var box = Open(stage, "SpinBoxFocusExited", model).GetNode<SpinBox>("Slots");
        await Frame(stage);
        var arrow = box.GetGlobalTransformWithCanvas() * new Vector2(box.Size.X - 4, 4);
        stage.GetViewport().PushInput(new InputEventMouseMotion { Position = arrow, GlobalPosition = arrow }, true);
        foreach (var pressed in new[] { true, false })
        {
            stage.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = arrow, GlobalPosition = arrow }, true);
        }
        Equal((1.0, 0), (box.Value, model.Slots), "Box and model after the arrow");

        box.GetParent().GetNode<Button>("Other").GrabFocus();
        await Frame(stage);
        Equal(1, model.Slots, "Model after leaving");
    }

    public static async Task SpinBox_FocusExited_Cancel_DropsTheEdit(Control stage)
    {
        var (model, box) = await TypeNumber(stage, "SpinBoxFocusExited");
        box.GetLineEdit().EmitSignal(LineEdit.SignalName.TextSubmitted, "7");
        await Frame(stage);
        Equal(7.0, box.Value, "Box before the cancel key");
        await Cancel(stage);
        box.GetParent().GetNode<Button>("Other").GrabFocus();
        await Frame(stage);
        Equal((0.0, 0), (box.Value, model.Slots), "Box and model after the cancel key");
    }

    public static async Task SpinBox_Delay_LeavingOrEnter_WritesAtOnce(Control stage)
    {
        var (model, box) = await TypeNumber(stage, "SpinBoxDelay");
        box.GetLineEdit().EmitSignal(LineEdit.SignalName.TextSubmitted, "7");
        await Frame(stage);
        Equal(7, model.Slots, "Model after Enter");

        box.GetLineEdit().Text = "9";
        box.GetParent().GetNode<Button>("Other").GrabFocus();
        await Frame(stage);
        Equal(9, model.Slots, "Model after leaving");
    }

    private static async Task<(Shop Model, SpinBox Box)> TypeNumber(Control stage, string scene, bool withKeys = false)
    {
        var model = new Shop();
        var box = Open(stage, scene, model).GetNode<SpinBox>("Slots");
        box.GetLineEdit().GrabFocus();
        box.GetLineEdit().Edit();
        await Frame(stage);
        if (withKeys)
        {
            box.GetLineEdit().SelectAll();
            await Press(stage, Key.Key7);
        }
        else
        {
            box.GetLineEdit().Text = "7";
        }
        return (model, box);
    }

    private static async Task<(Shop Model, LineEdit Search)> Search(Control stage, string scene)
    {
        var model = new Shop();
        var search = Open(stage, scene, model).GetNode<LineEdit>("Search");
        search.GrabFocus();
        search.Edit();
        await Frame(stage);
        return (model, search);
    }

    // Presses a key as the keyboard does, which also updates what Input tells.
    private static async Task Press(Control stage, Key key)
    {
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Unicode = pressed && key < Key.Special ? (long)key : 0, Pressed = pressed });
            Input.FlushBufferedEvents();
        }
        await Frame(stage);
    }

    private static async Task Cancel(Control stage)
    {
        stage.GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true });
        await Frame(stage);
    }
}
