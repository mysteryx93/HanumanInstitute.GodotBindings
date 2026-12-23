using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;

namespace HanumanInstitute.GodotBindings.Tests;

public static class BindingLifetimeChecks
{
    private class Gate : System.Windows.Input.ICommand
    {
        public bool CanRun { get; set; }
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => CanRun;
        public void Execute(object? parameter) { }
        public void Raise() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    public static async Task RunAsync(Control parent)
    {
        var choice = new Choice();
        var composed = (MixedView)TestScene.Open(parent, GeneratedScenes.Fixtures.MixedCaption, choice);
        var fire = composed.GetNode<Button>("Fire");
        choice.Present(1);
        fire.EmitSignal(BaseButton.SignalName.Pressed);
        Check(choice.Edits == 1 && fire.Text == choice.Name && composed.Events == 1, "Scene bindings and script subscriptions failed to compose.");
        composed.QueueFree();

        // The build finds two declarations in one scene. Code can still add one that overlaps.
        var overlapping = new SceneBinding<Choice>(GeneratedScenes.Fixtures.Mixed.Path, (scene, scope, model) =>
        {
            scope.Claim(scene.GetNode("Fire"), "signal Pressed");
            scope.Claim(scene.GetNode("Fire"), "signal Pressed");
        });
        var mixed = overlapping.CreateScene();
        parent.AddChild(mixed);
        try
        {
            overlapping.Bind(mixed, choice);
            throw new Exception("Overlapping command declarations were accepted.");
        }
        catch (InvalidOperationException error) when (error.Message.Contains("Pressed"))
        {
        }
        mixed.QueueFree();

        var scrolling = new ScrollContainer
        {
            Size = new Vector2(250, 200)
        };
        parent.AddChild(scrolling);
        var items = new ObservableCollection<Choice>
        {
            new(),
            new()
        };
        using (var scope = BindingScope.ForEmbedded(scrolling))
        {
            scope.BindItems<Choice, Choice>(
                scrolling,
                "res://Fixtures/ChoiceRow.tscn",
                _ => items,
                null,
                40,
                0,
                null,
                (_, item) =>
                {
                    if (item.Name == "fail")
                    {
                        throw new FormatException();
                    }
                });
            var rows = scrolling.GetChildren().OfType<Control>().Single(x => x.GetType() == typeof(Control));
            var retained = rows.GetChild(1);
            using var expected = EngineErrors.Expect("FormatException");
            // The view reports its own failure, which the code that changes the list must not receive.
            items[0] = new Choice
            {
                Name = "fail"
            };
            Check(rows.GetChildCount() == 2 && rows.GetChild(1) == retained, "A failed row did not keep its place.");
            items[0] = new();
            Check(rows.GetChildCount() == 2 && rows.GetChild(1) == retained, "Failed refresh duplicated or discarded retained rows.");
        }
        scrolling.QueueFree();

        // The bound view keeps its session while one of its containers is moved out and back.
        var listView = new Control();
        var list = new VBoxContainer();
        listView.AddChild(list);
        parent.AddChild(listView);
        using (var scope = BindingScope.ForEmbedded(listView))
        {
            scope.BindItems<Choice, Choice>(list, "res://Fixtures/ChoiceRow.tscn", _ => items, null, 0, 0, null, (_, _) => { });
            listView.RemoveChild(list);
            listView.AddChild(list);
            items.Add(new());
            Check(list.GetChildCount() == items.Count, "Reattaching a list container discarded its rows.");
        }
        listView.QueueFree();

        // A child bound to a context keeps following it after the game removes it and adds it back.
        var contextView = GeneratedScenes.Fixtures.ChoiceDialog.CreateScene();
        parent.AddChild(contextView);
        var owner = new Choice { Detail = new() { Name = "First" } };
        GeneratedScenes.Fixtures.ChoiceDialog.Bind(contextView, owner);
        var detail = contextView.GetNode<Button>("Detail");
        contextView.RemoveChild(detail);
        contextView.AddChild(detail);
        await parent.ToSignal(parent.GetTree(), SceneTree.SignalName.ProcessFrame);
        owner.Detail.Name = "Second";
        owner.Detail.Notify(nameof(Choice.Name));
        Check(detail.Text == "Second", "A context child stopped following its model after it returned to the tree.");
        contextView.QueueFree();

        // A button follows the availability of its command, and stays enabled without a command.
        var commands = new Control();
        var unbound = new Button();
        var gated = new Button();
        commands.AddChild(unbound);
        commands.AddChild(gated);
        parent.AddChild(commands);
        var gate = new Gate();
        using (var scope = BindingScope.ForEmbedded(commands))
        {
            scope.Command(unbound, _ => null);
            scope.Command(gated, _ => gate);
            Check(!unbound.Disabled && gated.Disabled, "A button without a command was disabled, or one whose command can't run was enabled.");
            gate.CanRun = true;
            gate.Raise();
            Check(!gated.Disabled, "A button did not follow its command's availability.");
        }
        commands.QueueFree();

        var late = new Label();
        parent.AddChild(late);
        var ended = BindingScope.ForEmbedded(late);
        ended.Dispose();
        ended.Claim(late, "property Text");
        ended.BindProperty(late, BindingMode.OneWay, _ => "late", x => (late.Text = x) != null, null, null, true);
        using (var next = BindingScope.ForEmbedded(late))
        {
            next.Claim(late, "property Text");
        }
        Check(late.Text.Length == 0, "An ended binding session displayed a late binding.");
        late.QueueFree();

        GD.Print("PASS composed scene and script bindings, overlapping declarations, virtual row recovery, container reattachment and late bindings");
    }

    private static void Check(bool valid, string message)
    {
        if (!valid)
        {
            throw new Exception(message);
        }
    }
}
