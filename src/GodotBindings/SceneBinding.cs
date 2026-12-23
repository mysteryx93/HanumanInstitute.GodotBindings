namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Describes a scene and the bindings compiled from its metadata.
/// </summary>
public abstract class SceneBinding
{
    /// <summary>
    /// Initializes the description of a scene.
    /// </summary>
    /// <param name="path">The path of the scene.</param>
    protected SceneBinding(string path)
    {
        Path = path;
    }

    /// <summary>
    /// Gets the path of the scene, such as res://EditView.tscn.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Gets the type of the root node of the scene.
    /// </summary>
    public Type RootType { get; init; } = typeof(Node);

    /// <summary>
    /// Gets the type of the model that the scene displays.
    /// </summary>
    public abstract Type ModelType { get; }

    /// <summary>
    /// Loads and instantiates the scene, without binding it.
    /// </summary>
    /// <returns>The root node of the new scene.</returns>
    /// <exception cref="InvalidOperationException">The scene cannot load.</exception>
    public Node CreateScene() =>
        (GD.Load<PackedScene>(Path) ?? throw new InvalidOperationException($"Cannot load the scene '{Path}'.")).Instantiate();

    /// <summary>
    /// Ends the binding of a scene, which releases its model. The nodes keep what they display.
    /// The scene no longer binds again when it returns to the tree. Nothing happens when it has no binding.
    /// </summary>
    /// <param name="view">The root node of the scene.</param>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread, or a host or a parent scene owns the binding.</exception>
    public static void Unbind(Node view) => BindingScope.Unbind(view);

    /// <summary>
    /// Binds a scene for a host that decides when it opens and closes, such as a dialog manager. Other code can't replace the binding.
    /// It ends when the scene leaves the tree, and the host binds it again if it returns.
    /// </summary>
    /// <param name="view">The root node of the scene.</param>
    /// <param name="model">The model, of the type that the scene displays.</param>
    /// <exception cref="InvalidCastException">The model has another type.</exception>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread, or the scene already has an owner.</exception>
    public void BindHosted(Node view, object model) => BindTo(view, model, true);

    // Binds a scene to a model of its type, and again each time it returns to the tree unless a host does it.
    internal BindingScope BindTo(Node view, object model, bool hosted)
    {
        var scope = BindingSessions.Start(view, hosted);
        // A hosted scene leaves the tree with its host, which binds it again if it returns.
        if (!hosted)
        {
            scope.ResumeOnReturn(() => BindTo(view, model, false));
        }
        scope.WhenReady(() => Configure(view, scope, model));
        return scope;
    }

    /// <summary>
    /// Configures the bindings of the scene once it is ready.
    /// </summary>
    /// <param name="view">The root node of the scene.</param>
    /// <param name="scope">The binding scope that owns the subscriptions.</param>
    /// <param name="model">The model displayed by the scene.</param>
    protected abstract void Configure(Node view, BindingScope scope, object model);
}
