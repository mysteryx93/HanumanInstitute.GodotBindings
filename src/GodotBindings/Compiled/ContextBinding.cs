namespace HanumanInstitute.GodotBindings.Compiled;

// Binds a child node to the model that a path currently reaches. Another model replaces its binding, and null releases it.
internal class ContextBinding<T>
    where T : class
{
    private readonly BindingScope _scope;
    private readonly Func<BindingObserver, T?> _read;
    private readonly Func<T, BindingScope> _bind;
    // The model is recorded once its binding starts, so a binding that fails to start is retried when the path next changes.
    private T? _model;
    private BindingScope? _active;

    internal ContextBinding(BindingScope scope, Node child, Func<BindingObserver, T?> read, Func<T, BindingScope> bind)
    {
        _scope = scope;
        _read = read;
        _bind = bind;
        scope.Claim(child, "context");
        scope.Own(() => _active?.End());
        scope.Observe(Refresh, child);
    }

    private void Refresh(BindingObserver watch)
    {
        var model = _read(watch);
        if (ReferenceEquals(_model, model))
        {
            return;
        }
        _active?.End();
        _active = null;
        _model = null;
        if (model != null)
        {
            Start(model);
        }
        _model = model;
    }

    // The child can leave the tree without its parent, such as when the game removes it and adds it back,
    // and binds again on its return while this session still follows the same model.
    private void Start(T model)
    {
        var scope = _active = _bind(model);
        scope.ResumeOnReturn(() =>
        {
            if (!_scope.IsDisposed && ReferenceEquals(_active, scope))
            {
                Start(model);
            }
        });
    }
}
