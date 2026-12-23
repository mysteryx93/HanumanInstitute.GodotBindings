using System.Collections.Immutable;
using static HanumanInstitute.GodotBindings.Generators.GodotBindingGenerator;

namespace HanumanInstitute.GodotBindings.Generators;

// Emits the properties of a node that show a value of the model, and write the edits of the player.
internal partial class BindingEmitter
{
    // Validate the read and write sides independently before binding their native signal.
    // Several comma-separated paths display their values together, as a ValueTuple, through a format or a converter.
    private void Property(StringBuilder code, string control, ITypeSymbol type, string name, BindingOptions options)
    {
        // A leading ! binds the opposite of a flag.
        var negate = name.StartsWith("!", StringComparison.Ordinal);
        var paths = BindingPath.Split(negate ? name.Substring(1) : name, ',').Select(x => Path(x.Trim())).ToList();
        var several = paths.Count > 1;
        var path = paths[0];
        if (several && (negate || paths.Count > 7))
        {
            throw new BindingDeclarationException(negate ? "Reverse a single bool, without other values." : "Bind at most 7 values together.");
        }
        var targetName = options.Target ?? DefaultTarget(type);
        var target = BindingPath.FindProperty(type, targetName);
        // A Godot property path, such as theme_override_colors/font_color or material:albedo_color, reaches what C# doesn't declare.
        var isPath = target == null && targetName.IndexOfAny(['/', ':']) >= 0;
        // The game finds the members of a GDScript script or of a native extension by name.
        var isUnseen = target == null && !isPath && options.HasUnseenMembers && options.Target != null;
        var byName = isPath || isUnseen;
        if (target == null && !byName)
        {
            throw new BindingDeclarationException($"'{targetName}' is not a property of {type.Name}.");
        }
        var displays = several ? "Several values only display." : path.IsNode ? "A property of another node only displays." : isPath ? $"{targetName} only displays its value." : null;
        var (mode, native, signal, unseenSignal) = Direction(type, path, targetName, byName, displays, options);
        var edits = mode is 2 or 4;
        if (isUnseen && edits && signal == null)
        {
            throw new BindingDeclarationException($"The build can't see how the player edits '{targetName}'. Set Signal to the signal that reports it, or use Mode=OneWay.");
        }
        if (mode < 1 || mode > 4 || (target != null && mode != 4 && !Writable(target)) ||
            (edits && (path.IsReadOnly(Writable) || !isUnseen && (target!.GetMethod == null || !compilation.IsSymbolAccessibleWithin(target.GetMethod, view)) ||
                       !signal.HasValue)))
        {
            throw new BindingDeclarationException($"Cannot bind {path.Name} to {type.Name}.{targetName} in this direction. Check the setters and the control's edit signal.");
        }
        var delay = options.Delay;
        if (delay != 0 && (!edits || options.Signal != null))
        {
            throw new BindingDeclarationException(edits ? "Use Delay or Signal, not both." : "Delay waits before writing an edit, but this binding only displays its value.");
        }
        var source = several ? Tuple(paths) : path.Type;
        var format = options.Format;
        var plural = options.Plural;
        var context = options.Context;
        // A format makes a text of the value for a property whose type the build doesn't know.
        var targetType = target?.Type ?? (format == null ? null : compilation.GetSpecialType(SpecialType.System_String));
        if (context != null && format == null)
        {
            throw new BindingDeclarationException("Context requires Format, whose translation it chooses.");
        }
        var culture = Culture(code, options);
        var fallback = options.FallbackValue;
        var nullValue = options.TargetNullValue;
        var converter = options.Converter;
        var parameter = options.ConverterParameter;
        if (parameter != null && converter == null)
        {
            throw new BindingDeclarationException("ConverterParameter requires a Converter.");
        }
        if (negate && (converter != null || targetType?.SpecialType != SpecialType.System_Boolean || source is not (null or { SpecialType: SpecialType.System_Boolean })))
        {
            throw new BindingDeclarationException($"Use !{path.Name} from a bool property to a bool target, without a converter.");
        }
        if (several && format == null && converter == null)
        {
            throw new BindingDeclarationException("Show several values with a Format on a text property, or combine them with a Converter.");
        }
        if (several && nullValue != null && converter == null)
        {
            throw new BindingDeclarationException("TargetNullValue replaces a single value. A format of several values shows a null one as empty.");
        }
        var contract = converter == null ? null : Contract(converter, source, format == null ? targetType : null, edits);
        // A converter combines several values into one, or returns the values of a tuple.
        var values = contract == null ? paths.Count : contract.TypeArguments[1] is INamedTypeSymbol { IsTupleType: true } tuple ? tuple.TupleElements.Length : 1;
        CheckFormat(format, plural, path, values, edits, targetType);
        if (format != null)
        {
            Formats.Add(new(format, plural, context ?? "", values));
        }

        // The value to show for the one of the path, called value. It is null when the result is null.
        var takesNull = source == null || !source.IsValueType || !SymbolEqualityComparer.Default.Equals(Underlying(source), source);
        var given = source == null ? null : Underlying(source);
        var value = "value";
        var back = isUnseen ? $"{control}.Get({Literal(targetName)})" : $"{control}.@{targetName}";
        var localized = false;
        // Whether the expression reads a value that isn't null, called present, instead of value.
        var needsPresent = false;
        var canBeNull = takesNull && !several;
        if (negate)
        {
            value = "!value";
            back = "!" + back;
            canBeNull = false;
        }
        else if (contract != null)
        {
            var instance = "converter" + _index;
            code.AppendLine($"            {TypeName(contract)} {instance} = {Create(converter!, parameter)};");
            var cultureArgument = culture ?? "global::HanumanInstitute.GodotLocalization.GodotLanguage.Culture";
            needsPresent = canBeNull && !AcceptsNull(contract.TypeArguments[0]);
            value = $"{instance}.Convert({(needsPresent ? "present" : "value")}, {cultureArgument})";
            localized = true;
            canBeNull = needsPresent || AcceptsNull(contract.TypeArguments[1]);
            if (format != null)
            {
                // The formatted text, and not the converted value, reaches the property.
                var text = Text(code, control, format, plural, culture, context);
                value = plural == null ? $"{text}.Format({value})" : $"{text}.Format({value}, {(needsPresent ? "present" : "value")})";
                canBeNull = true;
            }
            else
            {
                targetType = contract.TypeArguments[1];
            }
            back = $"{instance}.ConvertBack({Unseen(contract.TypeArguments[1])}, {cultureArgument})";
        }
        else if (!edits && targetType?.SpecialType == SpecialType.System_String && (format != null || source?.SpecialType != SpecialType.System_String))
        {
            value = $"{Text(code, control, format, plural, culture, context)}.Format(value)";
            canBeNull = true;
            localized = true;
        }
        else if (edits && targetType?.SpecialType == SpecialType.System_String && source is { IsValueType: true } && IsParsable(given!))
        {
            // The player types a number or a date. A text that isn't one is refused.
            value = $"global::{Compiled}.BindingText.Show(value, {culture ?? "null"})";
            back = $"global::{Compiled}.BindingText.{(takesNull ? "ParseOptional" : "Parse")}<{TypeName(given!)}>({back}, {culture ?? "null"})";
            canBeNull = true;
            localized = true;
        }
        else if (source != null && targetType != null)
        {
            if (mode != 4 && !Converts(given!, targetType))
            {
                needsPresent = canBeNull;
                value = Cast(given!, targetType, needsPresent ? "present" : "value") ?? throw Unsupported(source);
            }
            else if (canBeNull && source.IsValueType)
            {
                needsPresent = true;
                value = "present";
            }
            if (edits && !Converts(targetType, source))
            {
                back = Cast(targetType, given!, back) ?? throw Unsupported(source);
            }
        }
        else if (source != null)
        {
            targetType = given;
            back = Unseen(given!);
            if (canBeNull && source.IsValueType)
            {
                needsPresent = true;
                value = "present";
            }
        }
        targetType ??= source ?? throw new BindingDeclarationException($"{path.Name} must be a declared property to bind {targetName}.");
        if (culture != null && !localized)
        {
            throw new BindingDeclarationException("Culture applies to text and converters.");
        }
        // A property can hold null when its type is a nullable value or a class, unless a script declares that class as never null.
        // Godot's own properties don't tell, and accept it.
        var declaredType = target?.Type;
        var holdsNull = declaredType is { IsValueType: true } ? IsNullableValue(declaredType) :
            targetType.IsReferenceType && declaredType?.NullableAnnotation != NullableAnnotation.NotAnnotated;
        var shows = holdsNull && declaredType is { IsValueType: true } ? declaredType :
            targetType.IsReferenceType && holdsNull ? targetType.WithNullableAnnotation(NullableAnnotation.Annotated) :
            Underlying(targetType);
        var nullDisplay = Shown(nullValue, "TargetNullValue");
        var missingDisplay = Shown(fallback, "FallbackValue");
        var display = "_ => true";
        var missing = "null";
        var assign = byName ? GodotPathAssign(code, control, targetName, shows) : PropertyAssign(code, control, targetName, target!);
        if (mode != 4)
        {
            code.AppendLine($"            void Show{_index}({TypeName(shows)} converted) {{ {assign} }}");
            if (needsPresent)
            {
                value = $"value is {{ }} present ? {(shows.IsValueType ? $"({TypeName(Underlying(shows))}?)" : "")}{value} : null";
            }
            display = canBeNull
                ? $"value => {{ if (({value}) is {{ }} shown) {{ Show{_index}(shown); return true; }} {nullDisplay} return false; }}"
                : $"value => {{ Show{_index}({value}); return true; }}";
            missing = paths.Any(x => x.CanMiss) ? $"() => {{ {missingDisplay} }}" : "null";
        }
        var write = edits ? path.Writer(back) : "null";
        // An edit that waits is only noted when the player makes it, and written later.
        var waits = delay > 0 || options.Signal == "FocusExited" && native.HasValue;
        var draft = waits ? EditListener(native!.Value) : "null";
        var listen = !edits || delay > 0 ? "null" : unseenSignal ? $"changed => scope.Listen({control}, {Literal(options.Signal)}, _ => changed())" :
            waits && Derives(type, "Godot.SpinBox") ? $"changed => global::{Compiled}.EditFocus.OnLeft({control}, () => {Edited()})" : EditListener(signal!.Value);
        var reconcile = targetName == "Text" && signal?.Event == "TextChanged" ? "false" : "true";
        var read = several ? Several(code, paths) : path.Reader(mode != 4);
        var typeArgument = source == null ? "" : $"<{TypeName(source)}>";
        code.AppendLine(
            $"            scope.BindProperty{typeArgument}({control}, (global::{Api}.BindingMode){mode}, {read}, {display}, {write}, {listen}, {reconcile}, " +
            $"{(localized ? "true" : "false")}, {missing}{(waits ? $", {draft}, {(delay > 0 ? delay : UntilFocusLeaves)}" : "")});");

        string EditListener((string Event, string Argument) x) => Listener(
            control,
            x.Event,
            x.Argument,
            Edited(),
            "changed");

        string Edited() => target?.ContainingType.ToDisplayString() == "Godot.Range" && targetName == "Value" ? $"range{_index}.Edited(changed)" : "changed()";

        // Reads a member known by name as the type to write back.
        string Unseen(ITypeSymbol expected) => isUnseen ? $"{back}.As<{TypeName(expected)}>()" : back;

        // The statement that shows the value of an option, or nothing without it: an empty text, no resource, or else the value of the scene.
        string Shown(string? option, string optionName)
        {
            if (option != null)
            {
                var type = shows.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
                return OptionLiteral.Emit(type, option) is { } literal ? $"Show{_index}({literal});" :
                    throw new BindingDeclarationException($"{optionName}: '{option}' is not a valid {type.ToDisplayString()} for {targetName}.");
            }
            if (shows.SpecialType == SpecialType.System_String)
            {
                return $"Show{_index}(\"\");";
            }
            if (holdsNull)
            {
                return $"Show{_index}(null);";
            }
            if (mode == 4 || !canBeNull && !paths.Any(x => x.CanMiss))
            {
                return "";
            }
            var authored = "authored" + _index;
            if (byName)
            {
                Author($"{control}.GetIndexed(new global::Godot.NodePath({Literal(targetName)}))");
                return $"{control}.SetIndexed(path{_index}, {authored});";
            }
            if (target!.GetMethod == null || !compilation.IsSymbolAccessibleWithin(target.GetMethod, view))
            {
                return $"Show{_index}(default);";
            }
            Author($"{control}.@{targetName}");
            return $"Show{_index}({authored});";

            void Author(string current)
            {
                if (_authored.Add(_index))
                {
                    code.AppendLine($"            var {authored} = scope.Authored({control}, {Literal(targetName)}, {current});");
                }
            }
        }

        BindingDeclarationException Unsupported(ITypeSymbol model) =>
            new($"Provide a typed converter between {ShortName(model)} and {ShortName(targetType!)} for {targetName}." +
                (edits && targetType.SpecialType == SpecialType.System_String ? " To only display the value, use Mode=OneWay." : ""));
    }

