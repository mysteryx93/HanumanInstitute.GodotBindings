namespace HanumanInstitute.GodotBindings.Compiled;

// Waits for a node that left the tree to return, and binds it again once. Cancelling releases the action, which holds the model.
internal class BindingReturn
{
    private readonly Node _node;
    private Action? _resume;

    internal BindingReturn(Node node, Action resume)
    {
        _node = node;
        _resume = resume;
        node.TreeEntered += Entered;
    }

    internal void Cancel()
    {
        if (_resume == null)
        {
            return;
        }
        _resume = null;
        if (GodotObject.IsInstanceValid(_node))
        {
            _node.TreeEntered -= Entered;
        }
    }

    // The children enter the tree after their parent, so the new session starts once the tree has settled.
    private void Entered() => Callable.From(Resume).CallDeferred();

    // The node can leave again before this runs, and then waits for its next return.
    private void Resume()
    {
        if (_resume is { } resume && GodotObject.IsInstanceValid(_node) && _node.IsInsideTree())
        {
            Cancel();
            resume();
        }
    }
}
