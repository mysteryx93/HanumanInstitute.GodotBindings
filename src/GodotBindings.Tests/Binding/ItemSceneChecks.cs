using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises item scenes whose root isn't a button, and virtual rows that each take the height they need.</summary>
public static class ItemSceneChecks
{
    public static async Task RunAsync(Control parent)
    {
        await CheckItemButtonsAsync(parent);
        await CheckMeasuredRowsAsync(parent);
        GD.Print("PASS item scenes without a button root: wrapping, click through the scene, selection both ways and resizing");
        GD.Print("PASS measured virtual rows: rows in view only, wrapped heights, scroll to the selection, and the first row kept in place");
    }

    private static async Task CheckItemButtonsAsync(Control parent)
    {
        var list = new VBoxContainer { Size = new Vector2(200, 300) };
        parent.AddChild(list);
        var items = new ObservableCollection<Choice>(new[] { "Zero", "One", "Two" }.Select(x => new Choice { Name = x }));
        var selection = new Ledger();
        using (var scope = BindingScope.ForEmbedded(list))
        {
            scope.BindItems<Choice, Choice>(list, "res://Fixtures/ChoiceCard.tscn", _ => items, null, 0, 0, null, GeneratedScenes.Fixtures.ChoiceCard.Bind,
                watch =>
                {
                    watch.Track(selection, nameof(Ledger.Selected));
                    return selection.Selected;
                },
                null,
                x => selection.Selected = x);
            await Frame(parent);
            var rows = list.GetChildren().OfType<ItemButton>().ToArray();
            Check(rows.Length == 3, "The item scenes were not held by item buttons.");
            var card = rows[0].GetChild<VBoxContainer>(0);
            Check(card.GetNode<Label>("Name").Text == "Zero", "The item scene was not bound inside its item button.");
            Check(rows[0].Size.Y >= card.GetCombinedMinimumSize().Y && card.Size == rows[0].Size,
                $"The item button did not take the size of its scene: {rows[0].Size}, {card.Size}");

            // A click on the label passes through the scene to its button.
            var target = rows[1].GetGlobalRect().GetCenter();
            parent.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = target, GlobalPosition = target });
            parent.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = target, GlobalPosition = target });
            Check(selection.Selected == items[1], "A click on an item scene did not select its item.");
            Check(rows[1].ButtonPressed && !rows[0].ButtonPressed, "The selected item did not show pressed.");
            selection.Selected = items[2];
            Check(rows[2].ButtonPressed && !rows[1].ButtonPressed, "The item buttons did not follow the selection.");

            var before = rows[0].CustomMinimumSize.Y;
            items[0].Name = string.Join(" ", Enumerable.Repeat("A long name that wraps", 6));
            items[0].Notify(nameof(Choice.Name));
            await Frame(parent);
            await Frame(parent);
            Check(rows[0].CustomMinimumSize.Y > before, $"The item button did not grow with its scene: {before}, {rows[0].CustomMinimumSize.Y}");
        }
        list.QueueFree();
    }

    private static async Task CheckMeasuredRowsAsync(Control parent)
    {
        var scroll = new ScrollContainer { Size = new Vector2(200, 120) };
        parent.AddChild(scroll);
        var longName = string.Join(" ", Enumerable.Repeat("words", 20));
        var items = new ObservableCollection<Choice>(Enumerable.Range(0, 100).Select(x => new Choice { Name = x % 3 == 0 ? x + " " + longName : x.ToString() }));
        var selection = new Ledger();
        using (var scope = BindingScope.ForEmbedded(scroll))
        {
            scope.BindItems<Choice, Choice>(scroll, "res://Fixtures/ChoiceCard.tscn", _ => items, null, -1, 0, null, GeneratedScenes.Fixtures.ChoiceCard.Bind,
                watch =>
                {
                    watch.Track(selection, nameof(Ledger.Selected));
                    return selection.Selected;
                });
            var content = scroll.GetChildren().OfType<Control>().Single(x => x.GetType() == typeof(Control));
            await Settle(parent);
            CheckRows(content, "at the top");
            var rows = Rows(content);
            Check(rows.Length is > 1 and < 20, "The rows in view only were not created: " + rows.Length);
            var tall = rows.First(x => Text(x).Contains("words", StringComparison.Ordinal));
            var compact = rows.First(x => !Text(x).Contains("words", StringComparison.Ordinal));
            Check(tall.Size.Y > compact.Size.Y * 2, $"A wrapped row did not take its height: {tall.Size.Y}, {compact.Size.Y}");

            selection.Selected = items[98];
            await Settle(parent);
            var last = Rows(content).SingleOrDefault(x => Name(x) == "98");
            Check(last != null && last.OffsetBottom <= scroll.ScrollVertical + scroll.Size.Y + 1 && last.OffsetTop >= scroll.ScrollVertical - 1,
                $"Selecting an item out of view did not scroll to it: {scroll.ScrollVertical}, {last?.OffsetTop}");
            CheckRows(content, "at the end");

            scroll.ScrollVertical = (int)(content.CustomMinimumSize.Y / 2);
            await Settle(parent);
            var anchor = Rows(content).First(x => x.OffsetBottom > scroll.ScrollVertical);
            var offset = anchor.OffsetTop - scroll.ScrollVertical;
            var name = Name(anchor);
            for (var i = 0; i < 5; i++)
            {
                items.Insert(0, new Choice { Name = "New " + longName });
            }
            await Settle(parent);
            var moved = Rows(content).SingleOrDefault(x => Name(x) == name);
            Check(moved != null && Math.Abs(moved.OffsetTop - scroll.ScrollVertical - offset) <= 1,
                $"Inserting rows above the view moved the first row in view: {offset}, {moved?.OffsetTop - scroll.ScrollVertical}");
            CheckRows(content, "after an insert");
        }
        scroll.QueueFree();
    }

    // The rows in view touch one another, and each one has the height it needs.
    private static void CheckRows(Control content, string where)
    {
        var rows = Rows(content);
        for (var i = 0; i < rows.Length; i++)
        {
            Check(Math.Abs(rows[i].Size.Y - rows[i].GetCombinedMinimumSize().Y) < 1, $"A row {where} did not take the height it needs: {Name(rows[i])}");
            if (i > 0)
            {
                Check(Math.Abs(rows[i].OffsetTop - rows[i - 1].OffsetBottom) < 1, $"Rows {where} overlap or leave a gap: {Name(rows[i - 1])}, {Name(rows[i])}");
            }
        }
    }

    private static Control[] Rows(Control content) => content.GetChildren().OfType<Control>().Where(x => !x.IsQueuedForDeletion()).OrderBy(x => x.OffsetTop).ToArray();

    private static string Text(Control row) => row.GetNode<Label>("Name").Text;

    // The first word of a row, which tells the rows apart.
    private static string Name(Control row) => Text(row).Split(' ')[0];

    // Rows measure again a frame after their text wraps to their width.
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
