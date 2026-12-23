using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;

namespace HanumanInstitute.GodotBindings.Compiled;

// Draws an observable list as the instances of one MultiMesh, or of the child MultiMeshes that a selector picks per item, without a node per item.
// Changes mark items, and the marked items are written into one buffer per MultiMesh that goes to the engine once, after the current callback.
// Removing an item moves the last instance of its MultiMesh into its place: the order of instances does not change the drawing.
// With physics interpolation, each upload also carries the previous values of every instance, so the engine blends them between ticks
// even though instances change places.
internal class MultiMeshItemsBinding<T> : ListProjection<T>
{
    private readonly Node _target;
    private readonly IMultiMeshTemplate<T> _template;
    private readonly IMultiMeshSelector<T>? _selector;
    private readonly Action<Action> _post;
    private readonly Callable _flush;
    // The items in list order, the items to write at the next flush, and the MultiMeshes that draw them.
    private readonly List<Slot> _slots = [];
    private List<Slot> _marked = [];
    // The items being written. An item that changes meanwhile, such as from its template, waits for the next frame.
    private List<Slot> _batch = [];
    private bool _flushing;
    private readonly Group? _single;
    private readonly Dictionary<string, Group> _groups = [];
    private bool _scheduled;
    // The items that changed on other threads, and 1 while a callback to mark them is pending.
    private readonly System.Collections.Concurrent.ConcurrentQueue<Slot> _waiting = new();
    private int _draining;

    // Item notifications from another thread mark the item on the main thread.
    internal MultiMeshItemsBinding(Node target, IMultiMeshTemplate<T> template, IReadOnlyList<T> source, Action<Action> post, BindingObserver watch)
        : base(target, source, watch)
    {
        _target = target;
        _template = template;
        _post = post;
        _flush = Callable.From(Flush);
        if (target is MultiMeshInstance3D or MultiMeshInstance2D)
        {
            _single = new(target);
        }
        else
        {
            _selector = (IMultiMeshSelector<T>)template;
            // The binding owns every MultiMesh it may draw with, so those without items show none.
            foreach (var child in target.GetChildren())
            {
                if (child is MultiMeshInstance3D or MultiMeshInstance2D)
                {
                    _groups.Add(child.Name, new(child));
                }
            }
        }
    }

    // The failure of a MultiMesh or an item that isn't drawn now, or null.
    internal string? Failure =>
        _single?.Error ?? _groups.Values.FirstOrDefault(x => x.Error != null)?.Error ?? _slots.Find(x => x.Error != null)?.Error;

    // An item, the MultiMesh that draws it and its instance there, and whether it must be written, or first reset when new.
    private class Slot(T item)
    {
        public T Item { get; } = item;
        public Group? Group { get; set; }
        public int Index { get; set; } = -1;
        public bool Marked { get; set; }
        public bool New { get; set; }
        // Whether the template failed to write it, so it is hidden and starts again as a new one.
        public bool Failed { get; set; }
        // Why it isn't drawn since it was last written, or null.
        public string? Error { get; set; }
        public bool Removed { get; set; }
        public PropertyChangedEventHandler? Changed { get; set; }
        // 1 while a change from another thread waits for the main thread.
        public int Waiting;
    }

    // Stops following the items, and removes the instances.
    protected override void Release()
    {
        foreach (var slot in _slots)
        {
            Unfollow(slot);
        }
        _slots.Clear();
        _single?.Clear();
        foreach (var group in _groups.Values)
        {
            group.Clear();
        }
    }

    protected override void Apply(NotifyCollectionChangedEventArgs change)
    {
        switch (change.Action)
        {
            case NotifyCollectionChangedAction.Add when change.NewStartingIndex >= 0:
                Insert(change.NewStartingIndex, change.NewItems!.Count);
                break;
            case NotifyCollectionChangedAction.Remove when change.OldStartingIndex >= 0:
                Remove(change.OldStartingIndex, change.OldItems!.Count);
                break;
            case NotifyCollectionChangedAction.Move when change.OldStartingIndex >= 0 && change.NewStartingIndex >= 0:
                // The list order is kept to find removed items. The instances stay where they are.
                var moved = _slots.GetRange(change.OldStartingIndex, change.OldItems!.Count);
                _slots.RemoveRange(change.OldStartingIndex, moved.Count);
                _slots.InsertRange(change.NewStartingIndex, moved);
                break;
            case NotifyCollectionChangedAction.Replace when change.OldStartingIndex >= 0 && change.NewStartingIndex >= 0:
                Remove(change.OldStartingIndex, change.OldItems!.Count);
                Insert(change.NewStartingIndex, change.NewItems!.Count);
                break;
            default:
                Remove(0, _slots.Count);
                Insert(0, Items.Count);
                break;
        }
    }

