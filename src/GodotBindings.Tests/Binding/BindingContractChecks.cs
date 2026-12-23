using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises what bindings guarantee when values are missing, code fails, and models or nodes go away.</summary>
public static class BindingContractChecks
{
    public static async Task RunAsync(Control parent, EngineErrors errors)
    {
        using var expected = EngineErrors.Expect("The level is negative.");
        using var expected2 = EngineErrors.Expect("The item cannot be drawn.");
        await CheckSceneAsync(parent);
        await CheckEventReplacementAsync(parent);
        await CheckSessionsAsync(parent);
        await CheckVirtualSelectionAsync(parent);
        CheckPluralCounts(parent, errors);
        CheckNodeTranslation();
        await CheckInstanceFailureAsync(parent);
        GD.Print("PASS missing values, refused edits, shared availability, reported failures, scenes by item type and parent paths");
        GD.Print("PASS queued events of a replaced owner, session replacement, unbound hook, freed controls and virtual selection");
        GD.Print("PASS plural counts of any size, translation contexts, domains and modes, and MultiMesh templates that fail");
    }

    private static async Task CheckSceneAsync(Control parent)
    {
        var view = GeneratedScenes.Fixtures.RosterPanel.CreateScene();
        parent.AddChild(view);
        var model = new Roster();
        GeneratedScenes.Fixtures.RosterPanel.Bind(view, model);
        var members = view.GetNode("Members");
        Check(string.Join(";", members.GetChildren().Cast<Label>().Select(x => x.Text)) == "Knight Ada of Guild;Mage Bea of Guild",
            "The items did not find their scenes by type, or their parent: " + string.Join(";", members.GetChildren().Cast<Label>().Select(x => x.Text)));

        var health = view.GetNode<ProgressBar>("Health");
        var leader = view.GetNode("Leader");
        Check(health.Value == 37 && leader.GetChildCount() == 0, $"A path without a value replaced the value of the scene: {health.Value}");
        model.Leader = model.Members[1];
        model.Notify(nameof(Roster.Leader));
        Check(health.Value == 80 && leader.GetChild<Label>(0).Text == "Mage Bea of Guild", "The model at the path did not show.");
        var shown = leader.GetChild(0);
        model.Notify(nameof(Roster.Leader));
        Check(leader.GetChild(0) == shown, "The same model lost its scene.");
        model.Leader = null;
        model.Notify(nameof(Roster.Leader));
        Check(health.Value == 37 && leader.GetChildCount() == 0, "Clearing the path did not restore the value of the scene.");

        var level = view.GetNode<LineEdit>("Level");
        Check(level.Text == "7", "A number did not show in the text box: " + level.Text);
        Type("12");
        Check(model.Level == 12, "A typed number did not reach the model.");
        Type("12x");
        Check(model.Level == 12 && level.Text == "12x", "A text that is not a number changed the model or the draft.");
        level.EmitSignal(LineEdit.SignalName.TextSubmitted, level.Text);
        Check(level.Text == "12", "A refused text stayed after the player submitted it.");

        var late = view.GetNode<LineEdit>("Late");
        late.Text = "20";
        late.EmitSignal(LineEdit.SignalName.TextChanged, late.Text);
        Check(model.Level == 12, "A text box that writes on Enter wrote while typing.");
        late.EmitSignal(LineEdit.SignalName.TextSubmitted, late.Text);
        Check(model.Level == 20, "A text box did not write on Enter.");

        var join = view.GetNode<Button>("Join");
        Check(!join.Disabled, "A button that can run was disabled.");
        model.Locked = true;
        model.Notify(nameof(Roster.Locked));
        model.Notify(nameof(Roster.Ready));
        Check(join.Disabled, "The command enabled a button that its binding disables.");
        model.Locked = false;
        model.Notify(nameof(Roster.Locked));
        model.Ready = false;
        model.Notify(nameof(Roster.Ready));
        model.Notify(nameof(Roster.Locked));
        Check(join.Disabled, "The binding enabled a button whose command can't run.");
        model.Ready = true;
        model.Notify(nameof(Roster.Ready));
        Check(!join.Disabled, "The button stayed disabled.");

        // A failure of the view stays in the view: the setter returns, and later subscribers are notified.
        var broken = view.GetNode<Label>("Broken");
        var notified = 0;
        model.PropertyChanged += (_, _) => notified++;
        model.Level = -1;
        model.Notify(nameof(Roster.Broken));
        model.Level = 5;
        model.Notify(nameof(Roster.Broken));
        Check(notified == 2 && broken.Text == "5", $"A failed binding stopped notifications or did not recover: {notified}, {broken.Text}");

        // The game can free a bound node while its scene lives.
        broken.Free();
        model.Notify(nameof(Roster.Broken));
        await Frame(parent);
        view.Free();
        model.Notify(nameof(Roster.Level));

        void Type(string text)
        {
            level.Text = text;
            level.EmitSignal(LineEdit.SignalName.TextChanged, text);
        }
    }

    // An event that a worker raised on a nested object is dropped once the path reaches another object.
    private static async Task CheckEventReplacementAsync(Control parent)
    {
        var first = new Choice();
        var second = new Choice();
        var owner = new Choice { Detail = first };
        var view = new ChoiceView();
        view.BindModel(owner);
        parent.AddChild(view);
        Task.Run(() => first.Present(1)).GetAwaiter().GetResult();
        owner.Detail = second;
        owner.Notify(nameof(Choice.Detail));
        Task.Run(() => second.Present(2)).GetAwaiter().GetResult();
        await Frame(parent);
        Check(view.DetailEvents.SequenceEqual([2]), "A replaced owner's queued event arrived: " + string.Join(",", view.DetailEvents));
        view.Free();
    }

