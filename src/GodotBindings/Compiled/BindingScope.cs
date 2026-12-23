using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Owns one generated binding session on an attached node. Rebinding or leaving
/// the scene tree disconnects its Godot signals and model notifications.
/// </summary>
/// <remarks>
/// The generated code declares its bindings here, and each kind of binding is a class of its own.
/// A declaration that can't work throws. A failure while a binding reads, converts or shows a value is reported to Godot
/// with the node and the declaration, and the binding tries again at the next change.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public class BindingScope : IDisposable
{
    internal const string OffThread = "Bind a node on the Godot main thread.";
    private readonly Node _view;
    private readonly SynchronizationContext _context;
    private readonly List<Action> _cleanup = [];
    private readonly Dictionary<global::Godot.Range, BoundRange> _ranges = [];
    // The bindings whose text depends on the language and culture, refreshed when Godot's translations change.
    private List<BindingObserver>? _localized;
    // Starts a new session when the node returns to the tree, or null.
    private Action? _resume;
    // The wait for the node, once it left the tree, or null.
    private BindingReturn? _return;
    // Whether the session is the one that BindingSessions holds for the node, which another can replace.
    private readonly bool _reserved;
    private BindingObserver? _untracked;
    // The declarations of the scenes that this session binds, with the one being bound last.
    private readonly List<WatchedBinding> _bindings = [];

    private static readonly ConditionalWeakTable<Node, HashSet<string>> s_targets = new();
    // The model around the one of a scene, which outlives the sessions of the scene.
    private static readonly ConditionalWeakTable<Node, object> s_parents = new();
    // The values written in the scenes, for bindings whose path has none to show.
    private static readonly ConditionalWeakTable<Node, Dictionary<string, object?>> s_authored = new();

    // Starts a binding lifetime on the Godot thread.
    // The caller is not on the Godot main thread.
    internal BindingScope(Node view, bool reserved = false)
    {
        _reserved = reserved;
        _context = MainThread.RequireContext(OffThread);
        _view = view;
        Declaration = new(view, null, null);
        view.TreeExiting += Exiting;
        BindingWatch.Add(this);
    }

    /// <summary>
    /// Starts or replaces the model binding of an embedded node.
    /// </summary>
    /// <param name="view">The node whose generated bindings start a session.</param>
    /// <returns>The new binding session.</returns>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread, a host owns the node's binding, or the node is releasing its model. The current session stays.</exception>
    public static BindingScope ForEmbedded(Node view) => BindingSessions.Start(view, false);

    /// <summary>
    /// Ends the model binding of an embedded node, which no longer binds again when it returns to the tree.
    /// </summary>
    /// <param name="view">The node. Nothing happens when it has no binding.</param>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread, or a host owns the node's binding.</exception>
    public static void Unbind(Node view) => BindingSessions.End(view);

    internal bool IsDisposed { get; private set; }

    // The declaration being bound, which its observers name in errors.
    internal BindingDeclaration Declaration { get; private set; }

    internal IReadOnlyList<WatchedBinding> Bindings => _bindings;

    /// <summary>
    /// Names the metadata that declares the bindings that follow, for errors and for the debugger of the editor.
    /// </summary>
    /// <param name="node">The node that has the metadata.</param>
    /// <param name="name">The name of the metadata, such as data_bind.</param>
    /// <param name="text">The text of the metadata.</param>
    /// <param name="place">The scene and its line.</param>
    /// <param name="property">The property that shows the value, as Godot names it, or null when there is none.</param>
    public void Declare(Node node, string name, string text, string place, string? property = null) =>
        _bindings.Add(new(node, name, text, place, property));

    /// <summary>
    /// Requires one declaration per property, command signal or collection target.
    /// </summary>
    /// <param name="node">The bound node.</param>
    /// <param name="member">The property, signal or collection target the declaration binds.</param>
    /// <exception cref="InvalidOperationException">Another declaration already binds the member.</exception>
    public void Claim(Node node, string member)
    {
        var members = s_targets.GetOrCreateValue(node);
        if (!members.Add(member))
        {
            throw new InvalidOperationException($"Duplicate binding for {node.Name}.{member}.");
        }
        Declaration = new(node, member, _bindings.Count > 0 && ReferenceEquals(_bindings[^1].Node, node) ? _bindings[^1] : null);
        Own(() => members.Remove(member));
    }

    /// <summary>
    /// Shares bound limit and value state across declarations targeting the same control.
    /// </summary>
    /// <param name="control">The range control bound by one or more declarations.</param>
    /// <returns>The shared range state for the control.</returns>
    public BoundRange ForRange(global::Godot.Range control)
    {
        if (!_ranges.TryGetValue(control, out var binding))
        {
            _ranges.Add(control, binding = new(control));
        }
        return binding;
    }

    /// <summary>
    /// Shares whether a button is disabled between its Disabled binding and its commands.
    /// </summary>
    /// <param name="button">The button whose Disabled property is bound.</param>
    /// <returns>The shared state of the button.</returns>
    public ButtonAvailability ForButton(BaseButton button)
    {
        var availability = ButtonAvailability.For(button);
        Own(availability.ClearDisabled);
        return availability;
    }

    /// <summary>
    /// Gets the value that the scene gives a property, which a binding shows while its path has no value.
    /// </summary>
    /// <param name="node">The bound node.</param>
    /// <param name="property">The property.</param>
    /// <param name="current">The value of the property now, which is the authored one the first time.</param>
    /// <typeparam name="T">The type of the property.</typeparam>
    /// <returns>The authored value.</returns>
    public T Authored<T>(Node node, string property, T current)
    {
        var values = s_authored.GetOrCreateValue(node);
        if (values.TryGetValue(property, out var value))
        {
            return (T)value!;
        }
        values.Add(property, current);
        return current;
    }

    /// <summary>
    /// Gets the model around the one that the scene displays: that of the scene that contains it, or of its list.
    /// </summary>
    /// <typeparam name="T">The type that the scene declares with data_parent.</typeparam>
    /// <returns>The parent model, or null when the scene has none.</returns>
    /// <exception cref="InvalidCastException">The parent is another type.</exception>
    public T? Parent<T>()
        where T : class =>
        !s_parents.TryGetValue(_view, out var parent) ? null :
        parent as T ?? throw new InvalidCastException($"{_view.Name} declares {typeof(T).Name} as its parent model but is inside {parent.GetType().Name}.");

    // Gives a scene its parent model, before the scene is bound.
    internal static void SetParent(Node scene, object? parent)
    {
        s_parents.Remove(scene);
        if (parent != null)
        {
            s_parents.Add(scene, parent);
        }
    }

    /// <summary>
    /// Runs an action once when this binding session ends, or at once if it has already ended.
    /// The last action added runs first.
    /// </summary>
    /// <param name="release">The action.</param>
    public void Own(Action release)
    {
        if (IsDisposed)
        {
            release();
        }
        else
        {
            _cleanup.Add(release);
        }
    }

    // Releases a signal of a node, unless the node was freed on its own and its signals with it.
    internal void Own(Node node, Action release) => Own(() =>
    {
        if (GodotObject.IsInstanceValid(node))
        {
            release();
        }
    });

    /// <summary>
    /// Connects an event on the object a property path currently reaches.
    /// Replacing an object along the path moves the subscription to the new owner, and drops the events of the previous one
    /// that still wait for the main thread.
    /// </summary>
    /// <param name="read">Reads the path and reports each segment it observes.</param>
    /// <param name="connect">
    /// Subscribes to the event on the reached object and returns the matching unsubscribe.
    /// It runs each delivery through the action it receives, which calls it on the main thread while the subscription lasts.
    /// </param>
    /// <typeparam name="TOwner">The type that declares the event.</typeparam>
    public void Subscribe<TOwner>(Func<BindingObserver, TOwner?> read, Func<TOwner, Action<Action>, Action> connect)
        where TOwner : class
    {
        TOwner? owner = null;
        Action? disconnect = null;
        // Identifies the current subscription. The path can leave an owner and return to it, and the events of the first stay behind.
        object? current = null;
        Own(() => disconnect?.Invoke());
        Observe(watch =>
        {
            var next = read(watch);
            if (ReferenceEquals(next, owner))
            {
                return;
            }
            var previous = disconnect;
            disconnect = null;
            current = null;
            owner = null;
            previous?.Invoke();
            if (next != null)
            {
                var subscription = current = new();
                disconnect = connect(next, deliver => Dispatch(() =>
                {
                    if (ReferenceEquals(current, subscription))
                    {
                        deliver();
                    }
                }));
            }
            owner = next;
        });
    }

    // Runs an action on the main thread if the session is still active.
    private void Dispatch(Action callback)
    {
        if (!MainThread.IsCurrent)
        {
            Post(callback);
        }
        else if (!IsDisposed)
        {
            callback();
        }
    }

    internal void Post(Action callback) => _context.Post(
        _ =>
        {
            if (!IsDisposed)
            {
                callback();
            }
        },
        null);

    // Reports a failure to Godot, with the binding it belongs to.
    internal void Report(in BindingDeclaration declaration, Exception error) =>
        GD.PushError($"Binding failed on {declaration}: {error}");

    /// <summary>
    /// Binds the node again when it returns to the tree after leaving it, such as when Node.Reparent moves it.
    /// The session ends when the node leaves, and the node keeps what it displays until it returns.
    /// Nothing happens if another session starts on the node meanwhile.
    /// </summary>
    /// <param name="bind">Starts a new session on the node, or null to end for good.</param>
    public void ResumeOnReturn(Action? bind) => _resume = bind;

    // Ends the session, and waits for the node to return if the session resumes.
    private void Exiting()
    {
        Dispose();
        if (_resume is { } resume)
        {
            _return = new(_view, resume);
            if (_reserved)
            {
                BindingSessions.Suspend(_view, _return);
            }
        }
    }

    // Ends the session for good, or its wait for the node to return, which releases the model.
    internal void End()
    {
        _resume = null;
        Dispose();
        _return?.Cancel();
    }

    /// <summary>
    /// Resolves nodes after their scene is ready, including a previously detached scene.
    /// </summary>
    /// <param name="configure">Resolves the scene's nodes and declares their bindings.</param>
    public void WhenReady(Action configure)
    {
        var wasReady = _view.IsNodeReady();
        if (_view.IsInsideTree() && wasReady)
        {
            Apply();
        }
        else
        {
            // Godot emits Ready once. On later entries wait until the children are back in the tree.
            if (wasReady)
            {
                _view.TreeEntered += Entered;
            }
            else
            {
                _view.Ready += Apply;
            }
            Own(Disconnect);
        }

        void Entered() => Callable.From(Apply).CallDeferred();

        void Disconnect()
        {
            if (wasReady)
            {
                _view.TreeEntered -= Entered;
            }
            else
            {
                _view.Ready -= Apply;
            }
        }

        void Apply()
        {
            if (IsDisposed || !_view.IsInsideTree())
            {
                return;
            }
            if (_cleanup.Remove(Disconnect))
            {
                Disconnect();
            }
            try
            {
                configure();
            }
            catch
            {
                Dispose();
                throw;
            }
        }
    }

    // Reads a path outside a refresh, such as the value of an item that the player picks, without following it.
    internal BindingObserver Untracked
    {
        get
        {
            if (_untracked == null)
            {
                _untracked = new(this, _ => { });
                _untracked.Dispose();
            }
            return _untracked;
        }
    }

    // Register before evaluation so failures and reentrant teardown release the path.
    // An ended session disposes the observer at once, so it never evaluates.
    internal BindingObserver Observe(Action<BindingObserver> refresh, Node? target = null, bool once = false)
    {
        var observer = new BindingObserver(this, refresh, target);
        Own(observer.Dispose);
        // The first observer of a declaration tells its state.
        if (Declaration.Source is { Observer: null } source)
        {
            source.Observer = observer;
        }
        observer.Invalidate();
        if (once)
        {
            observer.Dispose();
        }
        return observer;
    }

    /// <summary>
    /// Synchronizes the target and restores the accepted model value after a committed edit.
    /// </summary>
    /// <param name="target">The bound node.</param>
    /// <param name="mode">The direction of updates.</param>
    /// <param name="read">Reads the model value and reports each path segment it observes.</param>
    /// <param name="display">Shows a model value on the node. It returns false when it showed a null, of the model or of a converter.</param>
    /// <param name="write">Writes the node's value to the model, or null for a one-way binding.</param>
    /// <param name="listen">Subscribes to the signal that writes an edit and returns the matching unsubscribe, or null without edits.</param>
    /// <param name="reconcile">Whether each edit redisplays the model value at once, rather than on focus loss or submit.</param>
    /// <param name="localized">Whether the display depends on the language or the culture, so that it shows the value again when they change.</param>
    /// <param name="missing">Shows that the path has no value, or null to display the default value.</param>
    /// <param name="draft">Subscribes to the signal of an edit that waits to be written and returns the matching unsubscribe, or null when none waits.</param>
    /// <param name="delay">The milliseconds without another edit before writing one that waits, or a negative number to leave it to listen.</param>
    /// <typeparam name="T">The type of the model value.</typeparam>
    public void BindProperty<T>(
        Node target, BindingMode mode, Func<BindingObserver, T> read, Func<T, bool> display, Action? write,
        Func<Action, Action>? listen, bool reconcile, bool localized = false, Action? missing = null, Func<Action, Action>? draft = null, int delay = 0) =>
        _ = new PropertyBinding<T>(this, target, mode, read, display, write, listen, reconcile, localized, missing, draft, delay);

    /// <summary>
    /// Connects a signal by the name that Godot gives it, such as one that a GDScript script declares.
    /// A debug run warns once about a node that doesn't have it.
    /// </summary>
    /// <param name="node">The bound node.</param>
    /// <param name="signal">The name of the signal.</param>
    /// <param name="handle">Receives the first argument of the signal, or Nil without one.</param>
    /// <returns>The matching disconnect.</returns>
    public Action Listen(Node node, string signal, Action<Variant> handle) => SignalListener.Connect(node, signal, handle, Declaration);

    // Shows the binding again when Godot's translations change, such as after TranslationServer.SetLocale.
    internal void Localize(BindingObserver observer)
    {
        if (IsDisposed)
        {
            return;
        }
        if (_localized == null)
        {
            _localized = [];
            GodotLanguage.Changed += ShowAgain;
            Own(() => GodotLanguage.Changed -= ShowAgain);
        }
        _localized.Add(observer);

        void ShowAgain()
        {
            foreach (var localized in _localized.ToArray())
            {
                localized.Invalidate();
            }
        }
    }

    /// <summary>
    /// Connects command execution and enablement, including replacement of the command or parameter.
    /// </summary>
    /// <param name="button">The button that executes the command and reflects its availability.</param>
    /// <param name="read">Reads the command and reports each path segment it observes.</param>
    /// <param name="parameter">Reads the command parameter, or null to pass none.</param>
    public void Command(BaseButton button, Func<BindingObserver, ICommand?> read, Func<BindingObserver, object?>? parameter = null) =>
        SignalCommand(
            read,
            parameter,
            invoke =>
            {
                void Pressed() => invoke(null);
                button.Pressed += Pressed;
                return () => button.Pressed -= Pressed;
            },
            button,
            button);

    /// <summary>
    /// Invokes the current command with the explicit parameter or the signal payload.
    /// Ignores signals emitted synchronously while displaying a model value on the target.
    /// </summary>
    /// <param name="read">Reads the command and reports each path segment it observes.</param>
    /// <param name="parameter">Reads the command parameter, or null to pass the signal payload.</param>
    /// <param name="listen">Subscribes to the signal with a handler receiving its payload, and returns the matching unsubscribe.</param>
    /// <param name="availability">The button disabled while the command cannot execute, or null.</param>
    /// <param name="target">The node that emits the signal.</param>
    public void SignalCommand(
        Func<BindingObserver, ICommand?> read, Func<BindingObserver, object?>? parameter,
        Func<Action<object?>, Action> listen, BaseButton? availability, Node target) =>
        _ = new CommandBinding(this, read, parameter, listen, availability, target);

    /// <summary>
    /// Binds an instanced child scene to a replaceable model path.
    /// </summary>
    /// <param name="child">The instanced child scene.</param>
    /// <param name="read">Reads the child's model and reports each path segment it observes.</param>
    /// <param name="scene">The child scene's binding.</param>
    /// <param name="parent">The model of this scene, which the child scene can reach as its parent.</param>
    /// <typeparam name="T">The model type of the child scene.</typeparam>
    public void BindContext<T>(Node child, Func<BindingObserver, T?> read, SceneBinding<T> scene, object? parent = null)
        where T : class
    {
        SetParent(child, parent);
        Own(() => SetParent(child, null));
        _ = new ContextBinding<T>(this, child, read, model => scene.BindTo(child, model, true));
    }

    /// <summary>
    /// Binds a child node's own bindings, declared with BindView on its script, to the model a path currently reaches.
    /// Replacing that model rebinds the child, and null releases its bindings.
    /// </summary>
    /// <param name="child">The child node, whose script declares BindView for the model type.</param>
    /// <param name="read">Reads the child's model and reports each path segment it observes.</param>
    /// <typeparam name="T">The model type of the script.</typeparam>
    /// <exception cref="InvalidOperationException">The child's script does not declare BindView for the model type.</exception>
    public void BindContext<T>(Node child, Func<BindingObserver, T?> read)
        where T : class
    {
        if (child is not ICompiledBindings<T> compiled)
        {
            throw new InvalidOperationException($"Declare [BindView(typeof({typeof(T).Name}))] on the script of {child.Name}.");
        }
        _ = new ContextBinding<T>(this, child, read, model =>
        {
            var scope = BindingSessions.Start(child, true);
            scope.WhenReady(() => compiled.Configure(scope, model));
            return scope;
        });
    }

    /// <summary>
    /// Displays the model a path currently reaches with its own scene, created as the child of a node. Null shows nothing.
    /// </summary>
    /// <param name="container">The node that holds the scene.</param>
    /// <param name="scenePath">The resource path of the scene, or null for the scene that the build paired with the type of the model.</param>
    /// <param name="read">Reads the model and reports each path segment it observes.</param>
    /// <param name="context">Reads the parent context passed to the scene, or null.</param>
    /// <param name="bind">Binds the created scene to the model, or null.</param>
    /// <typeparam name="T">The declared type of the model.</typeparam>
    /// <typeparam name="TContext">The type of the parent context.</typeparam>
    public void BindContent<T, TContext>(
        Node container, string? scenePath, Func<BindingObserver, T?> read, Func<BindingObserver, TContext>? context, Action<Node, T>? bind)
        where T : class =>
        BindItems<T, TContext>(
            container,
            scenePath,
            // The same model keeps its scene when the path is read again.
            new SingleItem<T>(read).Read,
            null,
            0,
            0,
            context,
            bind);

    // A list with the model that a path reaches, which stays the same list while the path reaches the same model.
    private class SingleItem<T>(Func<BindingObserver, T?> read)
        where T : class
    {
        private T[] _items = [];

        internal IReadOnlyList<T> Read(BindingObserver watch)
        {
            var next = read(watch);
            if (!ReferenceEquals(_items.FirstOrDefault(), next))
            {
                _items = next == null ? [] : [next];
            }
            return _items;
        }
    }

    /// <summary>
    /// Projects a replaceable list into item scenes, or into item scenes created only while in view.
    /// A selection marks pressed rows, and selectItem writes a pressed row when there is no item command.
    /// To select or run a command, an item scene whose root isn't a button goes into an ItemButton.
    /// A Container lays out its item scenes; any other node, such as a Node3D, holds them as children in list order.
    /// Items created only in view form rows with a height, rows that each take the height they need,
    /// a grid with a height and a width, or a horizontal strip with a width,
    /// and the selected item scrolls into view when the selection changes.
    /// </summary>
    /// <param name="container">The node that hosts the item scenes; a ScrollContainer when items are created only in view.</param>
    /// <param name="scenePath">The resource path of the item scene, or null for the scene that the build paired with the type of each item.</param>
    /// <param name="read">Reads the item list and reports each path segment it observes.</param>
    /// <param name="itemCommand">Reads the command a pressed row executes with its item, or null.</param>
    /// <param name="rowHeight">The fixed height of each item, a negative value for rows that each take the height they need, or 0.</param>
    /// <param name="itemWidth">The fixed width of each item, or 0. With a height of 0 too, every item is created.</param>
    /// <param name="context">Reads the parent context passed to each row, or null.</param>
    /// <param name="bind">Binds a created row to its item, or null.</param>
    /// <param name="selected">Reads the selected value that marks pressed rows, or null.</param>
    /// <param name="itemValue">Reads the value of an item compared with the selection, or null to compare the item.</param>
    /// <param name="selectItem">Writes the item of a pressed row as the selection, or null.</param>
    /// <typeparam name="T">The type of the list items.</typeparam>
    /// <typeparam name="TContext">The type of the parent context.</typeparam>
    /// <exception cref="InvalidOperationException">The item scene cannot be loaded.</exception>
    public void BindItems<T, TContext>(
        Node container, string? scenePath, Func<BindingObserver, IReadOnlyList<T>?> read, Func<BindingObserver, ICommand?>? itemCommand,
        int rowHeight, int itemWidth, Func<BindingObserver, TContext>? context, Action<Node, T>? bind, Func<BindingObserver, object?>? selected = null,
        Func<BindingObserver, T, object?>? itemValue = null, Action<T>? selectItem = null) =>
        _ = new ItemsBinding<T, TContext>(
            this, container, LoadItem(scenePath), read, itemCommand, rowHeight, itemWidth, context, bind, selected, itemValue, selectItem);

    /// <summary>
    /// Projects a replaceable list into the pages of a TabContainer, one item scene per page.
    /// The tab of each page shows the text and the icon of its item, and the current tab follows the selection both ways.
    /// </summary>
    /// <param name="tabs">The TabContainer that holds the pages.</param>
    /// <param name="scenePath">The resource path of the page scene, which has a Control root, or null for the scene that the build paired with the type of each item.</param>
    /// <param name="read">Reads the item list and reports each path segment it observes.</param>
    /// <param name="context">Reads the parent context passed to each page, or null.</param>
    /// <param name="bind">Binds a created page to its item, or null.</param>
    /// <param name="itemText">Reads the tab text of an item, or null to leave the titles that Godot gives the pages.</param>
    /// <param name="itemIcon">Reads the tab icon of an item, or null to show no icon.</param>
    /// <param name="selected">Reads the selected value that picks the current tab, or null.</param>
    /// <param name="itemValue">Reads the value of an item compared with the selection, or null to compare the item.</param>
    /// <param name="selectItem">Writes the item of the tab that the player picks as the selection, or null.</param>
    /// <param name="itemTooltip">Reads the tooltip of the tab of an item, or null to leave it.</param>
    /// <param name="itemDisabled">Reads whether the player can't pick the tab of an item, or null to leave it.</param>
    /// <typeparam name="T">The type of the list items.</typeparam>
    /// <typeparam name="TContext">The type of the parent context.</typeparam>
    /// <exception cref="InvalidOperationException">The page scene cannot be loaded.</exception>
    public void BindTabs<T, TContext>(
        TabContainer tabs, string? scenePath, Func<BindingObserver, IReadOnlyList<T>?> read, Func<BindingObserver, TContext>? context,
        Action<Node, T>? bind, Func<BindingObserver, T, object?>? itemText, Func<BindingObserver, T, Texture2D?>? itemIcon,
        Func<BindingObserver, object?>? selected = null, Func<BindingObserver, T, object?>? itemValue = null, Action<T>? selectItem = null,
        Func<BindingObserver, T, string?>? itemTooltip = null, Func<BindingObserver, T, bool>? itemDisabled = null) =>
        _ = new TabItemsBinding<T, TContext>(
            this, tabs, LoadItem(scenePath), read, context, bind, itemText, itemIcon, selected, itemValue, selectItem, itemTooltip, itemDisabled);

    private static PackedScene? LoadItem(string? path) =>
        path == null ? null : GD.Load<PackedScene>(path) ?? throw new InvalidOperationException($"Cannot load item scene '{path}'.");

    /// <summary>
    /// Draws a replaceable list as MultiMesh instances, without a node per item: with the MultiMesh of a MultiMeshInstance3D or
    /// MultiMeshInstance2D, or with the child MultiMeshInstance3D or MultiMeshInstance2D that a selector picks for each item.
    /// The template writes each item into its instance when the item is added and after it raises PropertyChanged.
    /// The binding sets the instance count of each MultiMesh, and sends the changed instances to the engine once per callback.
    /// With physics interpolation, it also sends where each instance was, so Godot blends the instances between ticks.
    /// </summary>
    /// <typeparam name="T">The type of the list items.</typeparam>
    /// <param name="target">The MultiMeshInstance3D or MultiMeshInstance2D that draws the items, or the parent of those a selector picks.</param>
    /// <param name="read">Reads the item list and reports each path segment it observes.</param>
    /// <param name="template">Writes an item into its instance, and picks its MultiMesh when it is an IMultiMeshSelector.</param>
    /// <exception cref="ArgumentException">A selector is bound to a MultiMeshInstance3D or MultiMeshInstance2D, or another template to any other node.</exception>
    public void BindInstances<T>(Node target, Func<BindingObserver, IReadOnlyList<T>?> read, IMultiMeshTemplate<T> template) =>
        _ = new InstancesBinding<T>(this, target, read, template);

    /// <summary>
    /// Displays a replaceable list as text, in place of the items written in the scene: the options of an OptionButton,
    /// the items of an ItemList, the tabs of a TabBar, or the entries of a PopupMenu or a MenuButton. The item of the selected value is the one selected, or none when
    /// the list has no such value. An ItemList can instead select every item whose value a collection contains.
    /// </summary>
    /// <param name="control">The OptionButton, ItemList, TabBar, PopupMenu or MenuButton that displays the list.</param>
    /// <param name="read">Reads the item list and reports each path segment it observes.</param>
    /// <param name="itemText">Reads the text of an item, or null to display the item itself.</param>
    /// <param name="itemIcon">Reads the icon of an item, or null to show no icon.</param>
    /// <param name="selected">Reads the selected value, or null when a collection holds the selection.</param>
    /// <param name="itemValue">Reads the value of an item compared with the selection, or null to compare the item.</param>
    /// <param name="selectItem">Writes the picked item as the selection, or null when a collection holds the selection.</param>
    /// <param name="selectedItems">Reads the collection of the selected values, which the binding changes as the player selects items, or null.</param>
    /// <param name="itemCommand">Reads the command that a picked menu entry runs with its item, which disables the entries it can't run with, or null.</param>
    /// <param name="itemTooltip">Reads the tooltip of an item, or null to show none.</param>
    /// <param name="itemDisabled">Reads whether the player can't pick an item, or null when they can pick each one.</param>
    /// <typeparam name="T">The type of the list items.</typeparam>
    public void BindOptions<T>(
        Node control, Func<BindingObserver, IReadOnlyList<T>?> read, Func<BindingObserver, T, object?>? itemText,
        Func<BindingObserver, T, Texture2D?>? itemIcon, Func<BindingObserver, object?>? selected,
        Func<BindingObserver, T, object?>? itemValue, Action<T>? selectItem,
        Func<BindingObserver, System.Collections.IList?>? selectedItems = null, Func<BindingObserver, ICommand?>? itemCommand = null,
        Func<BindingObserver, T, string?>? itemTooltip = null, Func<BindingObserver, T, bool>? itemDisabled = null) =>
        _ = new TextItemsBinding<T>(this, control, read, itemText, itemIcon, selected, itemValue, selectItem, selectedItems, itemCommand, itemTooltip, itemDisabled);

    /// <summary>
    /// Displays the validation errors of a property, as INotifyDataErrorInfo reports them, one per line.
    /// </summary>
    /// <param name="target">The node that shows the errors.</param>
    /// <param name="owner">Reads the object that declares the property and reports each path segment it observes.</param>
    /// <param name="property">The name of the property, or an empty name for the errors of the whole object.</param>
    /// <param name="display">Shows the errors, or null when there are none.</param>
    public void BindErrors(Node target, Func<BindingObserver, object?> owner, string property, Action<string?> display) =>
        _ = new ErrorsBinding(this, target, owner, property, display);

    /// <summary>
    /// Disconnects signals and releases observers without disposing the model.
    /// A release that fails is reported, and the others still run.
    /// </summary>
    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }
        IsDisposed = true;
        // A node freed before it entered the tree never reports that it leaves.
        if (GodotObject.IsInstanceValid(_view))
        {
            Release(() => _view.TreeExiting -= Exiting);
        }
        for (var i = _cleanup.Count - 1; i >= 0; i--)
        {
            Release(_cleanup[i]);
        }
        _cleanup.Clear();
        _ranges.Clear();
    }

    // Runs one release, whose failure doesn't stop the others.
    private void Release(Action release)
    {
        try
        {
            release();
        }
        catch (Exception error)
        {
            Report(new(_view, null, null), error);
        }
    }

    /// <summary>
    /// Reports a Godot property path that the node doesn't have, which Godot ignores. Only a debug build checks it, once per declaration.
    /// </summary>
    /// <param name="node">The bound node.</param>
    /// <param name="path">The property path.</param>
    public void CheckTarget(Node node, NodePath path) => TargetPath.Check(node, path, Declaration);
}