    // Follows each new item. It gets its instance at the next flush.
    private void Insert(int start, int count)
    {
        for (var index = start; index < start + count; index++)
        {
            var slot = new Slot(Items[index]);
            _slots.Insert(index, slot);
            if (slot.Item is INotifyPropertyChanged notifying)
            {
                slot.Changed = (_, _) =>
                {
                    if (MainThread.IsCurrent)
                    {
                        Mark(slot);
                    }
                    else
                    {
                        Queue(slot);
                    }
                };
                notifying.PropertyChanged += slot.Changed;
            }
            Mark(slot);
        }
    }

    // Releases the instance of each removed item. The first flush takes over the MultiMesh, even for an empty list.
    private void Remove(int start, int count)
    {
        for (var index = start + count - 1; index >= start; index--)
        {
            var slot = _slots[index];
            _slots.RemoveAt(index);
            Unfollow(slot);
            slot.Removed = true;
            slot.Group?.Remove(slot);
        }
        Schedule();
    }

    private static void Unfollow(Slot slot)
    {
        if (slot.Changed != null)
        {
            ((INotifyPropertyChanged)slot.Item!).PropertyChanged -= slot.Changed;
            slot.Changed = null;
        }
    }

    // Marks an item from another thread. An item waits once, and one callback marks every waiting item on the main thread.
    private void Queue(Slot slot)
    {
        if (Interlocked.Exchange(ref slot.Waiting, 1) != 0)
        {
            return;
        }
        _waiting.Enqueue(slot);
        if (Interlocked.Exchange(ref _draining, 1) == 0)
        {
            _post(Drain);
        }
    }

    // Marks the items that changed on other threads.
    private void Drain()
    {
        Interlocked.Exchange(ref _draining, 0);
        while (_waiting.TryDequeue(out var slot))
        {
            Interlocked.Exchange(ref slot.Waiting, 0);
            Mark(slot);
        }
    }

    // Marks an item to write once, at the next flush.
    private void Mark(Slot slot)
    {
        if (IsDisposed || slot.Removed)
        {
            return;
        }
        if (!slot.Marked)
        {
            slot.Marked = true;
            _marked.Add(slot);
        }
        Schedule();
    }

    private void Schedule()
    {
        if (_scheduled || IsDisposed)
        {
            return;
        }
        _scheduled = true;
        // Godot runs a deferred call made by a deferred call in the same frame, so an item that changes each time it is written would never end.
        if (_flushing)
        {
            _target.GetTree()?.Connect(SceneTree.SignalName.ProcessFrame, _flush, (uint)GodotObject.ConnectFlags.OneShot);
        }
        else
        {
            _flush.CallDeferred();
        }
    }

    // Places the marked items in the MultiMesh that draws them, writes them, and sends each changed buffer to the engine.
    private void Flush()
    {
        _scheduled = false;
        if (IsDisposed)
        {
            return;
        }
        if (!GodotObject.IsInstanceValid(_target))
        {
            Dispose();
            return;
        }
        (_batch, _marked) = (_marked, _batch);
        _flushing = true;
        try
        {
            WriteBatch();
        }
        finally
        {
            _batch.Clear();
            _flushing = false;
        }
    }

    // Application code picks and writes each item, and can change items or the list meanwhile.
    // An item or a MultiMesh that fails is reported, and the others still draw.
    private void WriteBatch()
    {
        foreach (var slot in _batch)
        {
            slot.Marked = false;
            slot.Error = null;
            try
            {
                if (!slot.Removed && Select(slot) is var group && !slot.Removed && !ReferenceEquals(group, slot.Group))
                {
                    slot.Group?.Remove(slot);
                    group?.Add(slot);
                }
            }
            catch (Exception error)
            {
                slot.Error = error.Message;
                Watch.ReportItem(error);
            }
        }
        if (_single != null)
        {
            Prepare(_single);
        }
        foreach (var group in _groups.Values)
        {
            Prepare(group);
        }
        foreach (var slot in _batch)
        {
            try
            {
                slot.Group?.Write(slot, _template);
            }
            catch (Exception error)
            {
                slot.Error = error.Message;
                Watch.ReportItem(error);
            }
        }
        if (IsDisposed)
        {
            return;
        }
        _single?.Upload();
        foreach (var group in _groups.Values)
        {
            group.Upload();
        }
    }

