using System.Collections.Specialized;

namespace HanumanInstitute.GodotBindings.Compiled;

// Renders the visible range of a list of items in a scroll container: as rows that scroll vertically, as a grid
// that scrolls vertically with as many columns as fit, or as a strip that scrolls horizontally.
// Items have a fixed size, except measured rows, which take the height that each one needs.
// A retained item keeps its scene across a collection move.
internal class VirtualSceneItemsBinding<T> : ListProjection<T>
{
    private readonly ScrollContainer _scroll;
    private readonly Control _content = new()
    {
        MouseFilter = Control.MouseFilterEnum.Ignore
    };
    private readonly SceneItemTemplate<T> _template;
    // The size of each item. A width of 0 fills the width of the container, and a height of 0 its height.
    // A negative height measures each row.
    private readonly int _width;
    private readonly int _height;
    // With measured rows: the height of each item once created, or NaN until then, and the top of each item and the end of the last.
    private readonly List<float> _heights = [];
    private float[] _tops = [0];
    private bool _stale = true;
    private bool _remeasuring;
    private bool _measure;
    private int _rounds;
    private ulong _roundsFrame;
    private bool _anchoring;
    // The item to keep in view while the rows around it measure themselves, after ScrollTo.
    private (T Item, bool Set) _target;
    private List<(T Item, Control Row)> _visible = [];
    // The item to show pressed, negative for none, or null after a change of the list, until it is looked for again.
    private int? _selected;
    private readonly Action _forget;
    private float _scrollWidth;
    // The length of the list that Godot was last asked to lay out again.
    private float _extent;
    // The row that has the focus once it is out of view, which stays so that a player without a mouse can go on from it.
    private (T Item, Control Row)? _focused;
    private readonly bool _followFocus;
    private int _first = -1;
    private int _end = -1;
    private int _columns = -1;

