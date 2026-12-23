using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;
using HanumanInstitute.GodotLocalization;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises failures, reentrant changes and nodes that go away while models still notify.</summary>
public static class BindingSafetyChecks
{
    private const string Row = "res://Fixtures/ChoiceRow.tscn";

    public static async Task RunAsync(Control parent)
    {
        await CheckDeskAsync(parent);
        CheckFreedContainers(parent);
        await CheckRestoredOwnerAsync(parent);
        await CheckRetirementAsync(parent);
        GD.Print("PASS failed commands stay disabled, tabs change without player events, menus, enum texts, Godot paths and freed lists");
        GD.Print("PASS events of an ended subscription, cleanup of a freed node, binding from a release and explicit unbinding");
        await CheckVirtualFocusAsync(parent);
        await CheckVirtualSelectionAsync(parent);
        GD.Print("PASS keyboard focus through virtual rows, a focused row out of view, and selection by keys that change");
        await CheckReentrantInstancesAsync(parent);
        CheckDomains(parent);
        GD.Print("PASS items that change while they are drawn, partly written instances, translation domains, contexts and typed localizers");
    }

    private static async Task CheckDeskAsync(Control parent)
    {
        using var expected = EngineErrors.Expect("The desk is closed.");
        using var expected2 = EngineErrors.Expect("The desk cannot tell.");
        var view = GeneratedScenes.Fixtures.DeskView.CreateScene();
        parent.AddChild(view);
        var model = new Desk();
        model.Page = model.Pages[1];
        GeneratedScenes.Fixtures.DeskView.Bind(view, model);
        await Frame(parent);

        var act = view.GetNode<Button>("Act");
        Press();
        Check(model.Runs == 1 && !act.Disabled, "A command did not run.");
        model.Fails = true;
        model.Notify(nameof(Desk.Act));
        Press();
        Check(model.Runs == 1 && act.Disabled, "A command that cannot be read still ran.");
        model.Fails = false;
        model.Notify(nameof(Desk.Act));
        Check(!act.Disabled, "A command did not recover.");
        model.Refuses = true;
        model.AskAgain();
        model.Refuses = false;
        Press();
        Check(model.Runs == 1 && act.Disabled, "A command ran although its availability failed.");
        model.AskAgain();
        Press();
        Check(model.Runs == 2 && !act.Disabled, "A command did not recover its availability.");

        // The list changes the tabs, which is not an action of the player.
        var tabs = view.GetNode<TabContainer>("Pages");
        var (runs, writes) = (model.TabRuns, model.Writes);
        Check(tabs.CurrentTab == 1, "The selected page is not current.");
        var removed = model.Pages[1];
        model.Pages.RemoveAt(1);
        await Frame(parent);
        model.Pages.Insert(1, removed);
        await Frame(parent);
        Check(model.TabRuns == runs && model.Writes == writes && model.Page == removed && tabs.CurrentTab == 1,
            $"A list change acted as the player: {model.TabRuns - runs} commands, {model.Writes - writes} writes, tab {tabs.CurrentTab}.");
        tabs.CurrentTab = 0;
        Check(model.TabRuns == runs + 1 && model.Page == model.Pages[0], "The player could not change the tab.");

        var menu = view.GetNode<MenuButton>("Menu").GetPopup();
        Check(menu.ItemCount == 3 && menu.GetItemText(2) == "C" && menu.IsItemDisabled(1) && !menu.IsItemDisabled(0), "The menu did not show its entries.");
        Check(menu.IsItemChecked(0) && !menu.IsItemChecked(1), "The menu did not mark the selected entry.");
        menu.EmitSignal(PopupMenu.SignalName.IndexPressed, 2);
        Check(model.Runs == 3 && model.Received == model.Pages[2], "The menu did not run its command with the item.");
        menu.EmitSignal(PopupMenu.SignalName.IndexPressed, 1);
        Check(model.Runs == 3, "The menu ran a command that cannot run.");

        Check(view.GetNode<Label>("Rank").Text == "Rank: Master (2)", view.GetNode<Label>("Rank").Text);
        var sizes = view.GetNode<OptionButton>("Sizes");
        Check(sizes.Selected == 2, $"A nullable number did not select its item: {sizes.Selected}");
        model.Size = null;
        model.Notify(nameof(Desk.Size));
        Check(sizes.Selected == 1, $"A null did not select the item without a number: {sizes.Selected}");
        sizes.EmitSignal(OptionButton.SignalName.ItemSelected, 0);
        Check(model.Size == 1, "A nullable number was not written.");

        // The path reaches another material, which doesn't hold the value yet.
        var glow = view.GetNode<ColorRect>("Glow");
        Check(Glow() == .5f, "A Godot path was not written.");
        glow.Material = new ShaderMaterial { Shader = ((ShaderMaterial)glow.Material).Shader };
        model.Notify(nameof(Desk.Heat));
        Check(Glow() == .5f, "A replaced material did not receive the value.");
        view.Free();

        float Glow() => ((ShaderMaterial)glow.Material).GetShaderParameter("glow").AsSingle();
        void Press() => act.EmitSignal(BaseButton.SignalName.Pressed);
    }

