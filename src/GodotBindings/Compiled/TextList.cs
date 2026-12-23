namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Gives the same access to the items of the Godot controls that display a list as text: OptionButton, ItemList, TabBar, and PopupMenu, also inside a MenuButton.
/// </summary>
internal class TextList
{
    private readonly Node _control;
    // Whether a menu marks its selected entry.
    private readonly bool _marks;

    /// <summary>
    /// Wraps a control that displays a list as text.
    /// </summary>
    /// <param name="control">An OptionButton, an ItemList, a TabBar, a PopupMenu or a MenuButton.</param>
    /// <param name="marks">Whether a menu marks its selected entry.</param>
    /// <exception cref="ArgumentException">The control is another type.</exception>
    internal TextList(Node control, bool marks = false)
    {
        _marks = marks;
        _control = control is MenuButton menu ? menu.GetPopup() : control is OptionButton or ItemList or TabBar or PopupMenu ? control :
            throw new ArgumentException("Display a list as text in an OptionButton, an ItemList, a TabBar, a PopupMenu or a MenuButton.", nameof(control));
    }

    /// <summary>
    /// Gets the number of items.
    /// </summary>
    internal int Count => _control switch
    {
        OptionButton x => x.ItemCount,
        ItemList x => x.ItemCount,
        PopupMenu x => x.ItemCount,
        _ => ((TabBar)_control).TabCount
    };

    /// <summary>
    /// Gets or sets the index of the selected item, or -1 for none. An ItemList that allows several selected items reports the first.
    /// </summary>
    internal int Selected
    {
        get => _control switch
        {
            OptionButton x => x.Selected,
            ItemList x => x.GetSelectedItems() is { Length: > 0 } items ? items[0] : -1,
            PopupMenu x => Marked(x),
            _ => ((TabBar)_control).CurrentTab
        };
        set
        {
            switch (_control)
            {
                case OptionButton x:
                    x.Selected = value;
                    break;
                case ItemList x when value < 0:
                    x.DeselectAll();
                    break;
                case ItemList x:
                    x.Select(value);
                    x.EnsureCurrentIsVisible();
                    break;
                case PopupMenu x:
                    for (var i = 0; i < x.ItemCount; i++)
                    {
                        x.SetItemChecked(i, i == value);
                    }
                    break;
                case TabBar x when value >= 0:
                    x.CurrentTab = value;
                    x.EnsureTabVisible(value);
                    break;
                case TabBar x:
                    // A tab bar can show no tab only when it allows it.
                    x.DeselectEnabled = true;
                    x.CurrentTab = -1;
                    break;
            }
        }
    }

    /// <summary>
    /// Removes the items written in the scene, which the list replaces.
    /// </summary>
    internal void Clear()
    {
        switch (_control)
        {
            case OptionButton x: x.Clear(); break;
            case ItemList x: x.Clear(); break;
            case PopupMenu x: x.Clear(); break;
            case TabBar x: x.ClearTabs(); break;
        }
    }

