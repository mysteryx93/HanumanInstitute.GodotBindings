using static HanumanInstitute.GodotBindings.Generators.GodotBindingGenerator;

namespace HanumanInstitute.GodotBindings.Generators;

// Emits the commands that signals run: ICommand properties, and methods of the model.
internal partial class BindingEmitter
{
    // The command a declaration runs: an ICommand property, or a method of the model that runs as a command.
    private sealed class CommandTarget(string name, string reader, IMethodSymbol? method, ITypeSymbol? parameter, bool takesNone)
    {
        internal string Name { get; } = name;
        // Reads the command and reports each path segment it observes.
        internal string Reader { get; } = reader;
        internal IMethodSymbol? Method { get; } = method;
        // The type of the parameter, or null when the command takes none or doesn't tell.
        internal ITypeSymbol? Parameter { get; } = parameter;
        internal bool TakesNone { get; } = takesNone;
    }

    // Resolves a command property, or else a method of that name. A property requires ICommand, even when its declared type is a
    // toolkit-specific implementation.
    private CommandTarget Command(string name)
    {
        if (MethodCommand(name) is { } method)
        {
            return method;
        }
        var path = Path(name);
        if (path.Type is { } type && !Converts(type, compilation.GetTypeByMetadataName("System.Windows.Input.ICommand")!))
        {
            throw new BindingDeclarationException($"{path.Name} must implement ICommand.");
        }
        var pending = path.Type == null ? PendingCommand(path) : null;
        var parameter = pending == null ? ParameterType(path) :
            pending.Parameters.FirstOrDefault(x => x.Type.ToDisplayString() != "System.Threading.CancellationToken")?.Type;
        return new(path.Name, path.Reader(), null, parameter, pending != null && parameter == null);
    }

