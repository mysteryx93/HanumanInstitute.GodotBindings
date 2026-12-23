using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;
using HanumanInstitute.GodotLocalization;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises translated formats, cultures, several values, indexes, errors, text lists and virtual grids.</summary>
public static class LocalizationChecks
{
    public static async Task RunAsync(Control parent)
    {
        var french = new Translation { Locale = "fr" };
        french.AddMessage("LEDGER_COINS", "{0} pièces");
        french.AddMessage("{0}: {1}", "{0} : {1}");
        french.AddPluralMessage("{0} coin", ["{0} pièce", "{0} pièces"]);
        TranslationServer.AddTranslation(french);
        var english = new Translation { Locale = "en" };
        english.AddMessage("LEDGER_COINS", "{0} coins");
        TranslationServer.AddTranslation(english);
        var locale = TranslationServer.GetLocale();
        TranslationServer.SetLocale("en");
        var view = GeneratedScenes.Fixtures.LedgerPanel.CreateScene();
        parent.AddChild(view);
        var model = new Ledger();
        GeneratedScenes.Fixtures.LedgerPanel.Bind(view, model);
        try
        {
            await Frame(parent);
            Check(Text(view, "Count") == "1 coin" && Text(view, "Key") == "1 coins", $"Formats were not translated: {Text(view, "Count")}, {Text(view, "Key")}");
            Check(Text(view, "Pair") == "Ada: 1", "Several values were not formatted together: " + Text(view, "Pair"));
            model.Coins = 3;
            model.Notify(nameof(Ledger.Coins));
            Check(Text(view, "Count") == "3 coins" && Text(view, "Pair") == "Ada: 3",
                $"A change did not reach every form: {Text(view, "Count")}, {Text(view, "Pair")}");
            var price = 1234.5.ToString("N2", CultureInfo.GetCultureInfo("fr-FR"));
            Check(Text(view, "Price") == price && Text(view, "Invariant") == "1234.5",
                $"A culture did not apply: {Text(view, "Price")}, {Text(view, "Invariant")}");

            TranslationServer.SetLocale("fr");
            await Frame(parent);
            Check(Text(view, "Count") == "3 pièces" && Text(view, "Key") == "3 pièces" && Text(view, "Pair") == "Ada : 3",
                $"Changing the language did not translate the bindings: {Text(view, "Count")}, {Text(view, "Key")}, {Text(view, "Pair")}");
            model.Coins = 1;
            model.Notify(nameof(Ledger.Coins));
            Check(Text(view, "Count") == "1 pièce", "The plural form did not follow the count: " + Text(view, "Count"));
            Check(Text(view, "Hoard") == "3000000002 pièces", "A count beyond the range of int did not choose its plural form: " + Text(view, "Hoard"));

            model.Name = "LEDGER_COINS";
            Check(Text(view, "Data") == "LEDGER_COINS" && view.GetNode<Label>("Data").AutoTranslateMode == Node.AutoTranslateModeEnum.Disabled,
                "A binding changed how its node translates.");
            Check(Text(view, "Pipe") == "a | LEDGER_COINS", "An escaped pipe did not reach the format: " + Text(view, "Pipe"));

            Check(view.GetNode<Label>("Tint").GetThemeColor("font_color") == Colors.Red, "A Godot property path was not written.");
            model.Tint = Colors.Blue;
            model.Notify(nameof(Ledger.Tint));
            Check(view.GetNode<Label>("Tint").GetThemeColor("font_color") == Colors.Blue, "A Godot property path did not follow its value.");

            Check(Text(view, "First") == "Two", "An index into a list was not read.");
            model.Choices.Insert(0, new() { Name = "Zero" });
            Check(Text(view, "First") == "One", "An index did not follow the list: " + Text(view, "First"));
            var score = view.GetNode<SpinBox>("Score");
            Check(score.Value == 3, "An index into a table was not read.");
            model.Scores["Hard"] = 5;
            Check(score.Value == 5, "An index did not follow its table.");
            score.Value = 7;
            Check(model.Scores["Hard"] == 7, "An edit did not reach the index.");

            var errors = view.GetNode<Label>("Errors");
            Check(!errors.Visible, "Errors showed without errors.");
            model.Name = "";
            Check(errors.Visible && errors.Text == "Enter a name.\nA name shows on the board.", "Errors did not show: " + errors.Text);
            model.Name = "Ada";
            Check(!errors.Visible, "Errors stayed after they were fixed.");

            CheckLists(view, model);
            await CheckWorkerAsync(parent, view, model);
            await CheckResumeAsync(parent, view, model);
        }
        finally
        {
            TranslationServer.SetLocale(locale);
            TranslationServer.RemoveTranslation(french);
            TranslationServer.RemoveTranslation(english);
            view.QueueFree();
        }
        await CheckGridAsync(parent);
        GD.Print("PASS translated formats and plurals, cultures, several values, Godot paths, indexes and errors");
        GD.Print("PASS item lists, tabs, multiple selection, virtual grids and strips, and bindings that resume after a move");
    }