    // The game can free a list while its scene and its model live. The model must not notice.
    private static void CheckFreedContainers(Control parent)
    {
        using var expected = EngineErrors.Expect("The key is unreadable.");
        using var expected2 = EngineErrors.Expect("The list is unreadable.");
        var host = new Control();
        parent.AddChild(host);
        var items = new FaultyList { new(), new() };
        using var scope = BindingScope.ForEmbedded(host);
        var box = new VBoxContainer();
        var scroll = new ScrollContainer { Size = new(100, 100) };
        var fails = false;
        host.AddChild(box);
        host.AddChild(scroll);
        Bind(box, 0);
        Bind(scroll, 20);
        fails = true;
        items.Add(new());
        fails = false;
        items.Fails = true;
        items.Add(new());
        items.Fails = false;
        items.Add(new());
        Check(box.GetChildCount() == 5, $"The list did not recover: {box.GetChildCount()}");
        box.Free();
        scroll.Free();
        items.Add(new());
        items.RemoveAt(0);
        host.Free();

        void Bind(Node container, int height) => scope.BindItems<Choice, Choice>(container, Row, _ => items, null, height, 0, null, GeneratedScenes.Fixtures.ChoiceRow.Bind,
            _ => "x", (_, item) => fails ? throw new FormatException("The key is unreadable.") : item.Name);
    }

    private static async Task CheckRestoredOwnerAsync(Control parent)
    {
        foreach (var between in new[] { new Choice(), null })
        {
            var first = new Choice();
            var owner = new Choice { Detail = first };
            var view = new ChoiceView();
            view.BindModel(owner);
            parent.AddChild(view);
            Task.Run(() => first.Present(7)).GetAwaiter().GetResult();
            Reach(between);
            Reach(first);
            first.Present(8);
            await Frame(parent);
            Check(view.DetailEvents.SequenceEqual([8]), "An event of an ended subscription arrived: " + string.Join(",", view.DetailEvents));
            view.Free();

            void Reach(Choice? next)
            {
                owner.Detail = next;
                owner.Notify(nameof(Choice.Detail));
            }
        }
    }

    private static async Task CheckRetirementAsync(Control parent)
    {
        // The node never entered the tree, so it doesn't report that it leaves.
        var node = new Node();
        var scope = BindingScope.ForEmbedded(node);
        var released = 0;
        scope.Own(() => released++);
        node.Free();
        scope.Dispose();
        Check(released == 1, "A freed node kept its session from cleaning up.");

        // Binding from a release is refused, and the session that replaces it goes on.
        var target = new Node();
        parent.AddChild(target);
        var refused = false;
        BindingScope.ForEmbedded(target).Own(() =>
        {
            try
            {
                BindingScope.ForEmbedded(target);
            }
            catch (InvalidOperationException)
            {
                refused = true;
            }
        });
        var next = BindingScope.ForEmbedded(target);
        Check(refused && !next.HasEnded(), "A binding started from a release was accepted.");
        target.Free();

        var view = new HookView();
        parent.AddChild(view);
        view.BindModel(new Choice { Name = "A" });
        view.UnbindModel();
        view.UnbindModel();
        await Return();
        Check(view.Calls.SequenceEqual(["+A", "-A"]), "An unbound node bound again: " + string.Join(",", view.Calls));
        view.BindModel(new Choice { Name = "B" });
        parent.RemoveChild(view);
        view.UnbindModel();
        parent.AddChild(view);
        await Frame(parent);
        Check(view.Calls.SequenceEqual(["+A", "-A", "+B", "-B"]), "A node unbound outside the tree bound again: " + string.Join(",", view.Calls));
        view.BindModel(new Choice { Name = "C" });
        await Return();
        Check(view.Calls.SequenceEqual(["+A", "-A", "+B", "-B", "+C", "-C", "+C"]), "A node did not resume: " + string.Join(",", view.Calls));
        view.Free();

        async Task Return()
        {
            parent.RemoveChild(view);
            parent.AddChild(view);
            await Frame(parent);
        }
    }

