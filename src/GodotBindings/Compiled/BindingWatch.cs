using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Lists the running bindings for the debugger of the editor.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class BindingWatch
{
    /// <summary>
    /// The number of bindings that a list can hold.
    /// </summary>
    public const int Limit = 1000;

    // The sessions with their number, in the order they started. The list doesn't keep them, as a node freed before it enters the tree
    // never ends its session. An exported game keeps no list.
    private static readonly ConditionalWeakTable<BindingScope, object> s_scopes = [];
    private static long s_last;
    private static readonly bool s_isDebug = OS.IsDebugBuild();

    /// <summary>
    /// Reads the state of the bindings of the scenes in the tree, in the order they started. An exported game lists none.
    /// </summary>
    /// <returns>The first ones, up to the limit.</returns>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread.</exception>
    public static IReadOnlyList<BindingState> Read()
    {
        MainThread.Require("Read the bindings on the Godot main thread.");
        var states = new List<BindingState>();
        foreach (var scope in s_scopes.OrderBy(x => (long)x.Value).Select(x => x.Key))
        {
            foreach (var binding in scope.Bindings)
            {
                if (states.Count == Limit)
                {
                    return states;
                }
                if (binding.Read() is { } state)
                {
                    states.Add(state);
                }
            }
        }
        return states;
    }

    // Lists a session until it ends.
    internal static void Add(BindingScope scope)
    {
        if (!s_isDebug)
        {
            return;
        }
        BindingDebugger.Start();
        s_scopes.Add(scope, ++s_last);
        scope.Own(() => s_scopes.Remove(scope));
    }
}