    private static void CheckLists(Node view, Ledger model)
    {
        var items = view.GetNode<ItemList>("Items");
        var tabs = view.GetNode<TabBar>("Tabs");
        Check(items.ItemCount == 4 && items.GetItemText(0) == "Zero" && tabs.TabCount == 4 && tabs.GetTabTitle(3) == "Three",
            "A list did not show as items and tabs.");
        Check(items.GetSelectedItems().Length == 0 && tabs.CurrentTab == -1, "An item was selected without a selection.");
        items.Select(2);
        items.EmitSignal(ItemList.SignalName.ItemSelected, 2);
        Check(model.Selected == model.Choices[2], "Picking an item did not select it.");
        Check(tabs.CurrentTab == 2, "The tabs did not follow the selection.");
        tabs.CurrentTab = 1;
        Check(model.Selected == model.Choices[1], "Picking a tab did not select it.");
        Check(items.IsSelected(1) && !items.IsSelected(2), "The items did not follow the selection.");
        model.Choices[1].Name = "Uno";
        model.Choices[1].Notify(nameof(Choice.Name));
        Check(items.GetItemText(1) == "Uno" && tabs.GetTabTitle(1) == "Uno", "Renaming an item did not update its text.");

        var several = view.GetNode<ItemList>("Several");
        Check(several.SelectMode == ItemList.SelectModeEnum.Multi, "A list of selected items did not allow several.");
        several.Select(0, false);
        several.EmitSignal(ItemList.SignalName.MultiSelected, 0, true);
        several.Select(3, false);
        several.EmitSignal(ItemList.SignalName.MultiSelected, 3, true);
        Check(model.Picked.Count == 2 && model.Picked[1] == model.Choices[3], "Selecting items did not add them.");
        several.Deselect(0);
        several.EmitSignal(ItemList.SignalName.MultiSelected, 0, false);
        Check(model.Picked.Single() == model.Choices[3], "Deselecting an item did not remove it.");
        model.Picked.Add(model.Choices[1]);
        Check(several.IsSelected(1) && several.IsSelected(3) && !several.IsSelected(0), "Adding to the selection did not select the item.");
        model.Picked.Clear();
        Check(several.GetSelectedItems().Length == 0, "Clearing the selection kept items selected.");
    }

    // A worker thread only announces the change. The main thread translates and writes the text, once for the whole burst.
    private static async Task CheckWorkerAsync(Control parent, Node view, Ledger model)
    {
        var label = view.GetNode<Label>("Count");
        var reads = model.CoinReads;
        model.Notify(nameof(Ledger.Coins));
        var readsOfOneChange = model.CoinReads - reads;
        reads = model.CoinReads;
        var before = label.Text;
        // The main thread waits, so a text written now could only come from the worker.
        Task.Run(() =>
        {
            for (var i = 10; i <= 1000; i *= 10)
            {
                model.Coins = i;
                model.Notify(nameof(Ledger.Coins));
            }
        }).GetAwaiter().GetResult();
        Check(label.Text == before && model.CoinReads == reads, "A worker thread updated a binding: " + label.Text);
        await Frame(parent);
        await Frame(parent);
        Check(label.Text == "1000 pièces", "A change from a worker thread did not show: " + label.Text);
        Check(readsOfOneChange > 0 && model.CoinReads - reads == readsOfOneChange,
            $"A burst from a worker thread read the value {model.CoinReads - reads} times instead of {readsOfOneChange}.");
    }

