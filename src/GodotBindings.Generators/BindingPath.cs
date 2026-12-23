namespace HanumanInstitute.GodotBindings.Generators;

// Resolves model properties and indexers, such as Party.Members[0].Name or Stats[Strength], and emits typed access with null-safe traversal.
internal class BindingPath
{
    // Starts a path at the model around the one of the scene, which data_parent declares.
    internal const string Parent = "parent";
    private readonly List<Step> _steps = [];
    // The variable that the path starts from, or null for the one of the caller, and its type.
    private readonly string? _root;
    private readonly ITypeSymbol _rootType;
    // For a property of another node, the name in the path and the statement that follows it. Null for a path of the model.
    private readonly string? _nodeName;
    private readonly string _nodeTrack = "";

    // Whether the path reads a property of another node, which only displays.
    internal bool IsNode => _nodeName != null;

    // The property or indexer at the end of the path, or null when another generator declares it, or for an array.
    internal IPropertySymbol? Leaf => _steps.Count == 0 ? null : _steps[_steps.Count - 1].Symbol;

    // The type of the value, or null when another generator declares it.
    internal ITypeSymbol? Type => _steps.Count == 0 ? _rootType : _steps[_steps.Count - 1].Type;

    internal string Name => _steps.Count == 0 ? _nodeName ?? _rootType.Name : _steps[_steps.Count - 1].Name;

    // The type that declares a leaf without a symbol, or null when it is unknown too.
    internal ITypeSymbol? PendingOwner { get; private set; }

    // Whether the path can end without a value, at a null object or at an index or key that isn't there.
    internal bool CanMiss =>
        _root != null && !IsNode || _steps.Take(Math.Max(0, _steps.Count - 1)).Any(x => IsNullable(x.Type)) ||
        _steps.Any(x => x.Kind is IndexKind.List or IndexKind.Dictionary);

    // Whether the path writes nowhere because its end is not a property or has no accessible setter.
    internal bool IsReadOnly(Func<IPropertySymbol, bool> writable) =>
        _steps.Count == 0 || Leaf is { } leaf && !writable(leaf);

    // Whether a value of the type can be null, or the type is not known yet.
    private static bool IsNullable(ITypeSymbol? type) => type?.IsValueType != true || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

    // One property, or one index into the value of the previous step. Key is the C# expression of the index.
    private class Step(string name, IPropertySymbol? symbol, ITypeSymbol? type, string? key = null, IndexKind kind = IndexKind.Property)
    {
        public string Name { get; } = name;
        public IPropertySymbol? Symbol { get; } = symbol;
        public ITypeSymbol? Type { get; } = type;
        public string? Key { get; } = key;
        public IndexKind Kind { get; } = kind;
        public bool IsIndex => Kind != IndexKind.Property;
        // The property that counts the items of a list.
        public string Count { get; set; } = "Count";
        // The interface that declares the indexer when its owner implements it explicitly, or null.
        public ITypeSymbol? Contract { get; set; }
    }

    // How a step reads its value: a property, an indexer, a list, which has no value past its end, or a dictionary, which has none for a missing key.
    private enum IndexKind { Property, Indexer, List, Dictionary }

    // A property of another node, which its variable and the variable that connects its signal follow.
    internal BindingPath(string name, ITypeSymbol type, string read, string track)
    {
        _nodeName = name;
        _rootType = type;
        _root = read;
        _nodeTrack = track;
    }