    // Reads the format of a MultiMesh. A new MultiMesh or format rewrites the instances that did not change either.
    private void Prepare(Group group)
    {
        group.Error = null;
        try
        {
            if (group.Prepare())
            {
                group.AddNew(_batch);
            }
        }
        catch (Exception error)
        {
            group.Error = error.Message;
            Watch.ReportItem(error);
        }
    }

    // The MultiMesh that draws an item: the bound one, or the child the selector names.
    private Group? Select(Slot slot)
    {
        if (_single != null)
        {
            return _single;
        }
        if (_selector!.Select(slot.Item) is not { } name)
        {
            return null;
        }
        if (!_groups.TryGetValue(name, out var group))
        {
            var child = _target.GetNodeOrNull(name);
            if (child is not (MultiMeshInstance3D or MultiMeshInstance2D))
            {
                throw new InvalidOperationException($"'{_target.Name}' has no MultiMeshInstance3D or MultiMeshInstance2D child named '{name}'.");
            }
            _groups.Add(name, group = new(child));
        }
        return group;
    }

    // The instances of one MultiMesh and their buffer. The instance count grows to fit and never shrinks.
    private class Group(Node node)
    {
        private Slot[] _instances = new Slot[16];
        private int _count;
        private MultiMesh? _mesh;
        private MultiMesh.TransformFormatEnum _format;
        private bool _colors, _customData;
        private int _stride, _capacity;
        private float[] _buffer = [];
        // The instance that a template is writing, which reaches the buffer once complete.
        private float[] _draft = [];
        // The values of each instance before the current flush, for physics interpolation.
        private float[] _previous = [];
        private bool _interpolated;
        // A new group takes over its MultiMesh at the first upload, even without instances.
        private bool _changed = true;

        // Why the MultiMesh can't draw since the last flush, or null.
        public string? Error { get; set; }

        public void Add(Slot slot)
        {
            if (_count == _instances.Length)
            {
                Array.Resize(ref _instances, _count * 2);
            }
            slot.Group = this;
            slot.Index = _count;
            slot.New = true;
            _instances[_count++] = slot;
            _changed = true;
        }

        // Moves the last instance into the place of the removed one.
        public void Remove(Slot slot)
        {
            var last = _instances[--_count];
            if (!ReferenceEquals(last, slot))
            {
                // A new instance is not in the buffer yet; it is written in its new place.
                if (!last.New)
                {
                    Array.Copy(_buffer, last.Index * _stride, _buffer, slot.Index * _stride, _stride);
                }
                last.Index = slot.Index;
                _instances[slot.Index] = last;
            }
            _instances[_count] = null!;
            slot.Group = null;
            slot.Index = -1;
            _changed = true;
        }

        // Reads the format of the MultiMesh and makes room for every instance.
        // Tells whether every instance must be written, for a new MultiMesh or format. The engine requires a buffer of exactly the instance count.
        public bool Prepare()
        {
            if (!GodotObject.IsInstanceValid(node))
            {
                return false;
            }
            var mesh = (node as MultiMeshInstance3D)?.Multimesh ?? (node as MultiMeshInstance2D)?.Multimesh ??
                       throw new InvalidOperationException($"Assign a MultiMesh to '{node.Name}' to draw its items.");
            var format = mesh.TransformFormat;
            var colors = mesh.UseColors;
            var customData = mesh.UseCustomData;
            var rewrite = !ReferenceEquals(mesh, _mesh) || format != _format || colors != _colors || customData != _customData;
            if (rewrite)
            {
                _mesh = mesh;
                _format = format;
                _colors = colors;
                _customData = customData;
                _stride = MultiMeshInstanceWriter.GetStride(format, colors, customData);
                _draft = new float[_stride];
            }
            _interpolated = node.IsPhysicsInterpolatedAndEnabled();
            if (rewrite || _count > _capacity)
            {
                // Workaround for https://github.com/godotengine/godot/issues/126648: use 0 once fixed.
                _capacity = _count == 0 ? Empty(node) : Math.Max(_count, Math.Max(64, rewrite ? 0 : _capacity * 2));
                mesh.InstanceCount = _capacity;
                Array.Resize(ref _buffer, _capacity * _stride);
                _changed = true;
            }
            if (_interpolated && _previous.Length != _buffer.Length)
            {
                Array.Resize(ref _previous, _buffer.Length);
            }
            if (rewrite)
            {
                for (var index = 0; index < _count; index++)
                {
                    _instances[index].New = true;
                }
            }
            // The engine blends from what it shows now. A moved instance carries its own values, and a new one starts where it is.
            if (_interpolated)
            {
                Array.Copy(_buffer, _previous, _count * _stride);
            }
            return rewrite;
        }

