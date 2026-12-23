namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Identifies the Godot main thread for scene and binding operations.
/// </summary>
public static class MainThread
{
    // Whether this thread is the main thread: 0 until asked, then 1 for the main thread and 2 for any other.
    // A thread never changes role, and bindings ask on every notification, so each thread asks the engine once.
    [ThreadStatic]
    private static int t_role;

    /// <summary>
    /// Gets whether the caller runs on the Godot main thread.
    /// </summary>
    public static bool IsCurrent
    {
        get
        {
            if (t_role == 0)
            {
                t_role = OS.GetThreadCallerId() == OS.GetMainThreadId() ? 1 : 2;
            }
            return t_role == 1;
        }
    }

    /// <summary>
    /// Requires the caller to run on the Godot main thread.
    /// </summary>
    /// <param name="message">The exception message to use when called off the main thread.</param>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread.</exception>
    public static void Require(string message)
    {
        if (!IsCurrent)
        {
            throw new InvalidOperationException(message);
        }
    }

    /// <summary>
    /// Gets the current synchronization context for a caller on the Godot main thread.
    /// </summary>
    /// <param name="message">The exception message to use when the context is unavailable.</param>
    /// <returns>The current synchronization context.</returns>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread or has no synchronization context.</exception>
    public static SynchronizationContext RequireContext(string message) =>
        IsCurrent && SynchronizationContext.Current is { } context ? context :
        throw new InvalidOperationException(message);
}
