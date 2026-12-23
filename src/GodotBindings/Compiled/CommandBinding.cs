using System.Windows.Input;

namespace HanumanInstitute.GodotBindings.Compiled;

// Runs the command a path currently reaches when a signal occurs, and reports its availability to a button.
internal class CommandBinding
{
    private readonly BindingScope _scope;
    private readonly Func<BindingObserver, ICommand?> _read;
    private readonly Func<BindingObserver, object?>? _parameter;
    private readonly ButtonAvailability? _availability;
    private readonly Node _target;
    private BindingObserver? _observer;
    private ICommand? _command;
    private object? _argument;
    // Whether the command, its parameter or its availability could not be read. It must not run on a value that is out of date.
    private bool _failed;

    internal CommandBinding(
        BindingScope scope, Func<BindingObserver, ICommand?> read, Func<BindingObserver, object?>? parameter,
        Func<Action<object?>, Action> listen, BaseButton? button, Node target)
    {
        _scope = scope;
        _read = read;
        _parameter = parameter;
        _target = target;
        _availability = button == null ? null : ButtonAvailability.For(button);
        scope.Own(target, listen(Invoke));
        scope.Own(() =>
        {
            Follow(null);
            _availability?.RemoveCommand(this);
        });
        scope.Observe(Refresh, target);
    }

    // Ignores a signal that the display of a model value emits.
    private void Invoke(object? payload)
    {
        if (_scope.IsDisposed || _failed || DisplayGuard.IsDisplaying(_target))
        {
            return;
        }
        var command = _command;
        var value = _parameter == null ? payload : _argument;
        if (command?.CanExecute(value) == true)
        {
            command.Execute(value);
        }
    }

    private void Refresh(BindingObserver watch)
    {
        _observer = watch;
        _failed = true;
        try
        {
            var next = _read(watch);
            watch.IsNull = next == null;
            // A command whose parameter or availability fails is still followed, so that its next change tries again.
            Follow(next);
            _argument = _parameter?.Invoke(watch);
            // Without a command, the button stays enabled, as on other platforms.
            _availability?.SetCommand(this, next == null || next.CanExecute(_argument));
            _failed = false;
        }
        finally
        {
            if (_failed)
            {
                _availability?.SetCommand(this, false);
            }
        }
    }

    private void Follow(ICommand? next)
    {
        if (ReferenceEquals(_command, next))
        {
            return;
        }
        if (_availability != null && _command != null)
        {
            _command.CanExecuteChanged -= Changed;
        }
        _command = next;
        if (_availability != null && _command != null)
        {
            _command.CanExecuteChanged += Changed;
        }
    }

    private void Changed(object? sender, EventArgs args) => _observer?.Invalidate();
}