        // Adds the instances still to write, which a new MultiMesh or format requires, to the items that changed.
        public void AddNew(List<Slot> batch)
        {
            var known = new HashSet<Slot>(batch);
            for (var index = 0; index < _count; index++)
            {
                if (_instances[index] is { New: true } slot && known.Add(slot))
                {
                    batch.Add(slot);
                }
            }
        }

        public void Write(Slot slot, IMultiMeshTemplate<T> template)
        {
            if (_mesh == null)
            {
                return;
            }
            var instance = new MultiMeshInstanceWriter(_draft, _format, _colors, _customData);
            var added = slot.New || slot.Failed;
            if (added)
            {
                instance.Reset();
            }
            else
            {
                _buffer.AsSpan(slot.Index * _stride, _stride).CopyTo(_draft);
            }
            try
            {
                template.Write(slot.Item, instance);
                slot.Failed = false;
            }
            catch when (added && ReferenceEquals(slot.Group, this))
            {
                // Zeros hide the instance, which has no earlier values to keep.
                slot.Failed = true;
                Array.Clear(_draft);
                Store(slot, true);
                throw;
            }
            // The template can remove the item it writes.
            if (ReferenceEquals(slot.Group, this))
            {
                Store(slot, added);
            }
        }

        // Copies the written instance to its place, which another item can take while the template runs.
        private void Store(Slot slot, bool added)
        {
            var place = slot.Index * _stride;
            if (place + _stride > _buffer.Length)
            {
                return;
            }
            slot.New = false;
            _draft.CopyTo(_buffer, place);
            if (added && _interpolated)
            {
                _draft.CopyTo(_previous, place);
            }
            _changed = true;
        }

        // Sends the buffer to the engine when an instance changed.
        public void Upload()
        {
            if (!_changed || _mesh == null || !GodotObject.IsInstanceValid(node))
            {
                return;
            }
            _changed = false;
            _mesh.VisibleInstanceCount = _count;
            if (_capacity == 0)
            {
                return;
            }
            if (_interpolated)
            {
                RenderingServer.MultimeshSetBufferInterpolated(_mesh.GetRid(), _buffer, _previous);
            }
            else
            {
                RenderingServer.MultimeshSetBuffer(_mesh.GetRid(), _buffer);
            }
        }

        // Removes the instances when the binding ends.
        public void Clear()
        {
            if (_mesh != null && GodotObject.IsInstanceValid(_mesh))
            {
                // Workaround for https://github.com/godotengine/godot/issues/126648: use 0 once fixed.
                _mesh.InstanceCount = Empty(node);
                _mesh.VisibleInstanceCount = 0;
            }
        }

        // The instance count of a MultiMesh without items. Godot keeps interpolating a MultiMesh for a tick after its last change,
        // and reports errors each frame if it has no buffer left, so an interpolated MultiMesh keeps one hidden instance.
        // The engine writes its blended buffer on each frame (update_interpolation_frame in servers/rendering/storage/mesh_storage.cpp),
        // and the Vulkan renderers free that buffer when the instance count drops to 0.
        // Workaround for https://github.com/godotengine/godot/issues/126648: once fixed, delete this method and use 0 at its two callers.
        private static int Empty(Node node) => GodotObject.IsInstanceValid(node) && node.IsPhysicsInterpolatedAndEnabled() ? 1 : 0;
    }
}
