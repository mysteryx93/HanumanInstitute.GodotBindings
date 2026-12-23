using System.ComponentModel;
using System.Linq;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Writes the properties that a binding knows by their Godot name or path, such as theme_override_colors/font_color or a variable of a GDScript script.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class TargetPath
{
    // The declarations whose path is already checked, and the problems already reported, as a list creates the same scene for each item.
    private static readonly HashSet<string> s_checked = [];

    /// <summary>
    /// Writes a property, unless it already holds the value.
    /// </summary>
    /// <param name="node">The bound node.</param>
    /// <param name="path">The name or the path of the property.</param>
    /// <param name="value">The value.</param>
    /// <typeparam name="T">The type of the value, which Godot can store.</typeparam>
    public static void Set<[MustBeVariant] T>(Node node, NodePath path, T value)
    {
        // A resource along the path can be another one than before, so the value is compared with what the node holds now.
        var shown = node.GetIndexed(path);
        var next = Variant.From(value);
        // A fraction read as a whole number would look equal to the number below it.
        var isEqual = shown.VariantType == Variant.Type.Float && next.VariantType == Variant.Type.Int
            ? shown.AsDouble().Equals(next.AsDouble())
            : shown.VariantType != Variant.Type.Nil && EqualityComparer<T>.Default.Equals(shown.As<T>(), value);
        if (!isEqual)
        {
            node.SetIndexed(path, next);
        }
    }

    // Finds a mistake in a property path, such as theme_override_colors/font_colr. Godot ignores one without an error.
    internal static void Check(Node node, NodePath path, in BindingDeclaration declaration)
    {
        if (!OS.IsDebugBuild() || !s_checked.Add($"{node.GetClass()} {declaration.Source}"))
        {
            return;
        }
        var names = path.GetAsPropertyPath();
        GodotObject? owner = node;
        // A later part can be a component of a value, such as position:x, or belong to a resource that isn't assigned yet.
        for (var i = 0; i < names.GetSubNameCount() && owner != null; i++)
        {
            var name = names.GetSubName(i);
            if (owner is ShaderMaterial { Shader: null })
            {
                return;
            }
            if (!owner.GetPropertyList().Any(x => x["name"].AsString() == name))
            {
                Warn(declaration, $"{owner.GetClass()} has no property '{name}'");
                return;
            }
            owner = owner.Get(name) is { VariantType: Variant.Type.Object } value ? value.AsGodotObject() : null;
        }
    }

    // Reports a member that a node doesn't have, once for each declaration and problem, and only in a debug run.
    internal static void WarnOnce(Node node, in BindingDeclaration declaration, string problem)
    {
        if (OS.IsDebugBuild() && s_checked.Add($"{node.GetClass()} {declaration.Source} {problem}"))
        {
            Warn(declaration, $"{node.GetClass()} {problem}");
        }
    }

    private static void Warn(in BindingDeclaration declaration, string problem) =>
        GD.PushWarning($"Binding on {declaration}: {problem}, so this binding does nothing.");
}
