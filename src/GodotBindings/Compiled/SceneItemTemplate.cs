using System.Windows.Input;

namespace HanumanInstitute.GodotBindings.Compiled;

// Instantiates typed item scenes, binds them to their item and connects their optional parent command.
internal class SceneItemTemplate<T>(
    PackedScene? scene,
    Func<BindingObserver, ICommand?>? command,
    Action<Node, T>? bind,
    Action<Node> context,
    Action<T>? selectItem = null,
    Action? showSelection = null)
{
    // The empty nodes that hold the place of an item whose scene failed, with the error.
    private readonly List<(Node Place, string? Error)> _failed = [];

    // The last failure of an item that still has its place, or null.
    internal string? Failure => _failed.FindLast(x => IsShown(x.Place)).Error;

    // Creates the scene of an item. A scene that fails is reported, and an empty node holds its place,
    // so the other items show and later changes of the list still match their scenes.
    internal TRow Add<TRow>(Node parent, T item, BindingObserver watch)
        where TRow : Node, new()
    {
        try
        {
            return Create<TRow>(parent, item);
        }
        catch (Exception error)
        {
            watch.ReportItem(error);
            var empty = new TRow();
            parent.AddChild(empty);
            _failed.RemoveAll(x => !IsShown(x.Place));
            _failed.Add((empty, error.Message));
            return empty;
        }
    }

    private static bool IsShown(Node place) => GodotObject.IsInstanceValid(place) && place.IsInsideTree();

    // Gives a new item scene the parent model of its list, which its script and its own bindings can reach.
    internal static void GiveContext<TContext>(Node row, TContext? parent)
    {
        if (parent is not null && row is ISceneItemContext<TContext> target)
        {
            target.BindContext(parent);
        }
        BindingScope.SetParent(row, parent);
    }

    // Supply the parent context before entry, then bind the ready scene through its own metadata or else its script.
    // A laid-out row requires a Control root; an item of a plain node can be any node, such as a Node3D.
    // To select the item or run a command, a root that isn't a button goes into an ItemButton, which becomes the row.
    private TRow Create<TRow>(Node parent, T item)
        where TRow : Node
    {
        // Without a declared scene, the type of the item finds its own.
        var paired = scene != null ? null : SceneRegistry.Find(item!.GetType()) ??
            throw new InvalidOperationException($"No scene displays {item.GetType().Name}. Set data_type on the root of its scene.");
        var template = scene ?? GD.Load<PackedScene>(paired!.Path) ?? throw new InvalidOperationException($"Cannot load item scene '{paired!.Path}'.");
        var node = template.Instantiate();
        Node outer = node;
        try
        {
            if (node is not TRow)
            {
                throw new InvalidOperationException($"'{template.ResourcePath}' requires a {typeof(TRow).Name} root.");
            }
            context(node);
            var script = node as ICompiledBindings<T>;
            if (paired == null && bind == null && script == null)
            {
                throw new InvalidOperationException(
                    $"Set data_type on the root of '{template.ResourcePath}', or declare [BindView(typeof({typeof(T).Name}))] on its script.");
            }
            BaseButton? button = null;
            if (command != null || selectItem != null)
            {
                button = node as BaseButton ?? (node is Control content ? new ItemButton(content) :
                    throw new InvalidOperationException($"'{template.ResourcePath}' requires a Control root for SelectedItem or ItemCommand."));
                outer = button;
            }
            parent.AddChild(outer);
            if (paired != null)
            {
                paired.BindTo(node, item!, false);
            }
            else if (bind != null)
            {
                bind(node, item);
            }
            else
            {
                BindScript(node, script!, item);
            }
            if (button != null)
            {
                BindButton(button, item);
            }
            return (TRow)outer;
        }
        catch
        {
            outer.Free();
            throw;
        }
    }

    // Runs the command or selects the item when the row is pressed. The list shows the row pressed while its item is selected.
    // It binds again each time the row returns to the tree.
    private void BindButton(BaseButton button, T item)
    {
        var scope = new BindingScope(button);
        scope.ResumeOnReturn(() => BindButton(button, item));
        scope.Claim(button, "signal Pressed");
        if (command != null)
        {
            scope.Command(button, command, _ => item);
        }
        else
        {
            void Select() => selectItem!(item);
            button.Pressed += Select;
            scope.Own(button, () => button.Pressed -= Select);
        }
        if (showSelection != null)
        {
            scope.Claim(button, "property ButtonPressed");
            button.ToggleMode = true;
            // Godot toggles before Pressed. Reconcile even if the command retains its current selection.
            button.Pressed += showSelection;
            scope.Own(button, () => button.Pressed -= showSelection);
        }
    }

    // Binds an item scene through its script, again each time it returns to the tree.
    private static void BindScript(Node row, ICompiledBindings<T> script, T item)
    {
        var session = BindingScope.ForEmbedded(row);
        session.ResumeOnReturn(() => BindScript(row, script, item));
        session.WhenReady(() => script.Configure(session, item));
    }
}
