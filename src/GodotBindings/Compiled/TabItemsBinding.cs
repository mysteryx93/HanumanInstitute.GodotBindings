namespace HanumanInstitute.GodotBindings.Compiled;

// Shows a replaceable list as the pages of a TabContainer, after the pages written in the scene.
// The tab of each page shows the text and icon of its item, and the current tab follows the selection both ways.
internal class TabItemsBinding<T, TContext>
{
    private readonly TabContainer _tabs;
    private readonly Func<BindingObserver, IReadOnlyList<T>?> _read;
    private readonly Func<BindingObserver, TContext>? _context;
    private readonly Func<BindingObserver, T, object?>? _itemText;
    private readonly Func<BindingObserver, T, Texture2D?>? _itemIcon;
    private readonly Func<BindingObserver, object?>? _selected;
    private readonly ItemKey<T> _key;
    private readonly Action<T>? _selectItem;
    private readonly Func<BindingObserver, T, string?>? _itemTooltip;
    private readonly Func<BindingObserver, T, bool>? _itemDisabled;
    private readonly SceneItemTemplate<T> _template;
    private readonly FollowedList<T> _source;
    private TContext? _parent;
    private readonly CurrentProjection<T, SceneItemsBinding<T>> _pages;
    private BindingObserver? _observer;

    internal TabItemsBinding(
        BindingScope scope, TabContainer tabs, PackedScene? scene, Func<BindingObserver, IReadOnlyList<T>?> read, Func<BindingObserver, TContext>? context,
        Action<Node, T>? bind, Func<BindingObserver, T, object?>? itemText, Func<BindingObserver, T, Texture2D?>? itemIcon,
        Func<BindingObserver, object?>? selected, Func<BindingObserver, T, object?>? itemValue, Action<T>? selectItem,
        Func<BindingObserver, T, string?>? itemTooltip, Func<BindingObserver, T, bool>? itemDisabled)
    {
        _tabs = tabs;
        _read = read;
        _context = context;
        _itemText = itemText;
        _itemIcon = itemIcon;
        _selected = selected;
        _key = new(itemValue);
        _selectItem = selectItem;
        _itemTooltip = itemTooltip;
        _itemDisabled = itemDisabled;
        _source = new(() => _observer?.Invalidate());
        // New pages receive the parent context current when they are created. The tab, not a button, selects a page.
        _template = new(scene, null, bind, page =>
        {
            if (page is not Control)
            {
                throw new InvalidOperationException($"'{page.SceneFilePath}' requires a Control root to be a page.");
            }
            SceneItemTemplate<T>.GiveContext(page, _parent);
        });
        _pages = new(list => new(tabs, _template, list, _observer!));
        tabs.TabChanged += Picked;
        scope.Own(tabs, () => tabs.TabChanged -= Picked);
        scope.Own(() =>
        {
            _source.Follow(null);
            _pages.Dispose();
        });
        scope.Localize(scope.Observe(Refresh, tabs));
    }

    // Selects the item of the tab that the player picks. Godot also reports a tab that the binding shows.
    private void Picked(long tab)
    {
        if (DisplayGuard.IsDisplaying(_tabs) || _pages.Value is not { } pages || _source.Items is not { } source)
        {
            return;
        }
        var page = _tabs.GetTabControl((int)tab);
        for (var i = 0; _selectItem != null && i < pages.Rows.Count && i < source.Count; i++)
        {
            if (pages.Rows[i] == page)
            {
                _selectItem(source[i]);
                break;
            }
        }
        // Godot shows the picked tab even if the model keeps its current selection.
        _observer?.Invalidate();
    }

    private void Refresh(BindingObserver watch)
    {
        _observer = watch;
        var next = _read(watch);
        var parent = _context == null ? default : _context(watch);
        var current = _selected?.Invoke(watch);
        using (DisplayGuard.Enter(_tabs))
        {
            if (!_pages.Shows(next) || !SameItem<TContext?>.Comparer.Equals(_parent, parent))
            {
                watch.ItemFailure ??= () => _template.Failure;
                _parent = parent;
                // The pages follow a change of the list first, as they subscribe first.
                _source.Follow(null);
                _pages.Show(next);
                _source.Follow(next);
            }
            Show(watch, next, current);
        }
    }

    // Shows the text and icon of each tab, and the tab of the selected value.
    private void Show(BindingObserver watch, IReadOnlyList<T>? items, object? current)
    {
        var currentTab = -1;
        for (var i = 0; i < _pages.Value?.Rows.Count; i++)
        {
            // An empty node holds the place of a page that failed, and has no tab.
            if (_pages.Value.Rows[i] is not Control page || !GodotObject.IsInstanceValid(page))
            {
                continue;
            }
            if (i >= items!.Count)
            {
                break;
            }
            var item = items[i];
            var tab = _tabs.GetTabIdxFromControl(page);
            if (_itemText != null)
            {
                _tabs.SetTabTitle(tab, BindingText.Show(_itemText(watch, item)) ?? "");
            }
            if (_itemIcon != null)
            {
                _tabs.SetTabIcon(tab, _itemIcon(watch, item));
            }
            if (_itemTooltip != null)
            {
                _tabs.SetTabTooltip(tab, _itemTooltip(watch, item) ?? "");
            }
            if (_itemDisabled != null)
            {
                _tabs.SetTabDisabled(tab, _itemDisabled(watch, item));
            }
            // Read each value, so the binding follows the path of every item.
            var matches = _key.Matches(watch, current, item);
            if (_selected != null && currentTab < 0 && matches)
            {
                currentTab = tab;
            }
        }
        if (currentTab >= 0 && _tabs.CurrentTab != currentTab)
        {
            _tabs.CurrentTab = currentTab;
        }
    }
}