    // "." is the model itself.
    internal BindingPath(INamedTypeSymbol model, string path, Compilation compilation, ISymbol view, INamedTypeSymbol? parent = null)
    {
        _rootType = model;
        var segments = Split(path, '.');
        if (segments[0] == Parent)
        {
            _root = "parent";
            _rootType = parent ?? throw new BindingDeclarationException($"'{path}' reads the parent model. Set data_parent on the scene root to its type.");
            segments.RemoveAt(0);
        }
        else if (path == ".")
        {
            segments.Clear();
        }
        ITypeSymbol? owner = _rootType;
        foreach (var segment in segments)
        {
            var open = segment.IndexOf('[');
            var name = open < 0 ? segment : segment.Substring(0, open);
            if (!SyntaxFacts.IsValidIdentifier(name))
            {
                throw new BindingDeclarationException($"'{path}' contains an invalid property name.");
            }
            var property = owner == null ? null : FindProperty(owner, name);
            // A sibling generator can declare properties on a partial model in the same compilation.
            // Let the final C# compilation resolve those accesses at the original binding declaration.
            if (property == null && (owner == null || HasPartialDeclaration(owner)))
            {
                var type = owner == null ? null : PendingType(owner, name);
                if (open >= 0 && type == null)
                {
                    throw new BindingDeclarationException($"'{path}' indexes '{name}', which must be a declared property.");
                }
                _steps.Add(new(name, null, type));
                PendingOwner = owner;
                owner = type;
            }
            else
            {
                if (property?.GetMethod == null || property.IsStatic || property.IsIndexer ||
                    !compilation.IsSymbolAccessibleWithin(property.GetMethod, view))
                {
                    throw new BindingDeclarationException($"'{path}' requires a readable property '{name}' on {owner?.Name}.");
                }
                _steps.Add(new(name, property, property.Type));
                owner = property.Type;
            }
            // Each [key] indexes the value before it.
            while (open >= 0)
            {
                var close = segment.IndexOf(']', open);
                if (close < 0 || (close + 1 < segment.Length && segment[close + 1] != '['))
                {
                    throw new BindingDeclarationException($"'{path}' has an unclosed index. Write an index as Name[key].");
                }
                owner = Index(owner!, segment.Substring(open + 1, close - open - 1).Trim(), path, compilation, view);
                open = close + 1 < segment.Length ? close + 1 : -1;
            }
        }
    }

    // Splits a declaration at each separator outside an index, so that a key can contain one.
    internal static List<string> Split(string text, char separator)
    {
        var parts = new List<string>();
        var start = 0;
        var nesting = 0;
        for (var i = 0; i < text.Length; i++)
        {
            nesting += text[i] == '[' ? 1 : text[i] == ']' ? -1 : 0;
            if (text[i] == separator && nesting <= 0)
            {
                parts.Add(text.Substring(start, i - start));
                start = i + 1;
            }
        }
        parts.Add(text.Substring(start));
        return parts;
    }

    // The type of a property that a toolkit generates from a field in the same compiler pass, such as Name from _name, or null when unknown.
    private static ITypeSymbol? PendingType(ITypeSymbol owner, string name)
    {
        for (var current = owner; current != null; current = current.BaseType)
        {
            if (current.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(x => ToolkitNames.Property(x.Name) == name && ToolkitNames.IsProperty(x)) is { } field)
            {
                return field.Type;
            }
        }
        return null;
    }

