using System.Collections.Specialized;

namespace HanumanInstitute.GodotBindings.Compiled;

// Shows a list on a node and follows its changes. The code that changes the list never receives a failure of the view:
// a change that fails is reported and the next one shows the whole list again, and a node that was freed ends the projection.
internal abstract class ListProjection<T>(Node target, IReadOnlyList<T> items, BindingObserver watch) : IDisposable
{
    private static readonly NotifyCollectionChangedEventArgs s_reset = new(NotifyCollectionChangedAction.Reset);
    private INotifyCollectionChanged? _notifications;
    // Whether a change failed, so that the nodes may not match the list.
    private bool _outdated;

    protected IReadOnlyList<T> Items { get; } = items;

    // The binding of the list, which reports failures.
    protected BindingObserver Watch { get; } = watch;

    protected bool IsDisposed { get; private set; }

    // Whether the last display failed, and the next change shows the whole list again.
    internal bool IsOutdated => _outdated;

    // Runs after each change of the list.
    internal Action? Applied { get; init; }

    // Shows one item as the selected one, or none for a negative index, on nodes that can tell.
    internal virtual void Select(int index) { }

    // Shows the list and follows it. A failure is reported, and the next change tries again.
    internal void Start()
    {
        Show(s_reset);
        _notifications = Items as INotifyCollectionChanged;
        if (_notifications != null)
        {
            _notifications.CollectionChanged += Changed;
        }
    }

    // Applies a change of the list. A reset shows the whole list again.
    protected abstract void Apply(NotifyCollectionChangedEventArgs change);

    // Releases what the projection holds. The node can already be freed.
    protected abstract void Release();

    // Stops following the list and releases the nodes.
    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }
        IsDisposed = true;
        if (_notifications != null)
        {
            _notifications.CollectionChanged -= Changed;
        }
        using (DisplayGuard.Enter(target))
        {
            Release();
        }
    }

    // A list change off the main thread is a mistake of the caller, which receives it.
    private void Changed(object? sender, NotifyCollectionChangedEventArgs change)
    {
        MainThread.Require("Apply collection mutations on the Godot main thread.");
        if (IsDisposed)
        {
            return;
        }
        var recovers = _outdated;
        Show(recovers ? s_reset : change);
        if (recovers && !_outdated)
        {
            Watch.Recover();
        }
        if (!IsDisposed)
        {
            Applied?.Invoke();
        }
    }

    private void Show(NotifyCollectionChangedEventArgs change)
    {
        try
        {
            if (!GodotObject.IsInstanceValid(target))
            {
                Dispose();
                return;
            }
            using (DisplayGuard.Enter(target))
            {
                Apply(change);
            }
            _outdated = false;
        }
        catch (Exception error)
        {
            _outdated = true;
            Watch.Report(error);
        }
    }
}