    internal VirtualSceneItemsBinding(
        ScrollContainer scroll, SceneItemTemplate<T> template, IReadOnlyList<T> items, int width, int height,
        BindingObserver watch)
        : base(scroll, items, watch)
    {
        _scroll = scroll;
        _template = template;
        _width = width;
        _height = height;
        if (Horizontal)
        {
            _content.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        }
        else
        {
            _content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        // Without it, the focus leaves the list after the last row in view, as the next one doesn't exist yet.
        _followFocus = scroll.FollowFocus;
        scroll.FollowFocus = true;
        scroll.AddChild(_content);
        scroll.GetVScrollBar().ValueChanged += Scrolled;
        scroll.GetHScrollBar().ValueChanged += Scrolled;
        scroll.GetVScrollBar().Changed += Reach;
        scroll.GetHScrollBar().Changed += Reach;
        scroll.SortChildren += Sorted;
        scroll.Resized += Resized;
        _scrollWidth = scroll.Size.X;
        if (Measured)
        {
            // Text in another language or font can wrap to another height.
            _content.ThemeChanged += Forget;
            GodotLanguage.Changed += Forget;
            _forget = () => GodotLanguage.Changed -= Forget;
        }
        else
        {
            _forget = () => { };
        }
    }

    // Godot can lay out a list that just grew with its previous length, which leaves its end out of reach. A second layout corrects it.
    private void Sorted()
    {
        var extent = Horizontal ? _content.CustomMinimumSize.X : _content.CustomMinimumSize.Y;
        ScrollBar bar = Horizontal ? _scroll.GetHScrollBar() : _scroll.GetVScrollBar();
        if (bar.MaxValue < extent && _extent != extent)
        {
            _extent = extent;
            Callable.From(() =>
            {
                if (!IsDisposed && GodotObject.IsInstanceValid(_scroll))
                {
                    _scroll.QueueSort();
                }
            }).CallDeferred();
        }
    }

    // Another width wraps the text of measured rows again, and another size can bring the item to scroll to within reach.
    private void Resized()
    {
        var width = _scroll.Size.X;
        if (Measured && width != _scrollWidth)
        {
            Forget();
        }
        _scrollWidth = width;
        Refresh();
        Reach();
    }

    // Forgets the height of the rows out of view, which measure again once in view. Those in view report their own change.
    private void Forget()
    {
        for (var i = 0; i < _heights.Count; i++)
        {
            if (i < _first || i >= _end)
            {
                _heights[i] = float.NaN;
            }
        }
        _stale = true;
        Refresh();
    }

    // Scrolls to the pending item of a list with fixed sizes. Godot limits the scroll until it has laid out the list,
    // so a list that is not laid out yet, or just grew, tries again when its scroll bar or its size changes.
    private void Reach()
    {
        if (IsDisposed || _anchoring || Measured || !_target.Set)
        {
            return;
        }
        if (IndexOf(_target.Item) is not (var index and >= 0))
        {
            _target = default;
            return;
        }
        _anchoring = true;
        var reached = _scroll.Size.X > 0 && _scroll.Size.Y > 0 && (Horizontal ? ScrollHorizontally(index) : ScrollVertically(index / Columns * _height, (index / Columns + 1) * _height));
        _anchoring = false;
        Refresh();
        if (reached)
        {
            _target = default;
        }
    }

    // Whether the items form one row that scrolls horizontally.
    private bool Horizontal => _height == 0;

    // Whether each row takes the height it needs.
    private bool Measured => _height < 0;

    // The number of items in each row of a list or a grid: one for a list, as many as fit for a grid.
    private int Columns => Horizontal || _width == 0 ? 1 : Math.Max(1, (int)(_scroll.Size.X / _width));

    // Scrolling changes the range while the source order stays intact, and a scroll by the user ends the wait for an item to show.
    // Keeping rows in place scrolls too.
    private void Scrolled(double value)
    {
        if (!_anchoring)
        {
            _target = default;
            Refresh();
        }
    }

    // Reconcile the visible items against the current list. Measured heights follow their items.
    protected override void Apply(NotifyCollectionChangedEventArgs args)
    {
        if (Measured)
        {
            switch (args.Action)
            {
                case NotifyCollectionChangedAction.Add when args.NewStartingIndex >= 0 && args.NewStartingIndex <= _heights.Count:
                    _heights.InsertRange(args.NewStartingIndex, Unknown(args.NewItems!.Count));
                    break;
                case NotifyCollectionChangedAction.Remove when args.OldStartingIndex >= 0 && args.OldStartingIndex + args.OldItems!.Count <= _heights.Count:
                    _heights.RemoveRange(args.OldStartingIndex, args.OldItems.Count);
                    break;
                case NotifyCollectionChangedAction.Replace when args.NewStartingIndex >= 0 && args.NewStartingIndex + args.NewItems!.Count <= _heights.Count:
                    for (var i = 0; i < args.NewItems.Count; i++)
                    {
                        _heights[args.NewStartingIndex + i] = float.NaN;
                    }
                    break;
                case NotifyCollectionChangedAction.Move when args.OldStartingIndex >= 0 && args.NewStartingIndex >= 0 &&
                                                             args.OldStartingIndex + args.OldItems!.Count <= _heights.Count:
                    var moved = _heights.GetRange(args.OldStartingIndex, args.OldItems.Count);
                    _heights.RemoveRange(args.OldStartingIndex, moved.Count);
                    _heights.InsertRange(Math.Min(args.NewStartingIndex, _heights.Count), moved);
                    break;
                default:
                    _heights.Clear();
                    break;
            }
            _stale = true;
        }
        _first = -1;
        _selected = null;
        Refresh();
    }

    // A row was created or changed the height it needs, as when its text wraps again. Measures once Godot has laid out the rows,
    // once for all the rows that changed. Measuring can create more rows, which measure in turn; a frame allows a few rounds.
    private void Remeasure()
    {
        if (_remeasuring || IsDisposed)
        {
            return;
        }
        var frame = Engine.GetProcessFrames();
        _rounds = frame == _roundsFrame ? _rounds + 1 : 1;
        _roundsFrame = frame;
        if (_rounds > 16)
        {
            return;
        }
        _remeasuring = true;
        Callable.From(() =>
        {
            _remeasuring = false;
            _measure = true;
            Refresh();
        }).CallDeferred();
    }

    /// <summary>
    /// Scrolls the item into view when it is out of view.
    /// </summary>
    /// <param name="index">The index of the item in the list.</param>
    internal void ScrollTo(int index)
    {
        if (IsDisposed || index < 0 || index >= Items.Count)
        {
            return;
        }
        if (Measured)
        {
            // The rows at the destination measure themselves later, which moves it, so the item stays the target until they have.
            Layout();
            _anchoring = true;
            ScrollVertically(_tops[index], _tops[index + 1]);
            _anchoring = false;
            _target = (Items[index], true);
            Refresh();
            return;
        }
        _target = (Items[index], true);
        Reach();
    }

    // Scrolls the least to show an item of a strip, and tells whether it shows.
    private bool ScrollHorizontally(int index)
    {
        var left = index * _width;
        if (left < _scroll.ScrollHorizontal)
        {
            _scroll.ScrollHorizontal = left;
        }
        else if (left + _width > _scroll.ScrollHorizontal + _scroll.Size.X)
        {
            _scroll.ScrollHorizontal = (int)Math.Ceiling(left + _width - _scroll.Size.X);
        }
        return left >= _scroll.ScrollHorizontal && (left + _width <= _scroll.ScrollHorizontal + _scroll.Size.X + 1 || _width > _scroll.Size.X);
    }

    // Scrolls the least to show a range of the list, and tells whether it shows.
    private bool ScrollVertically(float top, float bottom)
    {
        var scroll = _scroll.ScrollVertical;
        if (top < scroll)
        {
            _scroll.ScrollVertical = (int)top;
        }
        else if (bottom > scroll + _scroll.Size.Y)
        {
            _scroll.ScrollVertical = (int)Math.Ceiling(bottom - _scroll.Size.Y);
        }
        return top >= _scroll.ScrollVertical && (bottom <= _scroll.ScrollVertical + _scroll.Size.Y + 1 || bottom - top > _scroll.Size.Y);
    }

    // Keep one extra row for a partially visible end, reusing only matching items.
    private void Refresh()
    {
        if (IsDisposed)
        {
            return;
        }
        DropFreed();
        if (Measured)
        {
            RefreshMeasured();
            return;
        }
        var columns = Columns;
        int first, end;
        if (Horizontal)
        {
            _content.CustomMinimumSize = new((float)Items.Count * _width, 0);
            first = Math.Min(_scroll.ScrollHorizontal / _width, Items.Count);
            end = Math.Min(Items.Count, first + (int)Math.Ceiling(_scroll.Size.X / _width) + 1);
        }
        else
        {
            var rows = (Items.Count + columns - 1) / columns;
            _content.CustomMinimumSize = new(0, (float)rows * _height);
            var firstRow = _scroll.ScrollVertical / _height;
            first = Math.Min(firstRow * columns, Items.Count);
            end = Math.Min(Items.Count, (firstRow + (int)Math.Ceiling(_scroll.Size.Y / _height) + 1) * columns);
        }
        if (first == _first && end == _end && columns == _columns)
        {
            return;
        }
        Realize(first, end);
        _columns = columns;
        for (var i = 0; i < _visible.Count; i++)
        {
            Place(_visible[i].Row, first + i, columns);
        }
        if (_focused is { } focused)
        {
            Place(focused.Row, IndexOf(focused.Item), columns);
        }
    }

    // Creates the rows in view and places them under one another. A new row takes the estimated height until it measures itself,
    // after Godot has laid it out at the width of the list, as its text wraps to that width.
    // The row at the top of the view stays in place when the rows above it change height, unless an item to scroll to is pending.
    private void RefreshMeasured()
    {
        var scrolled = _scroll.ScrollVertical;
        var top = _visible.FindIndex(x => x.Row.OffsetTop <= scrolled && x.Row.OffsetBottom > scrolled);
        var anchor = top >= 0 ? (_visible[top].Item, Offset: scrolled - _visible[top].Row.OffsetTop) : default;
        if (_heights.Count != Items.Count)
        {
            _heights.Clear();
            _heights.AddRange(Unknown(Items.Count));
            _stale = true;
        }
        var measured = false;
        if (_measure)
        {
            _measure = false;
            for (var i = 0; i < _visible.Count && _first + i < _heights.Count; i++)
            {
                var height = _visible[i].Row.GetCombinedMinimumSize().Y;
                if (float.IsNaN(_heights[_first + i]) || Math.Abs(_heights[_first + i] - height) >= .5f)
                {
                    _heights[_first + i] = height;
                    measured = _stale = true;
                }
            }
            if (!measured)
            {
                _target = default;
            }
        }
        if (_stale)
        {
            Layout();
            _anchoring = true;
            if (_target.Set && IndexOf(_target.Item) is var target and >= 0)
            {
                ScrollVertically(_tops[target], _tops[target + 1]);
            }
            else if (top >= 0 && IndexOf(anchor.Item) is var index and >= 0)
            {
                _scroll.ScrollVertical = (int)Math.Round(_tops[index] + anchor.Offset);
            }
            _anchoring = false;
        }
        var scroll = _scroll.ScrollVertical;
        var first = Math.Min(Find(scroll), Items.Count);
        var end = Math.Min(Items.Count, Find(scroll + _scroll.Size.Y) + 2);
        if (first == _first && end == _end && !_stale)
        {
            return;
        }
        _stale = false;
        var added = Realize(first, end);
        for (var i = 0; i < _visible.Count; i++)
        {
            PlaceMeasured(_visible[i].Row, first + i);
        }
        if (_focused is { } focused)
        {
            PlaceMeasured(focused.Row, IndexOf(focused.Item));
        }
        if (added || measured)
        {
            Remeasure();
        }
    }

    private void PlaceMeasured(Control row, int index)
    {
        row.AnchorRight = 1;
        row.OffsetLeft = row.OffsetRight = 0;
        row.OffsetTop = _tops[index];
        row.OffsetBottom = _tops[index + 1];
    }

    // Finds the top of each row. A row not created yet counts at the average height of those measured,
    // or at the height of the view before any is measured, so that the first pass creates only a row or two.
    private void Layout()
    {
        float total = 0;
        var measured = 0;
        foreach (var height in _heights)
        {
            if (!float.IsNaN(height))
            {
                total += height;
                measured++;
            }
        }
        var estimate = measured > 0 ? total / measured : Math.Max(1, _scroll.Size.Y);
        if (_tops.Length != _heights.Count + 1)
        {
            _tops = new float[_heights.Count + 1];
        }
        for (var i = 0; i < _heights.Count; i++)
        {
            _tops[i + 1] = _tops[i] + (float.IsNaN(_heights[i]) ? estimate : _heights[i]);
        }
        _content.CustomMinimumSize = new(0, _tops[^1]);
    }

    // The heights of rows not measured yet.
    private static float[] Unknown(int count)
    {
        var heights = new float[count];
        Array.Fill(heights, float.NaN);
        return heights;
    }

    // Finds the row at a height: the last one whose top is at or above it.
    private int Find(float y)
    {
        int low = 0, high = _tops.Length - 1;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (_tops[middle] <= y)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }
        return low;
    }

