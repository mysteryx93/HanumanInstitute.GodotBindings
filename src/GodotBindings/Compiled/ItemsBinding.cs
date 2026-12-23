using System.Windows.Input;

namespace HanumanInstitute.GodotBindings.Compiled;

// Shows a replaceable list with item scenes, all of them or only those in view, which then scrolls to the selected item.
internal class ItemsBinding<T, TContext>
{
    private readonly Func<BindingObserver, IReadOnlyList<T>?> _read;
    private readonly Func<BindingObserver, TContext>? _context;
    private readonly Func<BindingObserver, object?>? _selected;
    private readonly ItemKey<T> _key;
    private readonly SceneItemTemplate<T> _template;
    private TContext? _parent;
    private readonly CurrentProjection<T, ListProjection<T>> _rows;
    private readonly bool _isVirtual;
    // Whether a row is a button that shows the selection.
    private readonly bool _isPressed;
    private BindingObserver? _observer;
    // Follows the selection, or null.
    private BindingObserver? _selection;
    private bool _searching;
    // The selected item that the list last scrolled to.
    private (T Item, object? Selected, bool Set) _shown;

    internal ItemsBinding(
        BindingScope scope, Node container, PackedScene? scene, Func<BindingObserver, IReadOnlyList<T>?> read, Func<BindingObserver, ICommand?>? itemCommand,
        int rowHeight, int itemWidth, Func<BindingObserver, TContext>? context, Action<Node, T>? bind, Func<BindingObserver, object?>? selected,
        Func<BindingObserver, T, object?>? itemValue, Action<T>? selectItem)
    {
        _read = read;
        _context = context;
        _selected = selected;
        _key = new(itemValue);
        _isVirtual = rowHeight != 0 || itemWidth > 0;
        _isPressed = selected != null && (itemCommand != null || selectItem != null);
        // New rows receive the parent context current when they are created.
        // Godot toggles a pressed row, so the selection shows again even if the model keeps its current one.
        _template = new(
            scene, itemCommand, bind, row => SceneItemTemplate<T>.GiveContext(row, _parent), selectItem, _isPressed ? () => _selection?.Invalidate() : null);
        _rows = new(list => _isVirtual
            ? new VirtualSceneItemsBinding<T>((ScrollContainer)container, _template, list, itemWidth, rowHeight, _observer!) { Applied = ListChanged }
            : new SceneItemsBinding<T>(container, _template, list, _observer!) { Applied = ListChanged });
        scope.Own(_rows.Dispose);
        scope.Observe(Refresh, container);
        if (selected != null && (_isVirtual || _isPressed))
        {
            _selection = scope.Observe(ShowSelected, container);
        }
    }

    private void Refresh(BindingObserver watch)
    {
        _observer = watch;
        var next = _read(watch);
        var parent = _context == null ? default : _context(watch);
        if (_rows.Shows(next) && SameItem<TContext?>.Comparer.Equals(_parent, parent))
        {
            return;
        }
        watch.ItemFailure ??= () => _template.Failure;
        _parent = parent;
        _rows.Show(next);
        _shown = default;
        _selection?.Invalidate();
    }

    // Another item can be the selected one after a change of the list. In a list of items in view, which can be long,
    // one search follows all the changes of a frame.
    private void ListChanged()
    {
        if (!_isVirtual)
        {
            _selection?.Invalidate();
        }
        else if (_selection != null && !_searching)
        {
            _searching = true;
            Callable.From(() =>
            {
                _searching = false;
                _selection.Invalidate();
            }).CallDeferred();
        }
    }

    // Shows the first item that matches as the selected one.
    // A virtual list scrolls to it when it is another one than before, or when it arrives in the list.
    // The player can scroll away from it: a change of the list that keeps it doesn't scroll back.
    // The search follows the keys it reads, as an item can become the selected one.
    private void ShowSelected(BindingObserver watch)
    {
        var selected = _selected!(watch);
        for (var i = 0; _rows.Value is { } rows && i < _rows.List!.Count; i++)
        {
            var item = _rows.List[i];
            if (!_key.Matches(watch, selected, item))
            {
                continue;
            }
            Press(i);
            if (rows is VirtualSceneItemsBinding<T> list &&
                (!_shown.Set || !EqualityComparer<T>.Default.Equals(_shown.Item, item) || !Equals(_shown.Selected, selected)))
            {
                _shown = (item, selected, true);
                list.ScrollTo(i);
            }
            return;
        }
        Press(-1);
        _shown = default;
    }

    private void Press(int index)
    {
        if (_isPressed)
        {
            _rows.Value?.Select(index);
        }
    }
}