    // A method runs as a command when its owner has no property of that name, as in Avalonia. It takes no parameter or one.
    // A method named Can and its name, which takes an object parameter and returns bool, enables it, and DependsOn
    // on that method names the properties after whose change it is asked again.
    private CommandTarget? MethodCommand(string name)
    {
        var methodName = BindingPath.Split(name, '.').Last();
        var dot = name.Length - methodName.Length - 1;
        if (!SyntaxFacts.IsValidIdentifier(methodName))
        {
            return null;
        }
        var owner = dot < 0 ? null : Path(name.Substring(0, dot));
        var ownerType = owner == null ? model : owner.Type;
        if (ownerType == null || BindingPath.FindProperty(ownerType, methodName) != null)
        {
            return null;
        }
        var candidates = Methods(ownerType, methodName);
        if (candidates.Count == 0)
        {
            return null;
        }
        if (candidates.Count > 1 || candidates[0].IsGenericMethod || candidates[0].Parameters.Length > 1)
        {
            throw new BindingDeclarationException($"{methodName} runs as a command with one method that takes no parameter or one.");
        }
        var method = candidates[0];
        var enabling = Methods(ownerType, "Can" + methodName);
        var can = enabling.Count == 0 ? null :
            enabling.FirstOrDefault(x => x.Parameters.Length == 1 && x.Parameters[0].Type.SpecialType == SpecialType.System_Object &&
                                         x.ReturnType.SpecialType == SpecialType.System_Boolean && !x.IsGenericMethod) ??
            throw new BindingDeclarationException($"Can{methodName} must take an object parameter and return bool to enable {methodName}.");
        var tracks = new StringBuilder();
        foreach (var attribute in can?.GetAttributes().Where(x => x.AttributeClass?.Name == "DependsOnAttribute") ?? [])
        {
            if (attribute.ConstructorArguments.FirstOrDefault().Value is not string property)
            {
                throw new BindingDeclarationException($"DependsOn on Can{methodName} names a property.");
            }
            if (BindingPath.FindProperty(ownerType, property) == null && !BindingPath.HasPartialDeclaration(ownerType))
            {
                throw new BindingDeclarationException($"DependsOn on Can{methodName} names {property}, which {ownerType.Name} doesn't declare.");
            }
            tracks.Append($"watch.Track(target, {SymbolDisplay.FormatLiteral(property, true)}); ");
        }
        var argument = method.Parameters.Length == 0 ? "" : $"global::{Compiled}.MethodCommand.Argument<{TypeName(method.Parameters[0].Type)}>(parameter)";
        var call = $"target.@{methodName}({argument})";
        // A task reports its failure on the Godot thread, as an event handler would.
        if (IsTask(method.ReturnType))
        {
            call = $"global::{Compiled}.MethodCommand.Observe({call})";
        }
        // A path without a value gives no number to run with.
        var conditions = new[]
        {
            RequiredValue(method) is { } value ? $"parameter is {TypeName(value)}" : "",
            can == null ? "" : $"target.@{can.Name}(parameter)"
        }.Where(x => x.Length > 0).ToArray();
        var enable = conditions.Length == 0 ? "" : $", parameter => {string.Join(" && ", conditions)}";
        var body = $"{tracks}return new global::{Compiled}.MethodCommand(parameter => {call}{enable});";
        var reader = owner == null ? $"watch => {{ var target = model; {body} }}" : owner.Reader(then: body);
        return new(methodName, reader, method, method.Parameters.FirstOrDefault()?.Type, method.Parameters.Length == 0);

        static bool IsTask(ITypeSymbol type)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                if (current.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks" && current.Name is "Task" or "ValueTask")
                {
                    return true;
                }
            }
            return false;
        }
    }

    // The accessible instance methods of a name, from the most derived type that declares one, as a C# call finds them.
    private List<IMethodSymbol> Methods(ITypeSymbol type, string name)
    {
        IEnumerable<ITypeSymbol> types = type.TypeKind == TypeKind.Interface ? new[] { type }.Concat(type.AllInterfaces) : Bases(type);
        foreach (var current in types)
        {
            var methods = current.GetMembers(name).OfType<IMethodSymbol>()
                .Where(x => !x.IsStatic && x.MethodKind == MethodKind.Ordinary && compilation.IsSymbolAccessibleWithin(x, view)).ToList();
            if (methods.Count > 0)
            {
                return methods;
            }
        }
        return [];

        static IEnumerable<ITypeSymbol> Bases(ITypeSymbol type)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                yield return current;
            }
        }
    }

    private void SignalCommand(StringBuilder code, string control, ITypeSymbol type, CommandTarget command, BindingOptions options)
    {
        var read = command.Reader;
        var parameter = options.ParameterPath is string p ? Path(p) : null;
        var value = options.Parameter;
        if (value != null && parameter != null)
        {
            throw new BindingDeclarationException("Use Parameter or ParameterPath, not both.");
        }
        if (command.TakesNone && (value != null || command.Method != null && parameter != null))
        {
            throw new BindingDeclarationException($"{command.Name} takes no parameter.");
        }
        var argument = value != null ? $"_ => {ParameterValue(command, value)}" : parameter?.Reader() ?? "null";
        if (options.Signal is not string name)
        {
            if (!Derives(type, "Godot.BaseButton"))
            {
                throw new BindingDeclarationException("data_command requires a BaseButton, or a signal such as data_command_text_submitted.");
            }
            CheckParameter(command, parameter?.Type);
            RequireParameter(command, argument != "null");
            code.AppendLine($"            scope.Command({control}, {read}, {argument});");
            return;
        }
        if (options.HasUnseenMembers && !HasEvent(type, name))
        {
            CheckParameter(command, parameter?.Type);
            var received = argument == "null" ? SignalArgument(command) : "null";
            code.AppendLine($"            scope.SignalCommand({read}, {argument}, invoke => scope.Listen({control}, {Literal(name)}, supplied => invoke({received})), null, {control});");
            return;
        }
        var signature = EventSignature(type, name, true);
        if (signature.Parameters.Length > 1 && parameter == null && value == null)
        {
            throw new BindingDeclarationException($"{name} has multiple arguments. Supply Parameter or ParameterPath.");
        }
        RequireParameter(command, argument != "null" || signature.Parameters.Length > 0);
        var payload = signature.Parameters.Length == 1 ? "arg0" : "null";
        if (parameter != null)
        {
            CheckParameter(command, parameter.Type);
        }
        else if (value == null && signature.Parameters.FirstOrDefault()?.Type is { } supplied)
        {
            // Godot reports numbers as double or long, which the command can take as another number or an enum.
            if (command.Parameter is { } expected && !SymbolEqualityComparer.Default.Equals(supplied, Underlying(expected)) &&
                Cast(supplied, Underlying(expected), payload) is { } converted)
            {
                payload = converted;
            }
            else
            {
                CheckParameter(command, supplied);
            }
        }
        var button = Derives(type, "Godot.BaseButton") && (signature.Parameters.Length == 0 || parameter != null || value != null) ? control : "null";
        var listener = Listener(control, name, Arguments(signature), $"invoke({payload})", "invoke");
        code.AppendLine($"            scope.SignalCommand({read}, {argument}, {listener}, {button}, {control});");
    }

    private bool HasEvent(ITypeSymbol type, string name) =>
        EventOwners(type).Any(x => x.GetMembers(name).OfType<IEventSymbol>().Any(e => compilation.IsSymbolAccessibleWithin(e, view)));

    // Converts the first argument of a signal known by name to the parameter of the command. A command that doesn't tell its type receives the value as Godot stores it.
    private static string SignalArgument(CommandTarget command)
    {
        if (command.TakesNone)
        {
            return "null";
        }
        if (command.Parameter is not { SpecialType: not SpecialType.System_Object } expected)
        {
            return "supplied.Obj";
        }
        var type = Underlying(expected);
        return IsVariant(type)
            ? $"supplied.VariantType == global::Godot.Variant.Type.Nil ? null : supplied.As<{TypeName(type)}>()"
            : throw new BindingDeclarationException($"{command.Name} expects {type.Name}, which a signal can't give. Use Parameter or ParameterPath.");
    }

    // Convert a value written in the scene to the parameter type of the command. An ICommand that doesn't tell its type receives the text.
    private static string ParameterValue(CommandTarget command, string text) =>
        command.Parameter is not { SpecialType: not SpecialType.System_Object } expected
            ? SymbolDisplay.FormatLiteral(text, true)
            : OptionLiteral.Emit(expected, text) ??
              throw new BindingDeclarationException($"'{text}' is not a valid {expected.ToDisplayString()} for {command.Name}.");

    // The method of a command that a toolkit generates. It makes ShowPageCommand from ShowPage, ShowPageAsync or OnShowPage in the same compiler pass.
    private static IMethodSymbol? PendingCommand(BindingPath command)
    {
        for (var current = command.PendingOwner; current != null; current = current.BaseType)
        {
            var method = current.GetMembers().OfType<IMethodSymbol>().FirstOrDefault(m =>
                ToolkitNames.IsCommand(m) &&
                (ToolkitNames.Command(m.Name) == command.Name || (m.Name.StartsWith("On", StringComparison.Ordinal) && ToolkitNames.Command(m.Name.Substring(2)) == command.Name)));
            if (method != null)
            {
                return method;
            }
        }
        return null;
    }

    // ICommand erases its parameter type. Known generic command contracts retain it in metadata.
    private static ITypeSymbol? ParameterType(BindingPath command)
    {
        if (command.Type is not INamedTypeSymbol type)
        {
            return null;
        }
        var candidates = new List<INamedTypeSymbol>(type.AllInterfaces);
        for (var current = type; current != null; current = current.BaseType) { candidates.Add(current); }
        var contract = candidates.FirstOrDefault(c => c.IsGenericType &&
                                                      ((c.ContainingNamespace.ToDisplayString() == "CommunityToolkit.Mvvm.Input" &&
                                                        c.MetadataName is "IRelayCommand`1" or "IAsyncRelayCommand`1") ||
                                                       (c.ContainingNamespace.ToDisplayString() == "ReactiveUI" && c.MetadataName == "ReactiveCommand`2")));
        return contract?.TypeArguments[0];
    }

    private void CheckParameter(CommandTarget command, ITypeSymbol? supplied)
    {
        if (supplied == null || command.Parameter is not { } expected)
        {
            return;
        }
        var conversion = compilation.ClassifyConversion(supplied, expected);
        var nullableTarget = expected is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable &&
                             SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], supplied);
        if (!conversion.IsIdentity && !conversion.IsBoxing && !(conversion.IsImplicit && conversion.IsReference) && !nullableTarget)
        {
            throw new BindingDeclarationException($"{command.Name} expects {expected.Name} but receives {supplied.Name}.");
        }
    }

    // A method that takes a value, such as a number, has nothing to run with when neither the declaration nor the signal gives one.
    private static void RequireParameter(CommandTarget command, bool isSupplied)
    {
        if (!isSupplied && RequiredValue(command.Method) is { } type)
        {
            throw new BindingDeclarationException($"{command.Name} requires {(type.Name[0] is 'A' or 'E' or 'I' or 'O' or 'U' ? "an" : "a")} {type.Name}. Set Parameter or ParameterPath.");
        }
    }

    // The type of the parameter of a method that can't take null for it, or null.
    private static ITypeSymbol? RequiredValue(IMethodSymbol? method) =>
        method?.Parameters.FirstOrDefault()?.Type is { IsValueType: true } type && !IsNullableValue(type) ? type : null;
}