    // Finds an item, near the rows in view first, as it is usually still there.
    private int IndexOf(T item)
    {
        var start = Math.Clamp(_first, 0, Math.Max(0, Items.Count - 1));
        for (var distance = 0; distance < Items.Count; distance++)
        {
            foreach (var i in (ReadOnlySpan<int>)[start - distance, start + distance])
            {
                if (i >= 0 && i < Items.Count && SameItem<T>.Comparer.Equals(Items[i], item))
                {
                    return i;
                }
            }
            if (start - distance < 0 && start + distance >= Items.Count)
            {
                break;
            }
        }
        return -1;
    }

    // Shows the row in view of the selected item pressed.
    internal override void Select(int index)
    {
        _selected = index;
        ShowPressed();
    }

    private void ShowPressed()
    {
        if (_selected is not { } selected || _first < 0)
        {
            return;
        }
        for (var i = 0; i < _visible.Count; i++)
        {
            Press(_visible[i].Row, _first + i == selected);
        }
        if (_focused is { } focused)
        {
            Press(focused.Row, selected >= 0 && selected < Items.Count && SameItem<T>.Comparer.Equals(Items[selected], focused.Item));
        }

        static void Press(Control row, bool pressed)
        {
            if (row is BaseButton button && GodotObject.IsInstanceValid(button))
            {
                button.SetPressedNoSignal(pressed);
            }
        }
    }