    // Resolves the direction of a binding, as a member of BindingMode without Default, and the signals that report its edits:
    // the one that Godot has for the property, and the one to write at. A signal that only the game knows is unseen, and its arguments don't matter.
    private (int Mode, (string Event, string Argument)? Native, (string Event, string Argument)? Signal, bool IsUnseen) Direction(
        ITypeSymbol type, BindingPath path, string targetName, bool byName, string? displays, BindingOptions options)
    {
        var native = byName ? null : EditSignal(type, targetName);
        var signal = native;
        var isUnseen = false;
        if (options.Signal is { } custom)
        {
            if (displays != null)
            {
                throw new BindingDeclarationException("Signal reports edits, but this binding only displays its value.");
            }
            isUnseen = options.HasUnseenMembers && !HasEvent(type, custom);
            signal = (custom, isUnseen ? "" : Arguments(EventSignature(type, custom, true)));
        }
        var mode = options.Mode;
        if (mode == 0)
        {
            var progress = Derives(type, "Godot.ProgressBar") || Derives(type, "Godot.TextureProgressBar");
            // Signal asks to write, so with it a property that can't is an error.
            mode = displays == null && signal.HasValue && (options.Signal != null || !progress && !path.IsReadOnly(Writable)) ? 2 : 1;
        }
        if (displays != null && mode is (2 or 4))
        {
            throw new BindingDeclarationException(displays + " Use Mode=OneWay or OneTime.");
        }
        return (mode, native, signal, isUnseen);
    }

