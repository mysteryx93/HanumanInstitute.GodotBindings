using System;
using System.Linq;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises lists in drop-downs, and item scenes bound by their script alone.</summary>
public static class OptionChecks
{
    public static void Run(Control parent)
    {
        var view = GeneratedScenes.Fixtures.SettingsPanel.CreateScene();
        parent.AddChild(view);
        var model = new Settings();
        model.Modes.Add(new(null, "Automatic"));
        model.Modes.Add(new(Difficulty.Hard, "Expert"));
        GeneratedScenes.Fixtures.SettingsPanel.Bind(view, model);

        var choices = view.GetNode<OptionButton>("Choices");
        Check(Texts(choices) == "One,Two", "The list did not replace the authored options: " + Texts(choices));
        Pick(choices, 1);
        Check(model.Choices.CurrentItem?.Name == "Two", "Picking an option did not select its item.");
        model.Choices.Insert(0, new() { Name = "Zero" });
        Check(Texts(choices) == "Zero,One,Two" && choices.Text == "Two", $"Inserting an item lost the selection: {Texts(choices)}, {choices.Text}");
        model.Choices[2].Name = "Second";
        model.Choices[2].Notify(nameof(Choice.Name));
        Check(choices.Text == "Second", "Renaming the selected item did not update its option.");
        model.Choices.CurrentItem = null;
        Check(choices.Selected == -1 && choices.Text == "", "Clearing the selection kept an option selected.");
        model.Choices.Clear();
        Check(choices.ItemCount == 0, "Clearing the list kept its options.");

        var difficulty = view.GetNode<OptionButton>("Difficulty");
        Check(Texts(difficulty) == "Easy,Normal,Hard" && difficulty.Selected == 1, "Enum values were not displayed.");
        Pick(difficulty, 2);
        Check(model.Difficulty == Difficulty.Normal && difficulty.Selected == 1, "A refused option stayed selected.");
        model.Difficulties = [Difficulty.Normal];
        model.Notify(nameof(Settings.Difficulties));
        Check(Texts(difficulty) == "Normal" && difficulty.Selected == 0, "Replacing the list did not refresh the options.");

        var mode = view.GetNode<OptionButton>("Mode");
        Check(Texts(mode) == "Automatic,Expert" && mode.Selected == 0, "The option without a value was not selected for null.");
        Pick(mode, 1);
        Check(model.Mode == Difficulty.Hard, "Picking an option did not write its value.");

        // Tabs, folding and colors write the player's edits by default, as other editable controls do.
        var pages = view.GetNode<TabContainer>("Pages");
        pages.CurrentTab = 1;
        var advanced = view.GetNode<FoldableContainer>("Advanced");
        advanced.Fold();
        var tint = view.GetNode<ColorPicker>("Tint");
        // A player's edit changes the color, then reports it.
        tint.Color = Colors.Red;
        tint.EmitSignal(ColorPicker.SignalName.ColorChanged, Colors.Red);
        Check(model.Page == 1 && model.Collapsed && model.Tint == Colors.Red,
            $"Tabs, folding or colors did not write their edits: {model.Page}, {model.Collapsed}, {model.Tint}");
        model.Page = 0;
        model.Notify(nameof(Settings.Page));
        Check(pages.CurrentTab == 0, "The model did not select the tab.");

        // Pages follow the list after the authored ones, their tabs show the text of their items, and the current tab is the selection.
        var documents = view.GetNode<TabContainer>("Documents");
        model.Documents.CurrentItem = model.Documents[1];
        Check(Titles(documents) == "Authored,A,B,C" && documents.CurrentTab == 2 && documents.GetTabControl(1).GetNode<Label>("Name").Text == "A",
            $"The pages did not show their items: {Titles(documents)}, {documents.CurrentTab}");
        model.Documents[2].Name = "Third";
        model.Documents[2].Notify(nameof(Choice.Name));
        Check(Titles(documents) == "Authored,A,B,Third", "Renaming an item did not update its tab: " + Titles(documents));
        documents.CurrentTab = 1;
        Check(model.Documents.CurrentItem == model.Documents[0], "Picking a tab did not select its item.");
        model.Documents.Insert(0, new() { Name = "Z" });
        model.Documents.Move(3, 1);
        Check(Titles(documents) == "Authored,Z,Third,A,B" && documents.CurrentTab == 3,
            $"Inserting or moving an item lost the tabs or the selection: {Titles(documents)}, {documents.CurrentTab}");
        model.Documents.CurrentItem = model.Documents[1];
        Check(documents.CurrentTab == 2, "The model did not select the page.");
        model.Documents.RemoveAt(1);
        var current = model.Documents.CurrentItem;
        Check(Titles(documents) == "Authored,Z,A,B" && (current == null || documents.GetTabTitle(documents.CurrentTab) == current.Name),
            $"Removing the current item left its page or a stale tab: {Titles(documents)}, {documents.CurrentTab}, {current?.Name}");

        var save = view.GetNode<Button>("Save");
        Check(save.Disabled, "A method was enabled while its Can method refused it.");
        model.IsDirty = true;
        model.Notify(nameof(Settings.IsDirty));
        Check(!save.Disabled, "A method did not follow the property that its Can method depends on.");
        save.EmitSignal(BaseButton.SignalName.Pressed);
        Check(model.Saves == 1, "Pressing the button did not run the method.");

        parent.RemoveChild(view);
        model.Choices.Add(new());
        Check(choices.ItemCount == 0, "A detached drop-down followed its list.");
        view.Free();

        var rows = new VBoxContainer();
        parent.AddChild(rows);
        var choice = new Choice();
        using (var scope = BindingScope.ForEmbedded(rows))
        {
            scope.BindItems<Choice, Choice>(rows, "res://Fixtures/ScriptRow.tscn", _ => [choice], null, 0, 0, null, null);
            choice.Present(1);
            Check(rows.GetChild<MixedView>(0).Events == 1, "An item scene did not bind the item through its script.");
        }
        rows.QueueFree();
        GD.Print("PASS drop-down lists with selection, edits, refusal and replacement, script-only item scenes and method commands");
    }

    private static string Titles(TabContainer tabs) => string.Join(",", Enumerable.Range(0, tabs.GetTabCount()).Select(tabs.GetTabTitle));

    private static string Texts(OptionButton button) => string.Join(",", Enumerable.Range(0, button.ItemCount).Select(button.GetItemText));

    // What Godot does when the player picks an option.
    private static void Pick(OptionButton button, int index)
    {
        button.Select(index);
        button.EmitSignal(OptionButton.SignalName.ItemSelected, index);
    }

    private static void Check(bool valid, string message)
    {
        if (!valid)
        {
            throw new Exception(message);
        }
    }
}
