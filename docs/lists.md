# Lists

Set `data_items` on a container to create a scene for each item of a list. The type of the item is the model of that scene.

```ini
[node name="Slots" type="GridContainer" parent="."]
metadata/data_items = "Items | res://ItemSlotView.tscn | SelectedItem=SelectedItem"
```

Without a scene path, each item uses the scene of its own type, so a list can mix several kinds:

```ini
metadata/data_items = "Quests"
```

The list can be any `IReadOnlyList<T>`. It updates when the list implements `INotifyCollectionChanged`, such as `ObservableCollection<T>`. Change it on the main thread.

A container lays out the item scenes. Any other node, such as a `Node3D`, holds them as children in list order.

## Selection

**SelectedItem**: The property that holds the selected item.

**ItemValuePath**: The property of the item to compare with `SelectedItem`, instead of the item itself.

**ItemCommand**: The command to run with the pressed item. Pressing an item then no longer sets `SelectedItem`, so the command must set it.

To be pressed, an item needs a button. When the root of the item scene isn't one, the item goes into an `ItemButton`, which takes its size. Style it with the `ItemButton` type in your theme. Clicks pass through the controls of the item scene, except those that stop the mouse, such as a nested button.

When the selected item leaves the list, nothing shows as selected and `SelectedItem` keeps its value, so the model chooses the next one.

## Long lists

Set `data_items` on a `ScrollContainer`, with the size of the items, to create only the visible ones.

**RowHeight**: The height of each row. With `Auto`, each row takes the height it needs, as when text wraps, and rows not created yet count at the average height.

**ItemWidth**: The width of each item. With `RowHeight`, the items form a grid with as many columns as fit. Alone, they form a strip that scrolls horizontally.

```ini
[node name="Log" type="ScrollContainer" parent="."]
metadata/data_items = "Messages | res://MessageView.tscn | RowHeight=32"
```

The selected item scrolls into view when the selection changes. The arrow keys and a gamepad move through the whole list.

For thousands of entities in the world, use [MultiMesh instances](real-time.md#multimesh-instances).

## Drop-downs, item lists and menus

An `OptionButton`, an `ItemList`, a `TabBar`, a `PopupMenu` or a `MenuButton` displays each item as text, without an item scene. It requires `SelectedItem`, or `ItemCommand` on a menu.

```ini
[node name="Language" type="OptionButton" parent="."]
metadata/data_items = "Languages | SelectedItem=Language | ItemTextPath=Name"

[node name="Recent" type="MenuButton" parent="."]
metadata/data_items = "RecentFiles | ItemTextPath=Name | ItemCommand=OpenCommand"
```

**ItemTextPath**: The property of the item to display, instead of the item itself.

**ItemIconPath**: The `Texture2D` property to show as its icon.

**ItemTooltipPath**: The property to show as its tooltip.

**ItemDisabledPath**: The `bool` property that tells whether the player can't pick it.

**SelectedItems**: On an `ItemList`, in place of `SelectedItem`: a list of the selected items, which the binding fills as the player selects. With `ItemValuePath`, it holds their values.

On a menu, `ItemCommand` also disables the entries it can't run with. The binding fills the whole menu; for a menu with fixed entries, bind a submenu.

## Tab pages

On a `TabContainer`, each item scene is a page, after the pages written in the scene. Its root must be a `Control`. The current tab follows `SelectedItem` both ways.

```ini
[node name="Documents" type="TabContainer" parent="."]
metadata/data_items = "Documents | res://DocumentView.tscn | SelectedItem=CurrentDocument | ItemTextPath=Title"
```

The options for the text, icon, tooltip and disabled state of an item apply to its tab. Without `ItemTextPath`, a tab shows the name of its page.

When no item matches `SelectedItem`, Godot still shows a tab, without selecting it in the model.

## Items and their list

An item scene can bind to the model that holds its list with `parent`.

A script on the root of the item scene can receive it by implementing `ISceneItemContext<T>`. **ContextPath** passes another object instead.