    /// <summary>
    /// Shows an item with its text and icon, adding it after the last one when the index is the count.
    /// It changes nothing that already shows.
    /// </summary>
    /// <param name="index">The index of the item.</param>
    /// <param name="text">The text of the item.</param>
    /// <param name="icon">The icon of the item, or null.</param>
    /// <param name="hasIcon">Whether the list shows icons, so that an icon of null removes the previous one.</param>
    internal void Show(int index, string text, Texture2D? icon, bool hasIcon)
    {
        switch (_control)
        {
            case OptionButton x:
                if (index == x.ItemCount)
                {
                    x.AddItem(text);
                }
                else if (x.GetItemText(index) != text)
                {
                    x.SetItemText(index, text);
                }
                if (hasIcon && x.GetItemIcon(index) != icon)
                {
                    x.SetItemIcon(index, icon);
                }
                break;
            case ItemList x:
                if (index == x.ItemCount)
                {
                    x.AddItem(text);
                }
                else if (x.GetItemText(index) != text)
                {
                    x.SetItemText(index, text);
                }
                if (hasIcon && x.GetItemIcon(index) != icon)
                {
                    x.SetItemIcon(index, icon);
                }
                break;
            case PopupMenu x:
                if (index == x.ItemCount)
                {
                    x.AddItem(text);
                    if (_marks)
                    {
                        x.SetItemAsRadioCheckable(index, true);
                    }
                }
                else if (x.GetItemText(index) != text)
                {
                    x.SetItemText(index, text);
                }
                if (hasIcon && x.GetItemIcon(index) != icon)
                {
                    x.SetItemIcon(index, icon);
                }
                break;
            case TabBar x:
                if (index == x.TabCount)
                {
                    x.AddTab(text);
                }
                else if (x.GetTabTitle(index) != text)
                {
                    x.SetTabTitle(index, text);
                }
                if (hasIcon && x.GetTabIcon(index) != icon)
                {
                    x.SetTabIcon(index, icon);
                }
                break;
        }
    }

    /// <summary>
    /// Sets whether the player can't pick an item.
    /// </summary>
    /// <param name="index">The index of the item.</param>
    /// <param name="disabled">Whether the player can't pick it.</param>
    internal void SetDisabled(int index, bool disabled)
    {
        switch (_control)
        {
            case OptionButton x when x.IsItemDisabled(index) != disabled: x.SetItemDisabled(index, disabled); break;
            case ItemList x when x.IsItemDisabled(index) != disabled: x.SetItemDisabled(index, disabled); break;
            case PopupMenu x when x.IsItemDisabled(index) != disabled: x.SetItemDisabled(index, disabled); break;
            case TabBar x when x.IsTabDisabled(index) != disabled: x.SetTabDisabled(index, disabled); break;
        }
    }

    /// <summary>
    /// Sets the tooltip of an item.
    /// </summary>
    /// <param name="index">The index of the item.</param>
    /// <param name="tooltip">The tooltip, or an empty text for none.</param>
    internal void SetTooltip(int index, string tooltip)
    {
        switch (_control)
        {
            case OptionButton x when x.GetItemTooltip(index) != tooltip: x.SetItemTooltip(index, tooltip); break;
            case ItemList x when x.GetItemTooltip(index) != tooltip: x.SetItemTooltip(index, tooltip); break;
            case PopupMenu x when x.GetItemTooltip(index) != tooltip: x.SetItemTooltip(index, tooltip); break;
            case TabBar x when x.GetTabTooltip(index) != tooltip: x.SetTabTooltip(index, tooltip); break;
        }
    }

    private static int Marked(PopupMenu menu)
    {
        for (var i = 0; i < menu.ItemCount; i++)
        {
            if (menu.IsItemChecked(i))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Removes the last item.
    /// </summary>
    internal void RemoveLast()
    {
        switch (_control)
        {
            case OptionButton x: x.RemoveItem(x.ItemCount - 1); break;
            case ItemList x: x.RemoveItem(x.ItemCount - 1); break;
            case PopupMenu x: x.RemoveItem(x.ItemCount - 1); break;
            case TabBar x: x.RemoveTab(x.TabCount - 1); break;
        }
    }

    /// <summary>
    /// Calls the action with the index of each item that the player picks, and returns the action that stops it.
    /// </summary>
    /// <param name="picked">The action to call.</param>
    internal Action OnPicked(Action<long> picked)
    {
        void Picked(long index) => picked(index);
        switch (_control)
        {
            case OptionButton x:
                x.ItemSelected += Picked;
                return () => x.ItemSelected -= Picked;
            case ItemList x:
                x.ItemSelected += Picked;
                return () => x.ItemSelected -= Picked;
            case PopupMenu x:
                x.IndexPressed += Picked;
                return () => x.IndexPressed -= Picked;
            default:
                var tabs = (TabBar)_control;
                tabs.TabSelected += Picked;
                return () => tabs.TabSelected -= Picked;
        }
    }
}
