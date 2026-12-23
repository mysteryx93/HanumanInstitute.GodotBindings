namespace HanumanInstitute.GodotBindings.Generators;

// The options of a declaration, already checked for its kind, and what the generator knows about its node and its item scene.
internal class BindingOptions
{
    private readonly Dictionary<string, object> _declared = [];

    // The scene that displays the items, as its generated member binds it.
    internal class ItemTemplate(string bind, ITypeSymbol model, ITypeSymbol? parent)
    {
        internal string Bind { get; } = bind;
        internal ITypeSymbol Model { get; } = model;
        internal ITypeSymbol? Parent { get; } = parent;
    }

    internal string? Target => Text("Target");
    internal string? Signal => Text("Signal");
    internal int Mode => Number("Mode");
    internal int Delay => Number("Delay");
    internal string? Format => Text("Format");
    internal string? Plural => Text("Plural");
    internal string? Context => Text("Context");
    internal string? Culture => Text("Culture");
    internal string? FallbackValue => Text("FallbackValue");
    internal string? TargetNullValue => Text("TargetNullValue");
    internal INamedTypeSymbol? Converter => Get("Converter") as INamedTypeSymbol;
    internal string? ConverterParameter => Text("ConverterParameter");
    internal string? Parameter => Text("Parameter");
    internal string? ParameterPath => Text("ParameterPath");
    internal string? Scene => Text("Scene");
    internal string? ItemCommand => Text("ItemCommand");
    internal string? ContextPath => Text("ContextPath");
    internal string? SelectedItem => Text("SelectedItem");
    internal string? SelectedItems => Text("SelectedItems");
    internal string? ItemValuePath => Text("ItemValuePath");
    internal int RowHeight => Number("RowHeight");
    internal int ItemWidth => Number("ItemWidth");
    internal INamedTypeSymbol? Instance => Get("Instance") as INamedTypeSymbol;

    // Whether the build can't see every member of the node, so that a name it doesn't find is looked up while the game runs.
    internal bool HasUnseenMembers { get; set; }

    // The bindings of the item scene, or null when the build doesn't have them.
    internal ItemTemplate? Template { get; set; }

    internal void Set(string name, object value) => _declared[name] = value;

    // The text of an option, or null when the scene doesn't declare it.
    internal string? Text(string name) => Get(name) as string;

    // The first of some options that the scene declares, or null.
    internal string? FirstOf(params string[] names) => names.FirstOrDefault(_declared.ContainsKey);

    private int Number(string name) => Get(name) as int? ?? 0;

    private object? Get(string name) => _declared.TryGetValue(name, out var value) ? value : null;
}