    // Whether the session still runs: an ended one releases at once.
    private static bool HasEnded(this BindingScope scope)
    {
        var ended = false;
        scope.Own(() => ended = true);
        return ended;
    }

    private static async Task CheckVirtualFocusAsync(Control parent)
    {
        foreach (var height in new[] { 20, -1 })
        {
            var scroll = new ScrollContainer { Size = new(200, 100) };
            var below = new Button { Position = new(0, 300), Size = new(200, 30) };
            parent.AddChild(scroll);
            parent.AddChild(below);
            var items = new ObservableCollection<Choice>(Enumerable.Range(0, 60).Select(x => new Choice { Name = "Item " + x }));
            var scope = BindingScope.ForEmbedded(scroll);
            scope.BindItems<Choice, Choice>(scroll, Row, _ => items, null, height, 0, null, GeneratedScenes.Fixtures.ChoiceRow.Bind);
            await Settle(parent);
            Rows(scroll).First().GrabFocus();
            for (var i = 0; i < 8; i++)
            {
                Input.ParseInputEvent(new InputEventAction { Action = "ui_down", Pressed = true });
                Input.ParseInputEvent(new InputEventAction { Action = "ui_down", Pressed = false });
                await Settle(parent);
            }
            Check(Focused() == "Item 8", $"The focus left the rows at height {height}: {Focused()}");
            scroll.ScrollVertical = 1000;
            await Settle(parent);
            Check(Focused() == "Item 8" && Rows(scroll).Count() < 12, $"The focused row was lost out of view: {Focused()}, {Rows(scroll).Count()} rows");
            items.RemoveAt(0);
            scroll.ScrollVertical = 0;
            await Settle(parent);
            Check(Focused() == "Item 8" && Rows(scroll).Count(x => x.Text == "Item 8") <= 1, "The focused row was created twice.");
            scope.Dispose();
            Check(!scroll.FollowFocus && scroll.FindChildren("*", "Button", true, false).Count == 0, "The list left its rows.");
            scroll.Free();
            below.Free();

            string? Focused() => (parent.GetViewport().GuiGetFocusOwner() as Button)?.Text;
        }
    }

    private static async Task CheckVirtualSelectionAsync(Control parent)
    {
        var scroll = new ScrollContainer { Size = new(200, 100) };
        parent.AddChild(scroll);
        var items = new ObservableCollection<Choice>(Enumerable.Range(0, 100).Select(x => new Choice { Name = "Item " + x }));
        using (var scope = BindingScope.ForEmbedded(scroll))
        {
            var selected = new Choice { Name = "Item 50" };
            scope.BindItems<Choice, Choice>(scroll, Row, _ => items, null, 20, 0, null, GeneratedScenes.Fixtures.ChoiceRow.Bind,
                watch =>
                {
                    watch.Track(selected, nameof(Choice.Name));
                    return selected.Name;
                },
                (watch, item) =>
                {
                    watch.Track(item, nameof(Choice.Name));
                    return item.Name;
                });
            await Settle(parent);
            Check(Shows(50), "The selected item is out of view.");

            // The player scrolls away. A change that keeps the selected item leaves the view alone.
            scroll.ScrollVertical = 0;
            items.Add(new() { Name = "Other" });
            await Settle(parent);
            Check(scroll.ScrollVertical == 0, "A list change scrolled back to the selected item.");

            var item = items[50];
            items.RemoveAt(50);
            await Settle(parent);
            items.Insert(50, item);
            await Settle(parent);
            Check(Shows(50), "A restored item did not scroll into view.");

            selected.Name = "Renamed";
            selected.Notify(nameof(Choice.Name));
            await Settle(parent);
            items[90].Name = "Renamed";
            items[90].Notify(nameof(Choice.Name));
            await Settle(parent);
            Check(Shows(90), "An item whose key became the selected one did not scroll into view.");
        }
        scroll.Free();

        bool Shows(int index) => index * 20 >= scroll.ScrollVertical && index * 20 + 20 <= scroll.ScrollVertical + scroll.Size.Y + 1;
    }