    private static async Task CheckSessionsAsync(Control parent)
    {
        var view = new HookView();
        parent.AddChild(view);
        view.BindModel(new Choice { Name = "A" });
        var failed = false;
        await Task.Run(() =>
        {
            try
            {
                view.BindModel(new Choice { Name = "Worker" });
            }
            catch (InvalidOperationException)
            {
                failed = true;
            }
        });
        Check(failed && view.Calls.SequenceEqual(["+A"]), "A rejected request ended the current binding: " + string.Join(",", view.Calls));
        view.BindModel(new Choice { Name = "B" });
        parent.RemoveChild(view);
        Check(view.Calls.SequenceEqual(["+A", "-A", "+B", "-B"]), "A model was not unbound once: " + string.Join(",", view.Calls));
        view.Free();
    }

    private static async Task CheckVirtualSelectionAsync(Control parent)
    {
        var scroll = new ScrollContainer { Size = new(200, 100) };
        parent.AddChild(scroll);
        var items = new ObservableCollection<Choice>(Enumerable.Range(0, 100).Select(x => new Choice { Name = "Item " + x }));
        var late = new Choice { Name = "Late" };
        var selection = new Ledger { Selected = items[60] };
        using (var scope = BindingScope.ForEmbedded(scroll))
        {
            scope.BindItems<Choice, Choice>(scroll, "res://Fixtures/ChoiceRow.tscn", _ => items, null, 20, 0, null, (_, _) => { },
                watch =>
                {
                    watch.Track(selection, nameof(Ledger.Selected));
                    return selection.Selected;
                });
            await Settle();
            CheckInView(60, "selected before the layout");
            selection.Selected = late;
            items.Add(late);
            await Settle();
            CheckInView(100, "added after its selection");
        }
        scroll.QueueFree();

        void CheckInView(int index, string when) => Check(index * 20 >= scroll.ScrollVertical && index * 20 + 20 <= scroll.ScrollVertical + scroll.Size.Y + 1,
            $"An item {when} is out of view: {scroll.ScrollVertical}");

        async Task Settle()
        {
            for (var i = 0; i < 3; i++)
            {
                await Frame(parent);
            }
        }
    }

    private static void CheckPluralCounts(Control parent, EngineErrors errors)
    {
        var node = new Label();
        parent.AddChild(node);
        errors.Clear();
        var text = new BindingText(node, "{0} coin", "{0} coins", System.Globalization.CultureInfo.InvariantCulture);
        Check(text.Format(1) == "1 coin" && text.Format(-5) == "-5 coins" && text.Format(3_000_000_001L) == "3000000001 coins",
            $"A count chose the wrong form: {text.Format(-5)}, {text.Format(3_000_000_001L)}");
        Check(text.Format("one", 1) == "one coin" && text.Format("many", 9) == "many coins", "A converted count did not choose its form by the model's value.");
        Check(errors.Errors.Count == 0, "A count made Godot report an error: " + string.Join("; ", errors.Errors));
        node.Free();
    }

    private static void CheckNodeTranslation()
    {
        const string DomainName = "BindingChecks";
        var locale = TranslationServer.GetLocale();
        var translation = new Translation { Locale = locale };
        translation.AddMessage("Close", "Shut", "door");
        TranslationServer.GetOrAddDomain(DomainName).AddTranslation(translation);
        // A node shows the format in its own language again after its translation mode changes.
        var label = new Label();
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(label);
        label.SetTranslationDomain(DomainName);
        var text = new BindingText(label, "Close", context: "door");
        Check(text.Format(0) == "Shut", "A format did not use its context: " + text.Format(0));
        label.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        Check(text.Format(0) == "Close", "A format stayed translated on a node that stopped translating.");
        label.Free();
        TranslationServer.RemoveDomain(DomainName);
    }

    // A template that fails for one item still draws the others.
    private static async Task CheckInstanceFailureAsync(Control parent)
    {
        var node = new MultiMeshInstance2D { Multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, Mesh = new QuadMesh() } };
        parent.AddChild(node);
        var items = new ObservableCollection<string> { "a", "fail", "b" };
        var template = new FailingTemplate();
        using (var scope = BindingScope.ForEmbedded(node))
        {
            scope.BindInstances(node, _ => items, template);
            await Frame(parent);
            Check(template.Written == "ab" && node.Multimesh.VisibleInstanceCount == 3, $"A failed item stopped the others, or an item was written twice: {template.Written}");
            items.Add("c");
            await Frame(parent);
            Check(template.Written == "abc", "The list stopped drawing after a failure: " + template.Written);
        }
        node.QueueFree();
    }

    private class FailingTemplate : IMultiMeshTemplate<string>
    {
        public string Written { get; private set; } = "";

        public void Write(string item, MultiMeshInstanceWriter instance) =>
            Written += item == "fail" ? throw new InvalidOperationException("The item cannot be drawn.") : item;
    }

    private static async Task Frame(Node node) => await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);

    private static void Check(bool valid, string message)
    {
        if (!valid)
        {
            throw new Exception(message);
        }
    }
}
