using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotLocalization;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The tooltip and disabled state that docs/lists.md gives to items.</summary>
public static class ItemContracts
{
    public static Task OptionButton_ShowsTooltipAndDisabled(Control stage) =>
        Check<OptionButton>(stage, "ItemsOptionButton", (x, i) => (x.GetItemTooltip(i), x.IsItemDisabled(i)));

    public static Task ItemList_ShowsTooltipAndDisabled(Control stage) =>
        Check<ItemList>(stage, "ItemsItemList", (x, i) => (x.GetItemTooltip(i), x.IsItemDisabled(i)));

    public static Task TabBar_ShowsTooltipAndDisabled(Control stage) =>
        Check<TabBar>(stage, "ItemsTabBar", (x, i) => (x.GetTabTooltip(i), x.IsTabDisabled(i)));

    public static Task TabContainer_ShowsTooltipAndDisabled(Control stage) =>
        Check<TabContainer>(stage, "ItemsTabContainer", (x, i) => (x.GetTabTooltip(i), x.IsTabDisabled(i)));

    public static Task PopupMenu_ShowsTooltipAndDisabled(Control stage) =>
        Check<PopupMenu>(stage, "ItemsPopupMenu", (x, i) => (x.GetItemTooltip(i), x.IsItemDisabled(i)));

    public static Task MenuButton_DisablesWhatEitherRefuses(Control stage)
    {
        var model = new Shop();
        model.Wares.Add(new() { Name = "Relic" });
        var menu = Open(stage, "ItemsMenuButton", model).GetNode<MenuButton>("List").GetPopup();
        Equal((false, true, true), (menu.IsItemDisabled(0), menu.IsItemDisabled(1), menu.IsItemDisabled(2)), "Disabled entries");

        model.Wares[1].IsSold = false;
        model.Wares[2].IsSold = true;
        model.Wares[2].IsSold = false;
        Equal((false, true), (menu.IsItemDisabled(1), menu.IsItemDisabled(2)), "Entries after a change");
        menu.EmitSignal(PopupMenu.SignalName.IndexPressed, 1);
        Equal(model.Wares[1], model.Sales.Single(), "Item of the command");
        return Task.CompletedTask;
    }

    public static Task ContextPath_ReachesTheScriptOfEachItem(Control stage)
    {
        var model = new Shop { Guild = new() };
        var rows = Open(stage, "ItemsContext", model).GetNode("List").FindChildren("*", nameof(Label), true, false).OfType<WareRow>().ToArray();
        Equal(2, rows.Length, "Rows");
        Equal(true, rows.All(x => x.Context == (model.Guild, true)), "Every row received the guild before it entered the tree");
        return Task.CompletedTask;
    }

