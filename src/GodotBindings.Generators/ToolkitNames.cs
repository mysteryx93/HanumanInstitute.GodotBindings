namespace HanumanInstitute.GodotBindings.Generators;

// The members that an MVVM toolkit generates in the same compiler pass, where no other generator sees them.
// Their names come from the fields and methods that carry the attributes of the toolkit.
internal static class ToolkitNames
{
    // Whether a toolkit generates a property from a field.
    internal static bool IsProperty(IFieldSymbol field) =>
        field.GetAttributes().Any(x => x.AttributeClass?.Name is "ObservablePropertyAttribute" or "ObservableProperty" or "ReactiveAttribute" or "Reactive");

    // Whether a toolkit generates a command from a method.
    internal static bool IsCommand(IMethodSymbol method) =>
        method.GetAttributes().Any(x => x.AttributeClass?.Name is "RelayCommandAttribute" or "RelayCommand" or "ReactiveCommandAttribute" or "ReactiveCommand");

    // The property of a field, such as Name for _name.
    internal static string Property(string field)
    {
        var name = (field.StartsWith("m_", StringComparison.Ordinal) ? field.Substring(2) : field).TrimStart('_');
        return name.Length == 0 ? "" : char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    // The command of a method, such as ShowPageCommand for ShowPage and ShowPageAsync.
    internal static string Command(string method) =>
        (method.EndsWith("Async", StringComparison.Ordinal) ? method.Substring(0, method.Length - 5) : method) + "Command";
}
