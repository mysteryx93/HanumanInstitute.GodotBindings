namespace HanumanInstitute.GodotBindings.Compiled;

// Draws a replaceable list as MultiMesh instances.
internal class InstancesBinding<T>
{
    private readonly Func<BindingObserver, IReadOnlyList<T>?> _read;
    private readonly CurrentProjection<T, MultiMeshItemsBinding<T>> _projection;
    private BindingObserver? _observer;

    internal InstancesBinding(BindingScope scope, Node target, Func<BindingObserver, IReadOnlyList<T>?> read, IMultiMeshTemplate<T> template)
    {
        var drawsItself = target is MultiMeshInstance3D or MultiMeshInstance2D;
        if (drawsItself && template is IMultiMeshSelector<T>)
        {
            throw new ArgumentException("A selector picks among the MultiMeshes under a node. Bind the parent of the MultiMeshInstance nodes.", nameof(template));
        }
        if (!drawsItself && template is not IMultiMeshSelector<T>)
        {
            throw new ArgumentException("Draw items with a MultiMeshInstance3D or a MultiMeshInstance2D, or select among those under the node with an IMultiMeshSelector.", nameof(target));
        }
        _read = read;
        _projection = new(list => new(target, template, list, scope.Post, _observer!));
        scope.Own(_projection.Dispose);
        scope.Observe(Refresh, target);
    }

    private void Refresh(BindingObserver watch)
    {
        _observer = watch;
        var next = _read(watch);
        if (!_projection.Shows(next))
        {
            watch.ItemFailure ??= () => _projection.Value?.Failure;
            _projection.Show(next);
        }
    }
}
