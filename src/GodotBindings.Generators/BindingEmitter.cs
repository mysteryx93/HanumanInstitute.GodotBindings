using static HanumanInstitute.GodotBindings.Generators.GodotBindingGenerator;

namespace HanumanInstitute.GodotBindings.Generators;

// Checks control targets, binding directions and conversions, then emits runtime calls.
internal partial class BindingEmitter(ISymbol view, INamedTypeSymbol model, Compilation compilation, INamedTypeSymbol? parent = null, Func<string, ITypeSymbol>? uniqueNode = null)
{
    // The runtime reads this many milliseconds as an edit that waits for the player to leave the control.
    private const int UntilFocusLeaves = -1;

    // The formats of the bindings emitted so far.
    internal List<LocalizedFormat> Formats { get; } = [];
    // The types of the items that find their scene in the running game.
    internal List<ITypeSymbol> SearchedItems { get; } = [];

    private int _index;
    // The nodes and members bound so far, and the code and node of the current declaration.
    private readonly HashSet<string> _claimed = [];
    private StringBuilder _code = new();
    private string _node = "";
    private int _paths;

    internal void AppendControl(StringBuilder code, ITypeSymbol type, BindingKind kind, string name, BindingOptions options, BindingOrigin origin)
    {
        var target = options.Target ?? DefaultTarget(type);
        var control = Start(code, origin, kind == BindingKind.Property ? options.Target != null ? origin.Property ?? target : GodotNames.ToGodot(target) : null);
        var member = kind switch
        {
            BindingKind.Property => "property " + target,
            BindingKind.Command => "signal " + (options.Signal ?? "Pressed"),
            _ => "items"
        };
        Claim(code, control, member);
        switch (kind)
        {
            case BindingKind.Property: Property(code, control, type, name, options); break;
            case BindingKind.Command: SignalCommand(code, control, type, Command(name), options); break;
            case BindingKind.Items: Items(code, control, type, Path(name), options); break;
            case BindingKind.Content: Content(code, control, Path(name), options); break;
        }
    }

    // Emits the variable of the node, and the declaration of the bindings that follow, as errors and the debugger show it.
    internal string Start(StringBuilder code, BindingOrigin origin, string? property)
    {
        _code = code;
        _node = origin.Expression;
        var control = "control" + ++_index;
        code.AppendLine($"            var {control} = {origin.Expression};");
        code.AppendLine(
            $"            scope.Declare({control}, {Literal(origin.Name)}, {Literal(origin.Text)}, {Literal(origin.Place)}{(property == null ? "" : ", " + Literal(property))});");
        return control;
    }

    private static string Literal(string? text) => text == null ? "null" : SymbolDisplay.FormatLiteral(text, true);

    // Reserves a member of the node for one declaration. The runtime also checks the declarations of its script.
    private void Claim(StringBuilder code, string control, string member)
    {
        if (!_claimed.Add(_node + "|" + member))
        {
            throw new BindingDeclarationException($"Another declaration already binds the {member} of this node.");
        }
        code.AppendLine($"            scope.Claim({control}, {Literal(member)});");
    }

    // Resolve a model path in the consumer's compilation.
    private BindingPath Path(string? path) =>
        path?.StartsWith("%", StringComparison.Ordinal) == true ? NodePath(path) : new(model, path ?? "", compilation, view, parent);