    public static Task ContextPath_OfAValue_KeepsTheItemsUntilItChanges(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "ItemsContextValue", model);
        Node[] Items() => [view.GetNode("List").GetChild(0), view.GetNode("Pages").GetChild(0)];
        var before = Items();
        model.Announce("");
        Equal(true, Items().SequenceEqual(before), "The items stay after a notification of the same value");
        model.Coins = 8;
        Equal(false, Items().Intersect(before).Any(), "An item stays after another value");
        return Task.CompletedTask;
    }

    public static async Task RowInView_FreedByTheGame_LeavesTheListWorking(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "ItemsInView", model);
        await Frame(stage);
        await Frame(stage);
        foreach (var name in new[] { "Fixed", "Measured" })
        {
            Rows(name).First().Free();
        }

        model.Wares.Add(new() { Name = "Rope" });
        await Frame(stage);
        await Frame(stage);
        foreach (var name in new[] { "Fixed", "Measured" })
        {
            Equal("Sword, Shield, Rope", string.Join(", ", Rows(name).OrderBy(x => x.OffsetTop).Select(x => x.Text)), name);
        }

        Label[] Rows(string name) => view.GetNode(name).FindChildren("*", nameof(Label), true, false).OfType<Label>().ToArray();
    }

    public static Task MenuEntry_WhoseItemFailsToShow_RunsNothing(Control stage)
    {
        var model = new Shop();
        var menu = Open(stage, "ItemsMenuButton", model).GetNode<MenuButton>("List").GetPopup();
        using var expected = EngineErrors.Expect("The label is torn.");
        var ware = new BrokenWare();
        model.Wares[0] = ware;
        Equal("Sword", menu.GetItemText(0), "Entry of the item that fails");
        ware.Fails = false;
        menu.EmitSignal(PopupMenu.SignalName.IndexPressed, 0);
        Equal(0, model.Sales.Count, "Commands run with an item that the menu doesn't show");

        menu.EmitSignal(PopupMenu.SignalName.IndexPressed, 0);
        Equal(("Rope", model.Wares[0]), (menu.GetItemText(0), model.Sales.Single()), "Entry and command once it shows");
        return Task.CompletedTask;
    }

    public static async Task List_ThatFailsAtFirst_ShowsAfterItsNextChange(Control stage)
    {
        foreach (var (scene, node) in s_lists)
        {
            foreach (var announces in new[] { true, false })
            {
                var wares = new FaultyWares { new() { Name = "Sword" }, new() { Name = "Shield" } };
                var model = new Shop { Wares = wares };
                Node view;
                using (EngineErrors.Expect("The shelf is stuck."))
                {
                    view = Open(stage, scene, model);
                    await Frame(stage);
                }
                wares.Fails = false;
                if (announces)
                {
                    model.Announce(nameof(Shop.Wares));
                }
                else
                {
                    wares.Add(new() { Name = "Rope" });
                }
                await Frame(stage);
                await Frame(stage);
                var list = view.GetNode(node);
                Equal(wares.Count, Count(list), $"Items of {scene}/{node} after {(announces ? "a notification" : "a change")}");
                SceneBinding.Unbind(view);
                Equal(0, Count(list), $"Items of {scene}/{node} once unbound");
                view.Free();
            }
        }

        static int Count(Node list) => list switch
        {
            MultiMeshInstance3D x => Math.Max(0, x.Multimesh.VisibleInstanceCount),
            ScrollContainer => list.FindChildren("*", nameof(Label), true, false).Count,
            _ => list.GetChildCount()
        };
    }

    // One list of each kind that creates something for its items.
    private static readonly (string Scene, string Node)[] s_lists =
        [("ItemsContextValue", "List"), ("ItemsContextValue", "Pages"), ("ItemsInView", "Fixed"), ("ItemsInView", "Measured"), ("WatchedInstances", "Wares")];

    public static async Task SelectedItem_ListedTwice_SelectsTheFirst(Control stage)
    {
        var model = new Shop();
        var sword = model.Ware = model.Wares[0];
        model.Wares.Add(sword);
        var view = Open(stage, "ItemsSelected", model);
        await Frame(stage);
        await Frame(stage);
        Pressed("1, 0, 0", "Items at first");

        Buttons("All")[2].SetPressedNoSignal(true);
        Buttons("All")[2].EmitSignal(BaseButton.SignalName.Pressed);
        await Frame(stage);
        Pressed("1, 0, 0", "Items after the player picks the second");
        model.Wares.Move(0, 1);
        await Frame(stage);
        Pressed("0, 1, 0", "Items after a move");
        model.Wares.RemoveAt(1);
        await Frame(stage);
        Pressed("0, 1", "Items without the first");
        model.Ware = model.Wares[0];
        Pressed("1, 0", "Items after another selection");
        model.Ware = null;
        Pressed("0, 0", "Items without a selection");

        void Pressed(string expected, string what)
        {
            foreach (var name in new[] { "All", "InView" })
            {
                Equal(expected, string.Join(", ", Buttons(name).Select(x => x.ButtonPressed ? 1 : 0)), $"{what} in {name}");
            }
        }

        Button[] Buttons(string name) => view.GetNode(name).FindChildren("*", nameof(Button), true, false).OfType<Button>().OrderBy(x => x.GetIndex()).ToArray();
    }

    private static Task Check<T>(Control stage, string scene, Func<T, int, (string, bool)> read)
        where T : Node
    {
        var model = new Shop();
        var list = Open(stage, scene, model).GetNode<T>("List");
        Equal((("Sharp", false), ("Heavy", true)), (read(list, 0), read(list, 1)), "Items");

        model.Wares[0].IsSold = true;
        model.Wares[1].Hint = null;
        Equal((("Sharp", true), ("", true)), (read(list, 0), read(list, 1)), "Items after a change");
        model.Wares.RemoveAt(0);
        model.Wares[0].IsSold = false;
        Equal(("", false), read(list, 0), "Item after another left");
        return Task.CompletedTask;
    }
}
