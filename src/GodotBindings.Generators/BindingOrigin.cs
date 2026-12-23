namespace HanumanInstitute.GodotBindings.Generators;

// A declaration as the game shows it: the node, the name and the text of the metadata, and its place in the scene.
internal class BindingOrigin(string expression, string name, string text, string place, string? property)
{
    // The C# expression that finds the node.
    internal string Expression { get; } = expression;
    internal string Name { get; } = name;
    internal string Text { get; } = text;
    internal string Place { get; } = place;
    // The name of the bound property as Godot knows it, or null for the main property.
    internal string? Property { get; } = property;
}