    // Creates the items of a range, reusing the rows of items still in it, in list order, and tells whether it created any.
    // Measured rows report when their height changes.
    private bool Realize(int first, int end)
    {
        // Read first, as an item that can't be read must not leave rows that nothing holds.
        var items = new T[end - first];
        for (var i = first; i < end; i++)
        {
            items[i - first] = Items[i];
        }
        var remaining = new List<(T Item, Control Row)>(_visible);
        if (_focused is { } focused)
        {
            remaining.Add(focused);
            _focused = null;
        }
        var next = new List<(T Item, Control Row)>(end - first);
        var added = new List<Control>();
        foreach (var item in items)
        {
            var index = remaining.FindIndex(x => SameItem<T>.Comparer.Equals(x.Item, item));
            var row = index < 0 ? _template.Add<Control>(_content, item, Watch) : remaining[index].Row;
            if (index < 0)
            {
                added.Add(row);
                if (Measured)
                {
                    row.MinimumSizeChanged += Remeasure;
                }
            }
            else
            {
                remaining.RemoveAt(index);
            }
            next.Add((item, row));
        }
        _visible = next;
        _first = first;
        _end = end;
        for (var i = 0; i < next.Count; i++)
        {
            if (next[i].Row.GetIndex() != i)
            {
                _content.MoveChild(next[i].Row, i);
            }
        }
        foreach (var entry in remaining)
        {
            if (HasFocus(entry.Row) && IndexOf(entry.Item) >= 0)
            {
                _focused = entry;
                continue;
            }
            if (Measured)
            {
                entry.Row.MinimumSizeChanged -= Remeasure;
            }
            _content.RemoveChild(entry.Row);
            entry.Row.QueueFree();
        }
        ShowPressed();
        return added.Count > 0;
    }

