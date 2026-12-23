using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises generated bindings against live controls in a headless scene tree.</summary>
public partial class TestRunner : Control
{
    public override async void _Ready()
    {
        var suite = new EngineErrors();
        OS.AddLogger(suite);
        try
        {
            await Frame();
            CheckSceneBindings();
            await BindingLifetimeChecks.RunAsync(this);
            var errors = new EngineErrors();
            OS.AddLogger(errors);
            await BindingContractChecks.RunAsync(this, errors);
            OS.RemoveLogger(errors);
            await BindingSafetyChecks.RunAsync(this);
            ValueConversionChecks.Run(this);
            OptionChecks.Run(this);
            await LocalizationChecks.RunAsync(this);
            await ItemSceneChecks.RunAsync(this);
            WorldChecks.Run(this);
            AllocationChecks.Run(this);
            await InstanceChecks.RunAsync(this);
            CheckEventPath();
            var view = (ChoiceView)GeneratedScenes.Fixtures.ChoiceView.CreateScene();
            var model = new Choice();
            GeneratedScenes.Fixtures.ChoiceView.Bind(view, model);
            AddChild(view);
            Require(view.EditedText == "Initial", "The custom editor was not initialized.");
            view.EditedText = "Draft";
            Require(model.Name == "Initial", "The custom editor wrote before its commit signal.");
            view.EmitSignal(ChoiceView.SignalName.Committed);
            Require(model.Name == "Draft", "The custom editor did not write on commit.");
            CheckRange(150);
            model.Maximum = 50;
            model.Notify(nameof(Choice.Maximum));
            CheckRange(50);
            Require(model.Amount == 150, "Narrowing the range wrote to the model.");
            model.Maximum = 300;
            model.Notify(nameof(Choice.Maximum));
            CheckRange(150);
            model.Minimum = 190;
            model.Notify(nameof(Choice.Minimum));
            CheckRange(190);
            model.Amount = 45;
            model.Notify(nameof(Choice.Amount));
            model.Minimum = 20;
            model.Notify(nameof(Choice.Minimum));
            CheckRange(45);
            view.ValueFirst.Value = 65;
            Require(model.Amount == 65, "The user's edit did not reach the model.");
            model.Notify(nameof(Choice.Amount));
            CheckRange(65);

            Task.Run(() =>
            {
                model.Present(1);
                model.Present(2);
            }).GetAwaiter().GetResult();
            // Continues in the queue of the main thread, after the events. A process frame can come before that queue runs.
            await Task.Yield();
            Require(
                view.Events.SequenceEqual(
                    new[]
                    {
                        1, 2
                    }),
                "A worker event was lost or reordered.");
            Task.Run(() => model.Present(3)).GetAwaiter().GetResult();
            var next = new Choice();
            GeneratedScenes.Fixtures.ChoiceView.Bind(view, next);
            model.Present(4);
            next.Present(5);
            await Frame();
            Require(
                view.DeliveredCount == 3 && view.Events.SequenceEqual(
                    new[]
                    {
                        1, 2, 5
                    }),
                "A replaced model reached the view.");
            Task.Run(() => next.Present(6)).GetAwaiter().GetResult();
            RemoveChild(view);
            next.Present(7);
            view.ValueFirst.Value = 12;
            await Frame();
            Require(next.Amount == 150 && view.Events.Count == 3, "A detached binding remained active.");
            view.Free();
            GD.Print("PASS range initialization, changing limits, user edits, ordered events, replacement and teardown");
            Require(suite.Unexpected.Count == 0, "Godot reported errors that no check causes on purpose:\n" + string.Join("\n", suite.Unexpected.Distinct()));
            GD.Print("CHECKS PASSED");
            Finish(await Contracts.ContractRunner.RunAsync(this));

            void CheckEventPath()
            {
                var first = new Choice();
                var second = new Choice();
                var owner = new Choice { Detail = first };
                var detailView = new ChoiceView();
                detailView.BindModel(owner);
                AddChild(detailView);
                first.Present(10);
                owner.Detail = second;
                owner.Notify(nameof(Choice.Detail));
                first.Present(11);
                second.Present(12);
                owner.Detail = null;
                owner.Notify(nameof(Choice.Detail));
                second.Present(13);
                owner.Detail = second;
                owner.Notify(nameof(Choice.Detail));
                second.Present(14);
                RemoveChild(detailView);
                second.Present(15);
                Require(detailView.DetailEvents.SequenceEqual(new[] { 10, 12, 14 }), "The event path did not follow its owner: " + string.Join(",", detailView.DetailEvents));
                Require(detailView.Events.Count == 0, "A detail event reached the root subscription.");
                detailView.Free();
                GD.Print("PASS event path follows replacement, clearing and restoration, and stops on removal");
            }

            void CheckRange(double expected) => Require(
                view.ValueFirst.Value == expected && view.LimitsFirst.Value == expected,
                $"Expected {expected}, received {view.ValueFirst.Value} and {view.LimitsFirst.Value}.");
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            await Contracts.ContractRunner.RunAsync(this);
            Finish(1);
        }

        void Finish(int failures)
        {
            GD.Print(failures == 0 ? "SUITE PASSED" : "SUITE FAILED");
            GetTree().Quit(failures == 0 ? 0 : 1);
        }
    }