    private static async Task CheckReentrantInstancesAsync(Control parent)
    {
        using var expected = EngineErrors.Expect("The unit is broken.");
        var node = new MultiMeshInstance2D
        {
            Multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseColors = true, Mesh = new QuadMesh() }
        };
        parent.AddChild(node);
        var items = new ObservableCollection<Choice> { new() { Name = "noisy" }, new() { Name = "calm", Amount = 1 } };
        var template = new NoisyTemplate(items);
        using (var scope = BindingScope.ForEmbedded(node))
        {
            scope.BindInstances(node, _ => items, template);
            await Settle(parent);
            Check(template.Noisy is > 1 and < 10 && items.Count == 3, $"An item that changes while drawn stopped the others or never ended: {template.Noisy}");
            items[1].Name = "broken";
            items[1].Amount = 9;
            items[1].Notify(nameof(Choice.Name));
            items.Add(new() { Name = "broken" });
            items[2].Notify(nameof(Choice.Name));
            await Settle(parent);
            var buffer = RenderingServer.MultimeshGetBuffer(node.Multimesh.GetRid());
            var drawn = Enumerable.Range(0, node.Multimesh.VisibleInstanceCount).Select(i => (Scale: buffer[i * 12], X: buffer[i * 12 + 3])).ToArray();
            Check(drawn.Contains((1, 1)) && !drawn.Any(x => x.X == 9) && drawn.Contains((0, 0)),
                "A failed item was partly drawn, or a new one was not hidden: " + string.Join(" ", drawn));
        }
        node.Free();
    }

    // Raises a change while it writes, adds an item once, and fails halfway through a broken one.
    private class NoisyTemplate(ObservableCollection<Choice> items) : IMultiMeshTemplate<Choice>
    {
        public int Noisy { get; private set; }

        public void Write(Choice item, MultiMeshInstanceWriter instance)
        {
            instance.SetTransform(new Transform2D(0, new Vector2((float)item.Amount, 0)));
            if (item.Name == "noisy")
            {
                Noisy++;
                item.Notify(nameof(Choice.Name));
                if (items.Count == 2)
                {
                    items.Add(new() { Name = "late", Amount = 2 });
                }
            }
            else if (item.Name == "broken")
            {
                throw new InvalidOperationException("The unit is broken.");
            }
        }
    }

    private static void CheckDomains(Control parent)
    {
        var locale = TranslationServer.GetLocale();
        foreach (var name in new[] { "First", "Second" })
        {
            var translation = new Translation { Locale = locale };
            translation.AddMessage("COUNT", name + " {0}");
            translation.AddMessage("Master", name + " master");
            TranslationServer.GetOrAddDomain(name).AddTranslation(translation);
        }
        var label = new Label();
        parent.AddChild(label);
        label.SetTranslationDomain("First");
        var text = new BindingText(label, "COUNT");
        Check(text.Format(1) == "First 1", text.Format(1)!);
        label.SetTranslationDomain("Second");
        Check(text.Format(1) == "Second 1", "A format kept the translation of another domain.");
        Check(text.Format(Rank.Master) == "Second Second master", "An enum in a format was not translated: " + text.Format(Rank.Master));

        var shown = 0;
        using (var scope = BindingScope.ForEmbedded(label))
        {
            scope.BindProperty(label, BindingMode.OneWay, _ => 1, _ => ++shown > 0, null, null, true, true);
            GodotLanguage.Refresh();
        }
        Check(shown == 2, "A refresh did not show the localized bindings again.");
        label.Free();

        TranslationServer.RemoveDomain("First");
        TranslationServer.RemoveDomain("Second");
    }

    private static IEnumerable<Button> Rows(Node list) =>
        list.FindChildren("*", "Button", true, false).Cast<Button>().OrderBy(x => x.GlobalPosition.Y);

    private static async Task Settle(Node node)
    {
        for (var i = 0; i < 4; i++)
        {
            await Frame(node);
        }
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