    // Forgets the rows that the game freed on its own, so that their items get new ones.
    private void DropFreed()
    {
        if (_focused is { } focused && !GodotObject.IsInstanceValid(focused.Row))
        {
            _focused = null;
        }
        if (_visible.RemoveAll(static x => !GodotObject.IsInstanceValid(x.Row)) > 0)
        {
            // The rows left no longer follow one another, so they can't be matched with their heights until they are placed again.
            _first = _end = -1;
            _measure = false;
            _stale = true;
        }
    }

    private static bool HasFocus(Control row) =>
        row.IsInsideTree() && row.GetViewport().GuiGetFocusOwner() is { } owner && (owner == row || row.IsAncestorOf(owner));

    // Places an item in its cell. An item fills the width of a list and the height of a strip.
    private void Place(Control row, int index, int columns)
    {
        if (Horizontal)
        {
            row.AnchorBottom = 1;
            row.OffsetTop = row.OffsetBottom = 0;
            row.OffsetLeft = (float)index * _width;
            row.OffsetRight = row.OffsetLeft + _width;
        }
        else if (_width == 0)
        {
            row.AnchorRight = 1;
            row.OffsetLeft = row.OffsetRight = 0;
            row.OffsetTop = (float)index * _height;
            row.OffsetBottom = row.OffsetTop + _height;
        }
        else
        {
            row.OffsetLeft = (float)(index % columns) * _width;
            row.OffsetRight = row.OffsetLeft + _width;
            row.OffsetTop = (float)(index / columns) * _height;
            row.OffsetBottom = row.OffsetTop + _height;
        }
    }

    protected override void Release()
    {
        _forget();
        if (!GodotObject.IsInstanceValid(_scroll))
        {
            return;
        }
        _scroll.FollowFocus = _followFocus;
        _scroll.GetVScrollBar().ValueChanged -= Scrolled;
        _scroll.GetHScrollBar().ValueChanged -= Scrolled;
        _scroll.GetVScrollBar().Changed -= Reach;
        _scroll.GetHScrollBar().Changed -= Reach;
        _scroll.SortChildren -= Sorted;
        _scroll.Resized -= Resized;
        _visible.Clear();
        _focused = null;
        if (GodotObject.IsInstanceValid(_content))
        {
            _scroll.RemoveChild(_content);
            _content.QueueFree();
        }
    }
}