    private static string ShortName(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);

    // The bindings whose value in the scene is already read.
    private readonly HashSet<int> _authored = [];

    // The statement that writes a value to a C# property of the node, without writing a value it already holds.
    private string PropertyAssign(StringBuilder code, string control, string targetName, IPropertySymbol target)
    {
        var assign = $"{control}.@{targetName} = converted;";
        // A label ignores an equal text itself, and reading its text back would copy it from the engine on every update.
        var comparesText = targetName == "Text" && target.ContainingType.ToDisplayString() is ("Godot.Label" or "Godot.Label3D");
        if (!comparesText && target.GetMethod != null && compilation.IsSymbolAccessibleWithin(target.GetMethod, view))
        {
            assign = $"if (!global::System.Collections.Generic.EqualityComparer<{TypeName(target.Type)}>.Default.Equals({control}.@{targetName}, converted)) {{ {assign} }}";
        }
        if (target.ContainingType.ToDisplayString() == "Godot.Range" && targetName is "Value" or "MinValue" or "MaxValue")
        {
            code.AppendLine($"            var range{_index} = scope.ForRange({control});");
            assign = $"range{_index}.Set{targetName}(converted);";
        }
        else if (target.ContainingType.ToDisplayString() == "Godot.BaseButton" && targetName == "Disabled")
        {
            // The commands of the button also disable it.
            code.AppendLine($"            var button{_index} = scope.ForButton({control});");
            assign = $"button{_index}.SetDisabled(converted);";
        }
        return assign;
    }