    // Resolves a property of a node with a unique name, such as %Details.button_pressed, and follows the signal that reports its edits.
    private BindingPath NodePath(string path)
    {
        var dot = path.IndexOf('.');
        if (dot < 0 || uniqueNode == null)
        {
            throw new BindingDeclarationException($"'{path}' reads another node. Name one of its properties, such as {(dot < 0 ? path : "%Details")}.button_pressed.");
        }
        var (node, name) = (path.Substring(0, dot), path.Substring(dot + 1));
        var type = uniqueNode(node.Substring(1));
        var member = GodotNames.Property(type, name);
        if (BindingPath.FindProperty(type, member) is not { GetMethod: { } getter } property || !compilation.IsSymbolAccessibleWithin(getter, view))
        {
            throw new BindingDeclarationException($"'{path}': '{name}' is not a property of {type.Name}.");
        }
        var signal = EditSignal(type, member) ??
            throw new BindingDeclarationException($"'{path}' can't be followed. Bind a property that the player edits, such as button_pressed, value or text of a text box.");
        var index = ++_paths;
        _code.AppendLine($"            var node{index} = view.GetNode<{TypeName(type)}>({Literal(node)});");
        _code.AppendLine($"            global::System.Func<global::System.Action, global::System.Action> follow{index} = {Listener("node" + index, signal.Event, signal.Argument, "changed()", "changed")};");
        return new(name, property.Type, $"node{index}.@{member}", $"watch.TrackSignal(node{index}, follow{index}); ");
    }

