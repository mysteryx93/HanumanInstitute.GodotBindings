namespace HanumanInstitute.GodotBindings.Generators;

// Finds the C# member of a node that scene metadata names as Godot does, such as tooltip_text for TooltipText.
// A member that a script declares keeps the name it has in C#, as Godot shows it unchanged.
internal static class GodotNames
{
    // The C# name of a property. A name that isn't found returns unchanged, and so does a path such as theme_override_colors/font_color.
    internal static string Property(ITypeSymbol type, string name) => Find<IPropertySymbol>(type, name, "property");

    // The C# name of a signal's event. A name that isn't found returns unchanged, as the event of a script can be generated in this pass.
    internal static string Signal(ITypeSymbol type, string name) => Find<IEventSymbol>(type, name, "signal");

    private static string Find<T>(ITypeSymbol type, string name, string kind)
        where T : class, ISymbol
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            var isGodot = current.ContainingNamespace?.ToDisplayString() == "Godot";
            if (!isGodot && current.GetMembers(name).OfType<T>().Any())
            {
                return name;
            }
            // The C# names differ in more than underscores: gi_mode is GIMode, and uv is UV.
            var member = isGodot ? current.GetMembers().OfType<T>().FirstOrDefault(x => Matches(x.Name, name)) : null;
            if (member != null)
            {
                return !name.Any(char.IsUpper) ? member.Name :
                    throw new BindingDeclarationException($"Use '{ToGodot(member.Name)}', the name that Godot gives to this {kind}, instead of '{name}'.");
            }
        }
        return name;
    }

    private static bool Matches(string member, string name) =>
        string.Equals(member, name.Replace("_", ""), StringComparison.OrdinalIgnoreCase);

    // Writes a C# name as Godot does.
    internal static string ToGodot(string name) =>
        string.Concat(name.Select((x, i) => i > 0 && char.IsUpper(x) && !char.IsUpper(name[i - 1]) ? "_" + char.ToLowerInvariant(x) : char.ToLowerInvariant(x).ToString()));
}
