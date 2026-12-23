namespace HanumanInstitute.GodotBindings.Compiled;

// Names a binding in an error: the node, the member it binds, and the metadata that declares it.
internal readonly record struct BindingDeclaration(Node Node, string? Member, WatchedBinding? Source)
{
    public override string ToString()
    {
        var node = !GodotObject.IsInstanceValid(Node) ? "a freed node" : Node.IsInsideTree() ? Node.GetPath().ToString() : Node.Name.ToString();
        return node + (Member == null ? "" : ", " + Member) + (Source == null ? "" : ", bound to " + Source);
    }
}