    // The type of a value that is present: the type itself, or the one inside a nullable value type.
    private static ITypeSymbol Underlying(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;

    private IMethodSymbol EventSignature(ITypeSymbol type, string name, bool godotSignal)
    {
        if (SyntaxFacts.IsValidIdentifier(name))
        {
            foreach (var current in EventOwners(type))
            {
                var member = current.GetMembers(name).OfType<IEventSymbol>().FirstOrDefault();
                var signature = member is { IsStatic: false, Type: INamedTypeSymbol handler } && compilation.IsSymbolAccessibleWithin(member, view)
                    ? handler.DelegateInvokeMethod
                    : null;
                // Godot generates same-project signal events in the same compiler pass.
                if (member == null && godotSignal)
                {
                    signature = current.GetTypeMembers(name + "EventHandler").FirstOrDefault(d =>
                        d.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Godot.SignalAttribute"))?.DelegateInvokeMethod;
                }
                if (signature is { ReturnsVoid: true } && signature.Parameters.All(p => p.RefKind == RefKind.None))
                {
                    return signature;
                }
            }
        }
        throw new BindingDeclarationException($"'{name}' requires an accessible instance event with a void delegate on {type.Name}.");
    }

    private static IEnumerable<INamedTypeSymbol> EventOwners(ITypeSymbol type)
    {
        for (var current = type as INamedTypeSymbol; current != null; current = current.BaseType) { yield return current; }
        if (type.TypeKind == TypeKind.Interface)
        {
            foreach (var owner in type.AllInterfaces) { yield return owner; }
        }
    }

    private static string Arguments(IMethodSymbol signature) =>
        string.Join(", ", signature.Parameters.Select((p, i) => $"{TypeName(p.Type)} arg{i}"));

    private static string Listener(string owner, string name, string args, string call, string parameter) =>
        $"{parameter} => {{ void Handle({args}) => {call}; {owner}.@{name} += Handle; return () => {owner}.@{name} -= Handle; }}";

    // A dotted path names the event on the object its property path currently reaches.
    internal void Subscribe(StringBuilder code, ISymbol member, AttributeData attr)
    {
        var name = attr.ConstructorArguments.FirstOrDefault().Value as string ?? "";
        var split = name.Length - BindingPath.Split(name, '.').Last().Length - 1;
        var ownerPath = split < 0 ? null : Path(name.Substring(0, split));
        ITypeSymbol owner = model;
        if (ownerPath != null)
        {
            owner = ownerPath.Type ?? throw new BindingDeclarationException($"'{ownerPath.Name}' in '{name}' must be a declared property so its event can be checked.");
            if (!owner.IsReferenceType)
            {
                throw new BindingDeclarationException($"'{name}' requires a reference-type event owner.");
            }
            name = name.Substring(split + 1);
        }
        var signature = EventSignature(owner, name, false);
        if (member is not IMethodSymbol method || method.IsStatic || method.IsGenericMethod || !method.ReturnsVoid ||
            method.Parameters.Length != 0 && (method.Parameters.Length != signature.Parameters.Length ||
                                              !method.Parameters.Zip(
                                                  signature.Parameters,
                                                  (target, source) => target.RefKind == RefKind.None &&
                                                                      Converts(source.Type, target.Type)).All(x => x)))
        {
            throw new BindingDeclarationException($"{member.Name} must be an instance void method accepting the arguments of {name} or no arguments.");
        }
        var values = string.Join(", ", method.Parameters.Select((p, i) => $"({TypeName(p.Type)})arg{i}"));
        var call = $"dispatch(() => this.@{method.Name}({values}))";
        // The model itself is a fixed owner. A path follows the object it currently reaches.
        var ownerType = TypeName(owner.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
        var listener = Listener("owner", name, Arguments(signature), call, "(owner, dispatch)");
        code.AppendLine($"            scope.Subscribe<{ownerType}>({ownerPath?.Reader() ?? "_ => model"}, {listener});");
    }

    private static bool IsNullableValue(ITypeSymbol type) => !SymbolEqualityComparer.Default.Equals(Underlying(type), type);

    // Convert between numeric types, or between an enum and its number. A fraction rounds to a whole number.
    private string? Cast(ITypeSymbol from, ITypeSymbol to, string expression)
    {
        var conversion = compilation.ClassifyConversion(from, to);
        if (!conversion.Exists || !(conversion.IsNumeric || conversion.IsEnumeration))
        {
            return null;
        }
        var rounds = IsFractional(from) && !IsFractional(to);
        return $"unchecked(({TypeName(to)}){(rounds ? $"global::System.Math.Round({expression})" : $"({expression})")})";
    }

    private static bool IsFractional(ITypeSymbol type) =>
        type.SpecialType is SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal;

    private bool Writable(IPropertySymbol property) => property.SetMethod is { IsInitOnly: false } setter && compilation.IsSymbolAccessibleWithin(setter, view);

    private bool Converts(ITypeSymbol from, ITypeSymbol to) => compilation.ClassifyConversion(from, to).IsImplicit;

    // Select the conventional editable or display property for built-in Godot controls.
    private static string DefaultTarget(ITypeSymbol type) =>
        Derives(type, "Godot.OptionButton") ? "Selected" :
        Derives(type, "Godot.Range") ? "Value" :
        Derives(type, "Godot.TextureRect") ? "Texture" :
        Derives(type, "Godot.CheckBox") || Derives(type, "Godot.CheckButton") ? "ButtonPressed" :
        Derives(type, "Godot.ColorPickerButton") || Derives(type, "Godot.ColorPicker") ? "Color" :
        Derives(type, "Godot.TabContainer") || Derives(type, "Godot.TabBar") ? "CurrentTab" :
        Derives(type, "Godot.FoldableContainer") ? "Folded" : "Text";

    // Match each editable target to the Godot signal that reports a user edit.
    private static (string Event, string Argument)? EditSignal(ITypeSymbol type, string property) => property switch
    {
        "Text" when Derives(type, "Godot.LineEdit") => ("TextChanged", "string text"),
        "Text" when Derives(type, "Godot.TextEdit") => ("TextChanged", ""),
        "Value" when Derives(type, "Godot.Range") => ("ValueChanged", "double value"),
        "ButtonPressed" when Derives(type, "Godot.BaseButton") => ("Toggled", "bool pressed"),
        "Selected" when Derives(type, "Godot.OptionButton") => ("ItemSelected", "long index"),
        "Color" when Derives(type, "Godot.ColorPickerButton") || Derives(type, "Godot.ColorPicker") => ("ColorChanged", "global::Godot.Color color"),
        "CurrentTab" when Derives(type, "Godot.TabContainer") || Derives(type, "Godot.TabBar") => ("TabChanged", "long tab"),
        "Folded" when Derives(type, "Godot.FoldableContainer") => ("FoldingChanged", "bool folded"),
        _ => null
    };
}
