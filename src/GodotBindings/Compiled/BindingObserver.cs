using System.Collections.Specialized;
using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Tracks the notifying objects traversed by one generated property path.
/// Replacing an intermediate object releases the previous branch.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public class BindingObserver : IDisposable
{
    private readonly BindingScope _scope;
    private readonly Action<BindingObserver> _refresh;
    private readonly Node? _target;
    private readonly BindingDeclaration _declaration;
    // Each object the path reads, the property or signal it reads there, or null for the items of a collection, and the handler that follows it.
    // For a signal of Godot, the handler is the action that disconnects it.
    private readonly List<(object Owner, object? Property, Delegate Handler)> _path = [];
    private int _depth;
    private bool _refreshing;
    private bool _dirty;
    private int _posted;
    private bool _disposed;
    private string? _failure;

    // Whether the last evaluation reached no value, a null one, or failed with a message.
    internal bool IsMissing { get; private set; }
    // The last object that the evaluation reached, which holds the property or the item at the end of the path.
    internal object? Owner { get; set; }
    internal bool IsNull { get; set; }
    internal string? Failure => _failure ?? ItemFailure?.Invoke();
    // Reads the failure of an item that a list shows now, or null.
    internal Func<string?>? ItemFailure { get; set; }

    // The observer ends when its target is freed, if it has one.
    internal BindingObserver(BindingScope scope, Action<BindingObserver> refresh, Node? target = null)
    {
        _scope = scope;
        _refresh = refresh;
        _target = target;
        _declaration = scope.Declaration;
    }

    // Reports a failure of this binding to Godot. The model that raised a change must not receive an error of its view.
    internal void Report(Exception error)
    {
        _failure = error.Message;
        ReportItem(error);
    }

    // Reports the failure of one item to Godot, which ItemFailure tells for as long as the item stays.
    internal void ReportItem(Exception error) => _scope.Report(_declaration, error);

    // Forgets the last failure, before trying again or once it is over.
    internal void Recover() => _failure = null;

    /// <summary>
    /// Tells that the path reaches no value: an object along it is null, an index is past the end, or a key is missing.
    /// </summary>
    public void Miss() => IsMissing = true;

    /// <summary>
    /// Observes the named property on a notifying path segment.
    /// </summary>
    /// <param name="owner">The object reached at this point of the path.</param>
    /// <param name="property">The property of the owner that the path reads next.</param>
    public void Track(object owner, string property)
    {
        Owner = owner;
        if (_disposed || owner is not (INotifyPropertyChanged or Resource) || Reached(owner, property))
        {
            return;
        }
        if (owner is INotifyPropertyChanged source)
        {
            Follow(source, property);
        }
        else
        {
            Follow((Resource)owner, property);
        }
        _depth++;
    }

    /// <summary>
    /// Observes a signal of another node, whose property the path reads.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="connect">Connects the signal and returns the matching disconnect. The same instance identifies the same signal.</param>
    public void TrackSignal(Node node, Func<Action, Action> connect)
    {
        if (_disposed || Reached(node, connect))
        {
            return;
        }
        _path.Add((node, connect, connect(Invalidate)));
        _depth++;
    }

    /// <summary>
    /// Observes the items of a collection that the path indexes, such as Members[0] or Stats[Strength].
    /// A change of its items, or of its indexer as PropertyChanged reports it with Item[], reads the path again.
    /// </summary>
    /// <param name="owner">The collection reached at this point of the path.</param>
    public void TrackItems(object owner)
    {
        Owner = owner;
        if (_disposed || owner is not (INotifyCollectionChanged or INotifyPropertyChanged) || Reached(owner, null))
        {
            return;
        }
        void Changed(object? sender, NotifyCollectionChangedEventArgs args) => Invalidate();
        void Indexed(object? sender, PropertyChangedEventArgs args)
        {
            if (string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == "Item[]")
            {
                Invalidate();
            }
        }

        if (owner is INotifyCollectionChanged collection)
        {
            collection.CollectionChanged += Changed;
            _path.Add((owner, null, (NotifyCollectionChangedEventHandler)Changed));
        }
        else
        {
            ((INotifyPropertyChanged)owner).PropertyChanged += Indexed;
            _path.Add((owner, null, (PropertyChangedEventHandler)Indexed));
        }
        _depth++;
    }

    // Whether the path already follows this segment at the current depth. A different segment releases the rest of the path.
    private bool Reached(object owner, object? property)
    {
        if (_depth < _path.Count)
        {
            var existing = _path[_depth];
            if (ReferenceEquals(existing.Owner, owner) && Equals(existing.Property, property))
            {
                _depth++;
                return true;
            }
            TrimPath(_depth);
        }
        return false;
    }

    // Subscribes to a new path segment. Apart from Track, because C# allocates the handler's captured variables on entry,
    // and Track runs on every update.
    private void Follow(INotifyPropertyChanged source, string property)
    {
        void Changed(object? sender, PropertyChangedEventArgs args)
        {
            if (string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == property)
            {
                Invalidate();
            }
        }

        source.PropertyChanged += Changed;
        _path.Add((source, property, Changed));
    }

    // A resource tells that it changed, and not which property.
    private void Follow(Resource source, string property)
    {
        // Each subscription is a delegate of its own, as Godot refuses the same one twice when a path reaches a resource again.
        void Changed()
        {
            _ = property;
            Invalidate();
        }

        source.Changed += Changed;
        _path.Add((source, property, () => source.Changed -= Changed));
    }

    // Coalesce worker notifications and evaluate the path on the Godot thread.
    internal void Invalidate()
    {
        if (!MainThread.IsCurrent)
        {
            if (Interlocked.Exchange(ref _posted, 1) == 0)
            {
                _scope.Post(() =>
                {
                    Interlocked.Exchange(ref _posted, 0);
                    Refresh();
                });
            }
            return;
        }
        Refresh();
    }

    // Re-evaluate after a reentrant notification once the current write has completed.
    private void Refresh()
    {
        if (_refreshing)
        {
            _dirty = true;
            return;
        }
        _refreshing = true;
        try
        {
            do
            {
                _dirty = false;
                _depth = 0;
                if (_target != null && !GodotObject.IsInstanceValid(_target))
                {
                    Dispose();
                }
                if (!_disposed)
                {
                    try
                    {
                        IsMissing = false;
                        IsNull = false;
                        Owner = null;
                        // First, as the refresh can report a failure that doesn't stop it.
                        Recover();
                        _refresh(this);
                        TrimPath(_depth);
                    }
                    catch (Exception error)
                    {
                        // The path keeps what it followed, so the next change tries again.
                        Report(error);
                    }
                }
            } while (_dirty && !_disposed);
        }
        finally
        {
            _refreshing = false;
        }
    }

    // Keep the unchanged path prefix subscribed across high-frequency updates.
    private void TrimPath(int length)
    {
        for (var index = _path.Count - 1; index >= length; index--)
        {
            var entry = _path[index];
            switch (entry.Handler)
            {
                case PropertyChangedEventHandler handler: ((INotifyPropertyChanged)entry.Owner).PropertyChanged -= handler; break;
                case NotifyCollectionChangedEventHandler handler: ((INotifyCollectionChanged)entry.Owner).CollectionChanged -= handler; break;
                case Action disconnect when GodotObject.IsInstanceValid((GodotObject)entry.Owner): disconnect(); break;
            }
            _path.RemoveAt(index);
        }
    }

    /// <summary>
    /// Releases the complete path and ignores queued updates.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        Owner = null;
        TrimPath(0);
    }
}