    // Resolves the indexer of the owner and adds its step. Returns the type of its value.
    private ITypeSymbol Index(ITypeSymbol owner, string key, string path, Compilation compilation, ISymbol view)
    {
        var name = $"{Name}[{key}]";
        if (owner is IArrayTypeSymbol { Rank: 1 } array)
        {
            _steps.Add(new(name, null, array.ElementType, Position(key), IndexKind.List) { Count = "Length" });
            return array.ElementType;
        }
        var indexer = Indexers(owner).FirstOrDefault(x => x.Parameters.Length == 1 && x.GetMethod != null &&
                                                         compilation.IsSymbolAccessibleWithin(x.GetMethod, view) &&
                                                         OptionLiteral.Emit(x.Parameters[0].Type, key) != null)
                      ?? throw new BindingDeclarationException($"'{path}': {owner.Name} has no readable index that accepts '{key}'.");
        var keyType = indexer.Parameters[0].Type;
        var isList = Implements(owner, compilation, "IReadOnlyList`1") || Implements(owner, compilation, "IList`1");
        var kind = isList && keyType.SpecialType == SpecialType.System_Int32 ? IndexKind.List :
            !isList && (Implements(owner, compilation, "IReadOnlyDictionary`2") || Implements(owner, compilation, "IDictionary`2")) ? IndexKind.Dictionary :
            IndexKind.Indexer;
        // An owner can implement the members of its collection explicitly, as an immutable array does with Count.
        var contract = owner.TypeKind != TypeKind.Interface && indexer.ContainingType.TypeKind == TypeKind.Interface ? indexer.ContainingType : null;
        var count = contract != null || FindProperty(owner, "Count") != null ? "Count" : "Length";
        if (kind == IndexKind.List && contract == null && FindProperty(owner, count) == null ||
            kind == IndexKind.Dictionary && contract == null && owner.TypeKind != TypeKind.Interface && !HasMethod(owner, "TryGetValue"))
        {
            kind = IndexKind.Indexer;
        }
        _steps.Add(new(name, indexer, indexer.Type, kind == IndexKind.List ? Position(key) : OptionLiteral.Emit(keyType, key), kind) { Contract = contract, Count = count });
        return indexer.Type;

        string Position(string text) => int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var position)
            ? position.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : throw new BindingDeclarationException($"'{path}' indexes a list with '{text}'. Use a position from 0.");
    }

    private static bool HasMethod(ITypeSymbol type, string name)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            if (current.GetMembers(name).OfType<IMethodSymbol>().Any(x => x.DeclaredAccessibility == Accessibility.Public))
            {
                return true;
            }
        }
        return false;
    }

    // The indexers of a type, including those of its bases and interfaces.
    private static IEnumerable<IPropertySymbol> Indexers(ITypeSymbol type)
    {
        for (var current = type as INamedTypeSymbol; current != null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers().OfType<IPropertySymbol>().Where(x => x.IsIndexer && !x.IsStatic))
            {
                yield return member;
            }
        }
        foreach (var member in type.AllInterfaces.SelectMany(i => i.GetMembers()).OfType<IPropertySymbol>().Where(x => x.IsIndexer))
        {
            yield return member;
        }
    }

    // Whether the type is or implements a generic collection interface of System.Collections.Generic.
    private static bool Implements(ITypeSymbol type, Compilation compilation, string name)
    {
        var definition = compilation.GetTypeByMetadataName("System.Collections.Generic." + name);
        return new[] { type }.Concat(type.AllInterfaces).Any(x => SymbolEqualityComparer.Default.Equals(x.OriginalDefinition, definition));
    }

    // Whether the type, or one it inherits from, is partial in this compilation.
    internal static bool HasPartialDeclaration(ITypeSymbol type)
    {
        for (ITypeSymbol? current = type; current != null; current = current.BaseType)
        {
            if (current.DeclaringSyntaxReferences.Any(x =>
                    x.GetSyntax() is TypeDeclarationSyntax syntax && syntax.Modifiers.Any(SyntaxKind.PartialKeyword)))
            {
                return true;
            }
        }
        return false;
    }

    // Resolve inherited properties as seen through the declared model type.
    internal static IPropertySymbol? FindProperty(ITypeSymbol type, string name)
    {
        for (var current = type as INamedTypeSymbol; current != null; current = current.BaseType)
        {
            if (current.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault() is { } member)
            {
                return member;
            }
        }
        return type.TypeKind == TypeKind.Interface
            ? type.AllInterfaces.SelectMany(i => i.GetMembers(name)).OfType<IPropertySymbol>().FirstOrDefault()
            : null;
    }

    // Read the current branch and register precisely the properties used to reach its leaf.
    // Typed declares the observer type, so that the reader can be stored in a variable.
    // Then, when given, runs with the leaf as target instead of returning it, and returns null when the leaf is null.
    // Cast converts the value, such as a key to the type of the selection it is compared with.
    internal string Reader(bool trackLeaf = true, string root = "model", bool typed = false, string? then = null, string cast = "")
    {
        var code = new StringBuilder(
            root == "item" ? "(watch, item) => { " :
            typed ? $"(global::{GodotBindingGenerator.Compiled}.BindingObserver watch) => {{ " :
            "watch => { ");
        var owner = _root ?? root;
        code.Append(_nodeTrack);
        if (_root != null && !IsNode)
        {
            code.Append($"if ({owner} is null) {Miss} ");
        }
        if (_steps.Count == 0)
        {
            code.Append(then != null ? $"var target = {owner}; {then}" : $"return {Convert(owner, cast, _rootType)};");
        }
        for (var i = 0; i < _steps.Count; i++)
        {
            var step = _steps[i];
            if (trackLeaf || i != _steps.Count - 1)
            {
                code.Append(step.IsIndex ? $"watch.TrackItems({owner}); " : $"watch.Track({owner}, nameof({owner}.@{step.Name})); ");
            }
            AppendMissing(code, step, owner);
            if (i == _steps.Count - 1 && then != null)
            {
                code.Append($"var target = {Read(step, owner, i)}; if ((object?)target is null) return default!; {then}");
            }
            else if (i == _steps.Count - 1)
            {
                code.Append($"return {Convert(Read(step, owner, i), cast, step.Type)};");
            }
            else
            {
                code.Append($"var part{i} = {Read(step, owner, i)}; ");
                owner = $"part{i}";
                if (IsNullable(step.Type))
                {
                    code.Append($"if ((object?){owner} is null) {Miss} ");
                }
            }
        }
        return code.Append(" }").ToString();
    }

    // Converts a value that is compared as an object. A null stays null, as a nullable value has nothing to convert.
    internal static string Convert(string value, string cast, ITypeSymbol? type) =>
        cast.Length == 0 ? value :
        type?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? $"{value} is {{ }} present ? (object?){cast}present : null" :
        cast + value;

    // Ends a reader that reaches no value, which the observer tells from a null or a default value.
    private const string Miss = "{ watch.Miss(); return default!; }";

    // Returns no value for an index or key that isn't there.
    private static void AppendMissing(StringBuilder code, Step step, string owner)
    {
        if (step.Kind == IndexKind.List)
        {
            code.Append($"if ({step.Key} >= {Owner(step, owner)}.{step.Count}) {Miss} ");
        }
        else if (step.Kind == IndexKind.Dictionary)
        {
            code.Append($"if (!{Owner(step, owner)}.TryGetValue({step.Key}, out _)) {Miss} ");
        }
    }

    // The owner of a step, as the interface that declares its indexer if the owner implements it explicitly.
    private static string Owner(Step step, string owner) =>
        step.Contract == null ? owner : $"(({GodotBindingGenerator.TypeName(step.Contract)}){owner})";

    // The expression that reads one step. An index past the end of a list, or a missing key, reads the default value.
    private static string Read(Step step, string owner, int index, string name = "value")
    {
        var target = Owner(step, owner);
        return step.Kind switch
        {
            IndexKind.Property => $"{owner}.@{step.Name}",
            IndexKind.List => $"({step.Key} < {target}.{step.Count} ? {target}[{step.Key}] : default!)",
            IndexKind.Dictionary => $"({target}.TryGetValue({step.Key}, out var {name}{index}) ? {name}{index} : default!)",
            _ => $"{target}[{step.Key}]"
        };
    }

    // Reads the key of the item that the player picked, with the same null and index checks as the display.
    internal string ItemValue() => ItemValue(0, "item");

    private string ItemValue(int index, string owner)
    {
        if (index >= _steps.Count)
        {
            return owner;
        }
        var step = _steps[index];
        var read = Read(step, owner, index, "entry");
        if (index == _steps.Count - 1)
        {
            return read;
        }
        var next = ItemValue(index + 1, "key" + index);
        return !IsNullable(step.Type) ? $"({read} is var key{index} ? {next} : default!)" : $"({read} is {{ }} key{index} ? {next} : default!)";
    }

    // Re-resolve the destination on every edit, including after branch replacement.
    internal string Writer(string value, string argument = "()")
    {
        var code = new StringBuilder(argument + " => { ");
        var owner = _root ?? "model";
        if (_root != null)
        {
            code.Append($"if ({owner} is null) return; ");
        }
        for (var i = 0; i < _steps.Count - 1; i++)
        {
            if (_steps[i].Type?.IsValueType == true)
            {
                throw new BindingDeclarationException("An editable nested binding needs a reference-type property owner.");
            }
            code.Append($"var part{i} = {Read(_steps[i], owner, i)}; if ((object?)part{i} is null) return; ");
            owner = $"part{i}";
        }
        var leaf = _steps[_steps.Count - 1];
        var comparison = Type == null ? "global::System.Object" : $"global::System.Collections.Generic.EqualityComparer<{GodotBindingGenerator.TypeName(Type)}>.Default";
        var target = Owner(leaf, owner);
        var access = leaf.IsIndex ? $"{target}[{leaf.Key}]" : $"{owner}.@{Name}";
        if (leaf.Kind == IndexKind.List)
        {
            // An edit past the end of the list has nowhere to go.
            code.Append($"if ({leaf.Key} >= {target}.{leaf.Count}) return; ");
        }
        code.Append($"var edited = {value}; ");
        // An edit adds a missing key, even with the default value.
        var unchanged = leaf.Kind == IndexKind.Dictionary
            ? $"{target}.TryGetValue({leaf.Key}, out var current) && {comparison}.Equals(current, edited)"
            : $"{comparison}.Equals({access}, edited)";
        return code.Append($"if (!({unchanged})) {{ {access} = edited; }} }}").ToString();
    }
}