    // The statement that writes a value to a Godot property path, or to a member known by name, without writing a value it already holds.
    private string GodotPathAssign(StringBuilder code, string control, string targetName, ITypeSymbol type)
    {
        if (!IsVariant(type))
        {
            throw new BindingDeclarationException($"Godot can't store a {type.Name} in '{targetName}'. Provide a converter to a Godot type.");
        }
        code.AppendLine($"            var path{_index} = new global::Godot.NodePath({Literal(targetName)});");
        code.AppendLine($"            scope.CheckTarget({control}, path{_index});");
        return $"global::{Compiled}.TargetPath.Set<{TypeName(type)}>({control}, path{_index}, converted);";
    }

    // Whether Godot can hold a value of the type.
    private static bool IsVariant(ITypeSymbol type) =>
        type is IArrayTypeSymbol array ? IsVariant(array.ElementType) :
        type.TypeKind == TypeKind.Enum || type.ContainingNamespace?.ToDisplayString() is "Godot" or "Godot.Collections" || Derives(type, "Godot.GodotObject") ||
        type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_String or
            SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_Int32 or SpecialType.System_Int64 or
            SpecialType.System_Byte or SpecialType.System_UInt16 or SpecialType.System_UInt32 or SpecialType.System_UInt64 or
            SpecialType.System_Single or SpecialType.System_Double;