    private void CheckSceneBindings()
    {
        var model = new Choice
        {
            Rows =
            [
                new()
                {
                    Name = "Ada"
                },
                new()
                {
                    Name = "Bea"
                }
            ]
        };
        // A host, such as a dialog manager, owns the binding of the scene it opens.
        var view = TestScene.Open(this, GeneratedScenes.Fixtures.ChoiceDialog, model);
        var rejected = false;
        try
        {
            GeneratedScenes.Fixtures.ChoiceDialog.Bind(view, new Choice());
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }
        Require(rejected, "A hosted scene accepted a replacement model.");

        var commandFirst = view.GetNode<SpinBox>("CommandFirst");
        var valueFirst = view.GetNode<SpinBox>("ValueFirst");
        model.Accepted = 6;
        Require(
            commandFirst.Value == 6 && valueFirst.Value == 6 && model.Edits == 0,
            "Displaying a model change executed an edit command.");
        commandFirst.Value = 1;
        Require(
            commandFirst.Value == 6 && model.Accepted == 6 && model.Edits == 1,
            "A rejected edit must restore the accepted value and dispatch one user command.");
        valueFirst.Value = 3.4;
        Require(
            commandFirst.Value == 3 && valueFirst.Value == 3 && model.Accepted == 3 && model.Edits == 2,
            "A normalized edit must update both controls and dispatch one user command.");

        var name = view.GetNode<LineEdit>("Name");
        name.Text = "Ada ";
        name.CaretColumn = 4;
        name.EmitSignal(LineEdit.SignalName.TextChanged, name.Text);
        Require(
            model.TrimmedName == "Ada" && name.Text == "Ada " && name.CaretColumn == 4,
            "Live text reconciliation interrupted the draft.");
        name.EmitSignal(LineEdit.SignalName.TextSubmitted, name.Text);
        Require(name.Text == "Ada", "Submission did not display the accepted name.");
        var rows = view.GetNode<HBoxContainer>("Rows");
        var first = rows.GetChild<Button>(0);
        var second = rows.GetChild<Button>(1);
        Require(first.ButtonPressed && !second.ButtonPressed, "The matching row must follow the parent's selection.");
        first.SetPressedNoSignal(false);
        first.EmitSignal(BaseButton.SignalName.Pressed);
        Require(first.ButtonPressed, "A command that keeps the current selection must restore its row's pressed state.");
        model.Rows[0].Name = "Other";
        model.Rows[0].Notify(nameof(Choice.Name));
        Require(!first.ButtonPressed && first.Text == "Other", "A changed row key must update its label and selection.");
        model.TrimmedName = "Bea";
        Require(second.ButtonPressed, "An external selection must update the matching row.");
        var choices = view.GetNode<HBoxContainer>("Choices");
        choices.GetChild<Button>(0).EmitSignal(BaseButton.SignalName.Pressed);
        Require(
            model.TrimmedName == "Other" && choices.GetChild<Button>(0).ButtonPressed && first.ButtonPressed,
            "Writable selection did not update the parent and its other bound list.");

        var detail = view.GetNode<Button>("Detail");
        model.Detail = model.Rows[0];
        model.Notify(nameof(Choice.Detail));
        Require(detail.Text == "Other", "An instanced scene did not receive its context.");
        model.Detail = model.Rows[1];
        model.Notify(nameof(Choice.Detail));
        model.Rows[0].Name = "Stale";
        model.Rows[0].Notify(nameof(Choice.Name));
        Require(detail.Text == "Bea", "Replacing a nested context kept the previous subscription.");
        model.Detail = null;
        model.Notify(nameof(Choice.Detail));
        model.Rows[1].Name = "Detached";
        model.Rows[1].Notify(nameof(Choice.Name));
        Require(detail.Text == "Bea", "A cleared context still observed its former model.");
        view.QueueFree();
        GD.Print("PASS authored rows, parent selection, repeated selection and row-key changes");
        GD.Print("PASS hosted model identity, signal origin, rejected and normalized edits, text draft and submit");
    }

    private SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
