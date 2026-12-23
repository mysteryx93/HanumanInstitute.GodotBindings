namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Binds a scene to its model through generated typed accessors.
/// A C# script on the scene root contributes its subscriptions to the same session.
/// </summary>
/// <param name="path">The path of the scene.</param>
/// <param name="configure">Declares the bindings of the scene, or null for a scene without bindings.</param>
/// <typeparam name="T">The type of the model.</typeparam>
public class SceneBinding<T>(string path, Action<Node, BindingScope, T>? configure = null) : SceneBinding(path)
    where T : class
{
    /// <inheritdoc />
    public override Type ModelType => typeof(T);

    /// <summary>
    /// Binds a scene until it is freed, unbound or bound to another model. It pauses while the scene is out of the tree.
    /// </summary>
    /// <param name="view">The root node of the scene.</param>
    /// <param name="model">The model to display.</param>
    /// <exception cref="InvalidOperationException">The caller is off the Godot main thread, or a host or a parent scene owns the binding.</exception>
    public void Bind(Node view, T model) => BindTo(view, model, false);

    /// <inheritdoc />
    protected override void Configure(Node view, BindingScope scope, object model)
    {
        configure?.Invoke(view, scope, (T)model);
        (view as ICompiledBindings<T>)?.Configure(scope, (T)model);
    }
}
