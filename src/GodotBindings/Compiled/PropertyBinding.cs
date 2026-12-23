namespace HanumanInstitute.GodotBindings.Compiled;

// Synchronizes one property of a node with the model value a path currently reaches.
internal class PropertyBinding<T>
{
    private readonly BindingScope _scope;
    private readonly Node _target;
    private readonly BindingMode _mode;
    private readonly Func<BindingObserver, T> _read;
    private readonly Func<T, bool> _display;
    private readonly Action? _missing;
    private readonly Action? _write;
    private readonly bool _reconcile;
    private BindingObserver? _path;
    // While the player types, the node keeps the draft and not the value the model accepted.
    private bool _drafting;
    // An edit that waits to be written, or null when each edit is written at once.
    private readonly PendingEdit? _pending;
    // The value that a waiting edit replaces, and the object that holds it. Another one drops the edit.
    private T? _shown;
    private object? _owner;

    internal PropertyBinding(
        BindingScope scope, Node target, BindingMode mode, Func<BindingObserver, T> read, Func<T, bool> display,
        Action? write, Func<Action, Action>? listen, bool reconcile, bool localized, Action? missing, Func<Action, Action>? draft, int delay)
    {
        _scope = scope;
        _target = target;
        _mode = mode;
        _read = read;
        _display = display;
        _missing = missing;
        _write = write;
        _reconcile = reconcile || mode != BindingMode.TwoWay;
        // An edit that is due is written before leaving the control shows the accepted value.
        _pending = draft == null ? null : new(scope, target, draft, delay, Write, ShowAccepted);
        if (listen != null)
        {
            scope.Own(target, listen(Edited));
        }
        if (!_reconcile)
        {
            ListenToCommit();
        }
        var observer = scope.Observe(Refresh, target, mode == BindingMode.OneTime);
        if (localized && mode is BindingMode.OneWay or BindingMode.TwoWay)
        {
            scope.Localize(observer);
        }
    }

    private void Edited()
    {
        if (_scope.IsDisposed || DisplayGuard.IsDisplaying(_target))
        {
            return;
        }
        _pending?.Drop();
        Write();
    }

    // Writes an edit of the player. A text that doesn't convert is not an error, and any other failure is reported.
    // The node then shows the value the model kept.
    private void Write()
    {
        _drafting = !_reconcile;
        _path?.Recover();
        Exception? failure = null;
        var isReplaced = false;
        try
        {
            isReplaced = IsReplaced();
            if (!isReplaced)
            {
                _write!();
            }
        }
        catch (Exception error) when (error is FormatException or OverflowException)
        {
            // The text is not a value of the model, or its converter refused it.
        }
        catch (Exception error)
        {
            failure = error;
        }
        finally
        {
            _drafting = false;
        }
        if (isReplaced || _reconcile && _mode == BindingMode.TwoWay)
        {
            _path?.Invalidate();
        }
        // Reported last, as showing the accepted value succeeds and would clear it.
        if (failure != null)
        {
            _path?.Report(failure);
        }
    }

    // Whether the path reaches another object than the one that the player edited, before the binding shows it,
    // such as when a change from another thread waits for the main thread.
    private bool IsReplaced()
    {
        if (_pending == null || _mode != BindingMode.TwoWay)
        {
            return false;
        }
        var watch = _scope.Untracked;
        _read(watch);
        var owner = watch.Owner;
        watch.Owner = null;
        return !ReferenceEquals(owner, _owner);
    }

    // Shows the value of the model in place of an edit that isn't written.
    private void ShowAccepted() => _path?.Invalidate();

    // Shows the accepted value once the player is done typing. Only a control has focus to lose, so another node commits on submit alone.
    private void ListenToCommit()
    {
        void Submitted(string _) => ShowAccepted();
        if (_target is Control control)
        {
            control.FocusExited += ShowAccepted;
            _scope.Own(_target, () => control.FocusExited -= ShowAccepted);
        }
        if (_target is LineEdit edit)
        {
            edit.TextSubmitted += Submitted;
            _scope.Own(_target, () => edit.TextSubmitted -= Submitted);
        }
    }

    private void Refresh(BindingObserver observer)
    {
        _path = observer;
        var value = _read(observer);
        if (_mode == BindingMode.OneWayToSource)
        {
            _write!();
            return;
        }
        if (_drafting)
        {
            _shown = value;
            _owner = observer.Owner;
            return;
        }
        if (_pending != null)
        {
            // A change of the language or of another property leaves the edit.
            if (_pending.IsWaiting && ReferenceEquals(observer.Owner, _owner) && EqualityComparer<T>.Default.Equals(value, _shown))
            {
                return;
            }
            _pending.Drop();
            _shown = value;
            _owner = observer.Owner;
        }
        using (DisplayGuard.Enter(_target))
        {
            if (observer.IsMissing && _missing != null)
            {
                _missing();
            }
            else
            {
                observer.IsNull = !_display(value);
            }
        }
    }
}