    // A generated scene stops while out of the tree and binds again when it returns, as when a node is reparented.
    private static async Task CheckResumeAsync(Control parent, Node view, Ledger model)
    {
        var other = new Control();
        parent.AddChild(other);
        view.Reparent(other);
        await Frame(parent);
        model.Coins = 4;
        model.Notify(nameof(Ledger.Coins));
        Check(Text(view, "Plain") == "4", "A reparented scene stopped following its model: " + Text(view, "Plain"));
        other.RemoveChild(view);
        model.Coins = 5;
        model.Notify(nameof(Ledger.Coins));
        Check(Text(view, "Plain") == "4", "A detached scene followed its model.");
        parent.AddChild(view);
        await Frame(parent);
        Check(Text(view, "Plain") == "5", "A returning scene did not read its model again.");
        other.QueueFree();
    }

    private static async Task CheckGridAsync(Control parent)
    {
        var scroll = new ScrollContainer { Size = new Vector2(200, 60) };
        parent.AddChild(scroll);
        var items = new ObservableCollection<Choice>(Enumerable.Range(0, 100).Select(x => new Choice { Name = x.ToString(CultureInfo.InvariantCulture) }));
        var selection = new Ledger();
        using (var scope = BindingScope.ForEmbedded(scroll))
        {
            scope.BindItems<Choice, Choice>(scroll, "res://Fixtures/ChoiceRow.tscn", _ => items, null, 40, 50, null, Label,
                watch =>
                {
                    watch.Track(selection, nameof(Ledger.Selected));
                    return selection.Selected;
                });
            var content = scroll.GetChildren().OfType<Control>().Single(x => x.GetType() == typeof(Control));
            Check(content.GetChildCount() == 12, "A grid did not create the items in view only: " + content.GetChildCount());
            var fifth = content.GetChild<Control>(5);
            Check(fifth.Position == new Vector2(50, 40) && fifth.Size == new Vector2(50, 40), $"A grid item was misplaced: {fifth.Position}, {fifth.Size}");
            Check(content.CustomMinimumSize.Y == 1000, "A grid did not reserve its rows: " + content.CustomMinimumSize);
            await Frame(parent);
            selection.Selected = items[90];
            selection.Notify(nameof(Ledger.Selected));
            await Frame(parent);
            Check(scroll.ScrollVertical == 860, "Selecting an item out of view did not scroll to it: " + scroll.ScrollVertical);
            Check(content.GetChildren().OfType<Button>().Any(x => x.Text == "90"), "The selected item was not created.");
        }
        scroll.QueueFree();

        var strip = new ScrollContainer { Size = new Vector2(120, 40) };
        parent.AddChild(strip);
        using (var scope = BindingScope.ForEmbedded(strip))
        {
            scope.BindItems<Choice, Choice>(strip, "res://Fixtures/ChoiceRow.tscn", _ => items, null, 0, 50, null, Label);
            var content = strip.GetChildren().OfType<Control>().Single(x => x.GetType() == typeof(Control));
            Check(content.GetChildCount() == 4 && content.CustomMinimumSize.X == 5000, "A strip did not create the items in view only.");
            Check(content.GetChild<Control>(1).Position.X == 50, "A strip item was misplaced.");
        }
        strip.QueueFree();
    }

    // Shows the name of an item on its row.
    private static void Label(Node row, Choice item) => ((Button)row).Text = item.Name;

    private static string Text(Node view, string path) => view.GetNode<Label>(path).Text;

    private static async Task Frame(Node node) => await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);

    private static void Check(bool valid, string message)
    {
        if (!valid)
        {
            throw new Exception(message);
        }
    }
}
