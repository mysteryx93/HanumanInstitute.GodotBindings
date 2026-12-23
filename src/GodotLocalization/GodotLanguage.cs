namespace HanumanInstitute.GodotLocalization;

/// <summary>
/// Switches the language of the game, and tells when texts must be shown again.
/// </summary>
public static class GodotLanguage
{
    private static readonly List<Action> s_listeners = [];
    private static LanguageWatcher? s_watcher;
    // The last culture that Set chose, and the one that the running code has seen. Like the current culture of .NET,
    // the latter stays with a task or an async method that started before, and shows that its current culture is out of date.
    private static ChosenCulture? s_chosen;
    private static readonly AsyncLocal<ChosenCulture?> s_seen = new();

    /// <summary>
    /// Occurs on the main thread after the locale of Godot changes, and when Refresh is called.
    /// An object that lives shorter than the game must unsubscribe.
    /// </summary>
    public static event Action Changed
    {
        add
        {
            Watch();
            s_listeners.Add(value);
        }
        remove => s_listeners.Remove(value);
    }

    // Held for each call to Godot's translations. Godot fails when a thread translates while another changes the locale,
    // or when two evaluate a plural rule. It can't cover the calls of Godot's own nodes.
    internal static Lock Gate { get; } = new();

    /// <summary>
    /// Gets the culture that writes the numbers and dates of the game: the current culture of .NET,
    /// or the one that Set chose since the running task or async method started. Read it on any thread.
    /// </summary>
    public static CultureInfo Culture => s_chosen is { } chosen && s_seen.Value != chosen ? chosen.Culture : CultureInfo.CurrentCulture;

    // Counts the changes, so that a translated text knows when it is out of date.
    internal static int Version { get; private set; }

    // Whether changes of the locale made without this class are seen. The watcher joins the tree on the next idle time.
    internal static bool IsWatching => s_watcher != null && GodotObject.IsInstanceValid(s_watcher) && s_watcher.IsInsideTree();

    /// <summary>
    /// Sets the locale of Godot and the culture of .NET together.
    /// </summary>
    /// <param name="locale">The locale, such as fr or fr_CA.</param>
    /// <param name="culture">The culture that writes numbers and dates, or null for the one named like the locale.</param>
    /// <exception cref="CultureNotFoundException">No culture has the name of the locale. Pass the culture to use.</exception>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread.</exception>
    public static void Set(string locale, CultureInfo? culture = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(locale);
        RequireMainThread();
        culture ??= CultureInfo.GetCultureInfo(locale.Replace('_', '-'));
        // The default culture reaches the other threads, and the continuations of async code, where CurrentCulture alone doesn't last.
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        s_seen.Value = s_chosen = new(culture);
        var version = Version;
        // Godot tells its nodes and the listeners before it returns, so one of them must not wait for a thread that translates.
        lock (Gate)
        {
            TranslationServer.SetLocale(locale);
        }
        // Godot tells the watcher only when the locale changes and the watcher is in the tree.
        if (Version == version)
        {
            Refresh();
        }
    }

    /// <summary>
    /// Shows translated texts again. Call it after changing only the current culture, the translations, or the
    /// translation domain of a node. A change of the locale does it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread.</exception>
    public static void Refresh()
    {
        RequireMainThread();
        Version++;
        foreach (var listener in s_listeners.ToArray())
        {
            // A listener can remove another one.
            if (s_listeners.Contains(listener))
            {
                listener();
            }
        }
    }

    // Adds the watcher to the root of the tree, once.
    internal static void Watch()
    {
        if ((s_watcher == null || !GodotObject.IsInstanceValid(s_watcher)) && Engine.GetMainLoop() is SceneTree tree)
        {
            s_watcher = new LanguageWatcher { Name = nameof(LanguageWatcher) };
            // The root can be building its children, which forbids adding one now.
            tree.Root.CallDeferred(Node.MethodName.AddChild, s_watcher);
        }
    }

    // One call of Set, compared by reference.
    private class ChosenCulture(CultureInfo culture)
    {
        internal CultureInfo Culture { get; } = culture;
    }

    private static void RequireMainThread()
    {
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
        {
            throw new InvalidOperationException("Change the language on the Godot main thread.");
        }
    }
}
