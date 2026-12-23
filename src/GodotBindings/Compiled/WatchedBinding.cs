namespace HanumanInstitute.GodotBindings.Compiled;

// A declaration of a scene: the node, the name and the text of its metadata, and its place in the scene.
// Property is the one that shows the value, as Godot names it, or null when there is none.
internal class WatchedBinding(Node node, string name, string text, string place, string? property)
{
    internal Node Node { get; } = node;

    // Evaluates the binding, or null until the declaration starts it.
    internal BindingObserver? Observer { get; set; }

    // Describes the binding as it is now, or null when its node is out of the tree.
    internal BindingState? Read() =>
        !GodotObject.IsInstanceValid(Node) || !Node.IsInsideTree() ? null :
        new(Node.GetPath().ToString(), name, text, property == null ? "" : Node.GetIndexed(property) is { VariantType: not Variant.Type.Nil } value ? value.ToString() : "", State);

    private string State =>
        Observer == null ? "" :
        Observer.Failure ?? (Observer.IsMissing ? "No value" : Observer.IsNull ? "Null" : "Active");

    public override string ToString() => $"{text} ({place})";
}
