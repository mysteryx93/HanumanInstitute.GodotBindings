using System.Collections.Specialized;
using System.Linq;

namespace HanumanInstitute.GodotBindings.Compiled;

// Displays an observable list as item scenes inside a Godot node: a Container lays them out, any other node holds them in list order.
// Move notifications reorder the existing nodes and preserve their local state.
internal class SceneItemsBinding<T> : ListProjection<T>
{
    private readonly Node _container;
    private readonly SceneItemTemplate<T> _template;
    private readonly List<Node> _rows = [];

    // The item scenes, in the order of their items.
    internal IReadOnlyList<Node> Rows => _rows;

    internal SceneItemsBinding(Node container, SceneItemTemplate<T> template, IReadOnlyList<T> source, BindingObserver watch)
        : base(container, source, watch)
    {
        _container = container;
        _template = template;
    }

    // Shows a row pressed while its item is selected.
    internal override void Select(int index)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            if (_rows[i] is BaseButton row && GodotObject.IsInstanceValid(row))
            {
                row.SetPressedNoSignal(i == index);
            }
        }
    }

    // Removes the item scenes.
    protected override void Release() => RemoveRows(0, _rows.Count);

    // Maps collection changes onto the corresponding Godot children.
    // Unknown positions and resets require a fresh projection of the source.
    protected override void Apply(NotifyCollectionChangedEventArgs change)
    {
        switch (change.Action)
        {
            case NotifyCollectionChangedAction.Add when change.NewStartingIndex >= 0:
                InsertRows(change.NewStartingIndex, change.NewItems!.Count);
                break;
            case NotifyCollectionChangedAction.Remove when change.OldStartingIndex >= 0:
                RemoveRows(change.OldStartingIndex, change.OldItems!.Count);
                break;
            case NotifyCollectionChangedAction.Move when change.OldStartingIndex >= 0 && change.NewStartingIndex >= 0:
                MoveRows(change.OldStartingIndex, change.NewStartingIndex, change.OldItems!.Count);
                break;
            case NotifyCollectionChangedAction.Replace when change.OldStartingIndex >= 0 && change.NewStartingIndex >= 0:
                RemoveRows(change.OldStartingIndex, change.OldItems!.Count);
                InsertRows(change.NewStartingIndex, change.NewItems!.Count);
                break;
            default:
                RemoveRows(0, _rows.Count);
                InsertRows(0, Items.Count);
                break;
        }
    }

    // Attach a bound item to the scene tree at its position in the list.
    private void InsertRows(int start, int count)
    {
        for (var index = start; index < start + count; index++)
        {
            var followingRow = _rows.Skip(index).FirstOrDefault(IsHeld);
            var row = _template.Add<Node>(_container, Items[index], Watch);
            _rows.Insert(index, row);
            if (followingRow != null)
            {
                _container.MoveChild(row, followingRow.GetIndex());
            }
        }
    }

    // Detach removed rows so they no longer occupy layout space.
    private void RemoveRows(int start, int count)
    {
        for (var index = start + count - 1; index >= start; index--)
        {
            var row = _rows[index];
            _rows.RemoveAt(index);
            if (IsHeld(row))
            {
                _container.RemoveChild(row);
            }
            if (GodotObject.IsInstanceValid(row))
            {
                row.QueueFree();
            }
        }
    }

    // Whether a row is still in the container. The game can free or move one on its own.
    private bool IsHeld(Node row) => GodotObject.IsInstanceValid(row) && row.GetParent() == _container;

    // Reorder the affected range without recreating rows or rebinding item identity.
    private void MoveRows(int oldIndex, int newIndex, int count)
    {
        var first = Math.Min(oldIndex, newIndex);
        var last = Math.Max(oldIndex, newIndex) + count;
        var held = _rows.GetRange(first, last - first).Where(IsHeld).Select(x => x.GetIndex()).Order().ToArray();
        var moved = _rows.GetRange(oldIndex, count);
        _rows.RemoveRange(oldIndex, count);
        _rows.InsertRange(newIndex, moved);
        var position = 0;
        foreach (var row in _rows.GetRange(first, last - first).Where(IsHeld))
        {
            var childIndex = held[position++];
            if (row.GetIndex() != childIndex)
            {
                _container.MoveChild(row, childIndex);
            }
        }
    }
}
