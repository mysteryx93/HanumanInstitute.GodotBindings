using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;

namespace HanumanInstitute.GodotBindings.Compiled;

// Shows a replaceable list as the text items of an OptionButton, an ItemList or a TabBar, in place of the ones written in the scene.
// The selection is the item of one value, or every item whose value a collection contains.
internal class TextItemsBinding<T>
{
    private readonly BindingScope _scope;
    private readonly Node _control;
    private readonly TextList _list;
    private readonly Func<BindingObserver, IReadOnlyList<T>?> _read;
    private readonly Func<BindingObserver, T, object?>? _itemText;
    private readonly Func<BindingObserver, T, Texture2D?>? _itemIcon;
    private readonly Func<BindingObserver, object?>? _selected;
    private readonly ItemKey<T> _key;
    private readonly Action<T>? _selectItem;
    private readonly Func<BindingObserver, IList?>? _selectedItems;
    private readonly Func<BindingObserver, ICommand?>? _itemCommand;
    private readonly Func<BindingObserver, T, string?>? _itemTooltip;
    private readonly Func<BindingObserver, T, bool>? _itemDisabled;
    private readonly FollowedList<T> _source;
    // The item that each entry shows. A display that fails leaves entries of a previous list, which must do nothing.
    private readonly List<T> _shown = [];
    private ICommand? _command;
    private IList? _selection;
    private BindingObserver? _observer;

    internal TextItemsBinding(
        BindingScope scope, Node control, Func<BindingObserver, IReadOnlyList<T>?> read, Func<BindingObserver, T, object?>? itemText,
        Func<BindingObserver, T, Texture2D?>? itemIcon, Func<BindingObserver, object?>? selected,
        Func<BindingObserver, T, object?>? itemValue, Action<T>? selectItem, Func<BindingObserver, IList?>? selectedItems,
        Func<BindingObserver, ICommand?>? itemCommand, Func<BindingObserver, T, string?>? itemTooltip, Func<BindingObserver, T, bool>? itemDisabled)
    {
        _scope = scope;
        _control = control;
        _list = new(control, selected != null);
        _read = read;
        _itemText = itemText;
        _itemIcon = itemIcon;
        _selected = selected;
        _key = new(itemValue);
        _selectItem = selectItem;
        _selectedItems = selectedItems;
        _source = new(() => _observer?.Invalidate());
        _itemCommand = itemCommand;
        _itemTooltip = itemTooltip;
        _itemDisabled = itemDisabled;
        using (DisplayGuard.Enter(control))
        {
            _list.Clear();
        }
        if (selectedItems != null && control is ItemList multiple)
        {
            multiple.SelectMode = ItemList.SelectModeEnum.Multi;
            multiple.MultiSelected += MultiPicked;
            scope.Own(control, () => multiple.MultiSelected -= MultiPicked);
        }
        else
        {
            scope.Own(control, _list.OnPicked(Picked));
        }
        scope.Own(() =>
        {
            _source.Follow(null);
            Follow(null);
        });
        scope.Localize(scope.Observe(Refresh, control));
    }

    // Selects the item that the player picks. Godot also reports an item that the binding shows.
    private void Picked(long index)
    {
        if (DisplayGuard.IsDisplaying(_control))
        {
            return;
        }
        if (TryGetItem(index, out var item))
        {
            _selectItem?.Invoke(item);
            if (_command?.CanExecute(item) == true)
            {
                _command.Execute(item);
            }
        }
        // Godot shows the picked item even if the model keeps its current selection.
        _observer?.Invalidate();
    }

    // Adds an item to the selection of an ItemList, or removes one.
    private void MultiPicked(long index, bool picked)
    {
        if (DisplayGuard.IsDisplaying(_control) || _selection == null)
        {
            return;
        }
        if (!TryGetItem(index, out var item))
        {
            _observer?.Invalidate();
            return;
        }
        var value = _key.Read(_scope.Untracked, item);
        if (picked && !_selection.Contains(value))
        {
            _selection.Add(value);
        }
        else if (!picked)
        {
            _selection.Remove(value);
        }
        _observer?.Invalidate();
    }

    // Gets the item of an entry, if the entry shows the one that the list has there now.
    private bool TryGetItem(long index, [MaybeNullWhen(false)] out T item)
    {
        item = default;
        if (_source.Items is not { } source || index < 0 || index >= source.Count || index >= _shown.Count)
        {
            return false;
        }
        item = source[(int)index];
        return SameItem<T>.Comparer.Equals(item, _shown[(int)index]);
    }

    private void Refresh(BindingObserver watch)
    {
        _observer = watch;
        var items = _read(watch);
        _source.Follow(items);
        // A command that fails to read must not run on an item of the new list.
        Follow(null);
        Follow(_itemCommand?.Invoke(watch));
        var current = _selected?.Invoke(watch);
        _selection = _selectedItems?.Invoke(watch);
        if (_selection != null)
        {
            watch.TrackItems(_selection);
        }
        using (DisplayGuard.Enter(_control))
        {
            Show(watch, items, current);
        }
    }

    private void Show(BindingObserver watch, IReadOnlyList<T>? items, object? current)
    {
        var count = items?.Count ?? 0;
        var index = -1;
        for (var i = 0; i < count; i++)
        {
            var item = items![i];
            var text = BindingText.Show(_itemText == null ? item : _itemText(watch, item)) ?? "";
            _list.Show(i, text, _itemIcon?.Invoke(watch, item), _itemIcon != null);
            if (_itemTooltip != null)
            {
                _list.SetTooltip(i, _itemTooltip(watch, item) ?? "");
            }
            if (_itemCommand != null || _itemDisabled != null)
            {
                // Read the item first, so the binding follows it even while the command refuses it.
                _list.SetDisabled(i, _itemDisabled?.Invoke(watch, item) == true || _command?.CanExecute(item) == false);
            }
            if (i < _shown.Count)
            {
                _shown[i] = item;
            }
            else
            {
                _shown.Add(item);
            }
            // Read each value, so the binding follows the path of every item.
            var value = _key.Read(watch, item);
            if (_selection != null)
            {
                ShowPicked((ItemList)_control, i, _selection.Contains(value));
            }
            else if (index < 0 && Equals(current, value))
            {
                index = i;
            }
        }
        while (_list.Count > count) { _list.RemoveLast(); }
        _shown.RemoveRange(count, _shown.Count - count);
        if (_selected != null && _list.Selected != index)
        {
            _list.Selected = index;
        }
    }

    // Follows whether the command of a menu can run with each item.
    private void Follow(ICommand? next)
    {
        if (_command != null)
        {
            _command.CanExecuteChanged -= AvailabilityChanged;
        }
        _command = next;
        if (next != null)
        {
            next.CanExecuteChanged += AvailabilityChanged;
        }
    }

    private void AvailabilityChanged(object? sender, EventArgs args) => _observer?.Invalidate();

    private static void ShowPicked(ItemList list, int index, bool picked)
    {
        if (list.IsSelected(index) == picked)
        {
            return;
        }
        if (picked)
        {
            list.Select(index, false);
        }
        else
        {
            list.Deselect(index);
        }
    }
}
