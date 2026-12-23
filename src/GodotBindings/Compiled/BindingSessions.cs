using System.Runtime.CompilerServices;

namespace HanumanInstitute.GodotBindings.Compiled;

// Gives each node one binding session at a time: starts it, replaces it, keeps its place while the node is out of the tree, and ends it.
internal static class BindingSessions
{
    private static readonly ConditionalWeakTable<Node, Session> s_sessions = new();

    // A session has a scope, or waits for its node to return to the tree.
    private record Session(BindingScope? Scope, bool IsHosted, BindingReturn? Return = null);

    // Starts a session. A hosted session belongs to the dialog host or to the parent scene. An embedded session replaces the previous one.
    // The request is checked before the previous session ends.
    internal static BindingScope Start(Node root, bool hosted)
    {
        MainThread.RequireContext(BindingScope.OffThread);
        if (s_sessions.TryGetValue(root, out var previous))
        {
            if (previous.IsHosted)
            {
                throw new InvalidOperationException("The parent already owns this scene's binding.");
            }
            if (previous.Scope is { IsDisposed: true })
            {
                throw new InvalidOperationException($"{root.Name} is releasing its model. Bind the next one after OnModelUnbound returns.");
            }
            previous.Return?.Cancel();
            previous.Scope?.Dispose();
            s_sessions.Remove(root);
        }
        var scope = new BindingScope(root, true);
        s_sessions.Add(root, new(scope, hosted));
        scope.Own(() => s_sessions.Remove(root));
        return scope;
    }

    // Ends the session of a node for good, or its wait to return to the tree. Nothing happens without a session.
    internal static void End(Node root)
    {
        MainThread.RequireContext(BindingScope.OffThread);
        if (!s_sessions.TryGetValue(root, out var session))
        {
            return;
        }
        if (session.IsHosted)
        {
            throw new InvalidOperationException("The parent owns this scene's binding.");
        }
        session.Return?.Cancel();
        session.Scope?.End();
        s_sessions.Remove(root);
    }

    // Keeps the place of an ended session until its node returns. Another session, or an explicit end, cancels the wait.
    internal static void Suspend(Node root, BindingReturn wait) => s_sessions.AddOrUpdate(root, new(null, false, wait));
}
