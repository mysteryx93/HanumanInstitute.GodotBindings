using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Compiled;

// Shows the validation errors of a property, one per line, as the object that declares it reports them.
internal class ErrorsBinding
{
    private readonly Func<BindingObserver, object?> _owner;
    private readonly string _property;
    private readonly Action<string?> _display;
    private BindingObserver? _observer;
    private INotifyDataErrorInfo? _current;

    internal ErrorsBinding(BindingScope scope, Node target, Func<BindingObserver, object?> owner, string property, Action<string?> display)
    {
        _owner = owner;
        _property = property;
        _display = display;
        scope.Own(() => Follow(null));
        scope.Observe(Refresh, target);
    }

    private void Refresh(BindingObserver watch)
    {
        _observer = watch;
        Follow(_owner(watch) as INotifyDataErrorInfo);
        _display(Read());
    }

    private void Follow(INotifyDataErrorInfo? next)
    {
        if (ReferenceEquals(next, _current))
        {
            return;
        }
        if (_current != null)
        {
            _current.ErrorsChanged -= Changed;
        }
        _current = next;
        if (_current != null)
        {
            _current.ErrorsChanged += Changed;
        }
    }

    private void Changed(object? sender, DataErrorsChangedEventArgs args)
    {
        if (string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == _property)
        {
            _observer?.Invalidate();
        }
    }

    // The errors, or null when there are none.
    private string? Read()
    {
        if (_current?.HasErrors != true)
        {
            return null;
        }
        var lines = new List<string>();
        foreach (var error in _current.GetErrors(_property))
        {
            if (error?.ToString() is { Length: > 0 } line)
            {
                lines.Add(line);
            }
        }
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }
}