    // Whether text converts to the type with IParsable, as numbers and dates do.
    private bool IsParsable(ITypeSymbol type) => compilation.GetTypeByMetadataName("System.IParsable`1") is { } contract &&
        type.AllInterfaces.Any(x => SymbolEqualityComparer.Default.Equals(x.OriginalDefinition, contract) && SymbolEqualityComparer.Default.Equals(x.TypeArguments[0], type));

    // The ValueTuple of the values of several paths, or null when one of them is not declared yet.
    private ITypeSymbol? Tuple(List<BindingPath> paths) =>
        paths.All(x => x.Type != null)
            ? compilation.CreateTupleTypeSymbol(paths.Select(x => x.Type!).ToImmutableArray())
            : null;

    // Declares a reader for each of several paths, and returns the reader of their ValueTuple.
    private string Several(StringBuilder code, List<BindingPath> paths)
    {
        var readers = new List<string>();
        for (var i = 0; i < paths.Count; i++)
        {
            var name = $"read{_index}_{i}";
            code.AppendLine($"            var {name} = {paths[i].Reader(typed: true)};");
            readers.Add($"{name}(watch)");
        }
        return $"watch => ({string.Join(", ", readers)})";
    }

    // Finds the converter contract between the source and the target. Without a target, the format places any type that it returns.
    private INamedTypeSymbol Contract(INamedTypeSymbol converter, ITypeSymbol? source, ITypeSymbol? target, bool edits)
    {
        var name = edits ? "ITwoWayBindingConverter" : "IBindingConverter";
        var definition = compilation.GetTypeByMetadataName($"{Api}.{name}`2")!;
        var implemented = converter.AllInterfaces.Where(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, definition)).ToArray();
        // A converter that takes a value and not its null leaves the null to TargetNullValue.
        foreach (var given in source == null ? new[] { source } : new[] { source, Underlying(source) })
        {
            var contracts = implemented.Where(i => (target == null || SymbolEqualityComparer.Default.Equals(i.TypeArguments[1], target))
                                                   && (given == null || SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], given))).ToArray();
            if (contracts.Length == 0 && !edits)
            {
                // A converter of a base type or an interface also displays the types that derive from it, and can return a more derived type.
                contracts = implemented.Where(i => (target == null || IsAssignable(i.TypeArguments[1], target)) && (given == null || IsAssignable(given, i.TypeArguments[0]))).ToArray();
            }
            if (contracts.Length == 1)
            {
                return contracts[0];
            }
        }
        throw new BindingDeclarationException(
            $"{converter.Name} must implement {name}<{source?.ToDisplayString() ?? "TSource"}, {target?.Name ?? "TTarget"}>." +
            (edits ? " Use Mode=OneWay to only display." : ""));
    }

    // Emits the creation of a converter, whose constructor receives ConverterParameter as its only argument.
    private string Create(INamedTypeSymbol converter, string? parameter)
    {
        var constructors = converter.IsAbstract ? [] : converter.InstanceConstructors.Where(x => compilation.IsSymbolAccessibleWithin(x, view)).ToArray();
        var withParameter = constructors.Where(x => x.Parameters.Length == 1).Select(x => x.Parameters[0].Type).ToArray();
        if (parameter == null)
        {
            return constructors.Any(x => x.Parameters.All(p => p.IsOptional)) ? $"new {TypeName(converter)}()" :
                throw new BindingDeclarationException(withParameter.Length > 0
                    ? $"{converter.Name} requires ConverterParameter, a {withParameter[0].ToDisplayString()} for its constructor."
                    : $"{converter.Name} needs an accessible constructor without parameters, or with one that ConverterParameter gives.");
        }
        if (withParameter.Length == 0)
        {
            throw new BindingDeclarationException($"ConverterParameter needs an accessible constructor of {converter.Name} with one parameter.");
        }
        return withParameter.Select(x => OptionLiteral.Emit(x, parameter)).FirstOrDefault(x => x != null) is { } literal
            ? $"new {TypeName(converter)}({literal})"
            : throw new BindingDeclarationException($"'{parameter}' is not a valid {withParameter[0].ToDisplayString()} for the constructor of {converter.Name}.");
    }

    // Whether a converter takes a null, so that TargetNullValue only replaces a null that it returns.
    private static bool AcceptsNull(ITypeSymbol type) =>
        type.IsValueType ? IsNullableValue(type) : type.NullableAnnotation != NullableAnnotation.NotAnnotated;

    private bool IsAssignable(ITypeSymbol from, ITypeSymbol to) =>
        compilation.ClassifyConversion(from, to) is { IsImplicit: true } conversion && (conversion.IsIdentity || conversion.IsReference || conversion.IsBoxing);

    // Declares the culture of a binding and returns its expression, or null for the current culture at each update.
    private string? Culture(StringBuilder code, BindingOptions options)
    {
        if (options.Culture is not string name)
        {
            return null;
        }
        if (name == "Invariant")
        {
            return "global::System.Globalization.CultureInfo.InvariantCulture";
        }
        code.AppendLine($"            var culture{_index} = global::System.Globalization.CultureInfo.GetCultureInfo({Literal(name)});");
        return "culture" + _index;
    }

    // Declares the text of a binding, which formats and translates its values.
    private string Text(StringBuilder code, string control, string? format, string? plural, string? culture, string? context)
    {
        var name = "text" + _index;
        code.AppendLine($"            var {name} = new global::{Compiled}.BindingText({control}, {Literal(format)}, {Literal(plural)}, {culture ?? "null"}, {Literal(context)});");
        return name;
    }

    // Checks that a format places only the values the binding has, and that a plural form has a count.
    // A format without braces is a translation key, whose translation places the values.
    private static void CheckFormat(string? format, string? plural, BindingPath first, int values, bool edits, ITypeSymbol? target)
    {
        if (format == null)
        {
            if (plural != null)
            {
                throw new BindingDeclarationException("Plural requires Format.");
            }
            return;
        }
        if (edits || target is { SpecialType: not SpecialType.System_String })
        {
            throw new BindingDeclarationException("Format displays a value as text. Use it on a string target with Mode=OneWay.");
        }
        foreach (var text in new[] { format, plural })
        {
            if (text != null && text.IndexOf('{') >= 0 && !LocalizedFormat.IsValid(text, values))
            {
                throw new BindingDeclarationException(
                    $"Invalid format '{text}'. Place the values with {{0}}{(values > 1 ? ", {1}" : "")}, such as Format={{0}} points, or use a translation key.");
            }
        }
        if (plural != null && first.Type is { } count && Underlying(count).SpecialType is not
                (SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Int16 or SpecialType.System_Byte or
                SpecialType.System_UInt32 or SpecialType.System_UInt64 or SpecialType.System_UInt16 or SpecialType.System_SByte))
        {
            throw new BindingDeclarationException($"Plural chooses its form by a count. {first.Name} must be a whole number.");
        }
    }
}
