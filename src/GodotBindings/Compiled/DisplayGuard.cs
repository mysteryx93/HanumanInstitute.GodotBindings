namespace HanumanInstitute.GodotBindings.Compiled;

// Marks the nodes that a binding is writing to, so the signals they emit meanwhile are echoes and not player input.
// Every kind of binding uses it, so a signal means the same for a property, a command, a list and its tabs.
internal static class DisplayGuard
{
    // Native setters can synchronously emit signals into a different binding on the same node.
    // A list, because only nested displays add to it, and every refresh checks it: hashing a node costs more.
    [ThreadStatic]
    private static List<Node>? s_displaying;

    // Marks a node until the result is disposed. Nested displays of one node keep it marked until the outer one ends.
    internal static Mark Enter(Node target)
    {
        if (IsDisplaying(target))
        {
            return default;
        }
        (s_displaying ??= []).Add(target);
        return new(target);
    }

    internal static bool IsDisplaying(Node target)
    {
        if (s_displaying is { Count: > 0 } targets)
        {
            for (var index = targets.Count - 1; index >= 0; index--)
            {
                if (ReferenceEquals(targets[index], target))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // The mark of one display, or nothing when an outer display holds it.
    internal readonly struct Mark(Node? target) : IDisposable
    {
        public void Dispose()
        {
            if (target != null)
            {
                s_displaying!.RemoveAt(s_displaying.LastIndexOf(target));
            }
        }
    }
}
