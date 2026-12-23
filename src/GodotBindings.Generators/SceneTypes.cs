using System.IO;
using static HanumanInstitute.GodotBindings.Generators.GodotBindingGenerator;

namespace HanumanInstitute.GodotBindings.Generators;

/// <summary>
/// Resolves the types that scene metadata names and the Godot type of each scene node.
/// </summary>
/// <param name="compilation">The compilation of the project.</param>
/// <param name="rootNamespace">The root namespace of the project.</param>
/// <param name="scenes">The scenes of the project by file.</param>
/// <param name="imports">The namespaces that the global using directives of the project import.</param>
internal class SceneTypes(Compilation compilation, string rootNamespace, Dictionary<string, SceneFile> scenes, IReadOnlyList<string> imports)
{
    // Ends the search through scenes that instantiate each other.
    private const int MaxDepth = 32;
    private readonly Dictionary<(string File, string Path), INamedTypeSymbol?> _nodes = [];
    private Dictionary<string, INamedTypeSymbol>? _nativeTypes;
    // The short names that a global using resolved since ClearResolved, with their types, to explain an error about them.
    private readonly List<string> _resolved = [];

    /// <summary>
    /// Gets the short names that a global using resolved since ClearResolved, with their types, or an empty string.
    /// </summary>
    internal string Resolved => string.Join(" ", _resolved.Distinct(StringComparer.Ordinal));

    /// <summary>
    /// Forgets the short names resolved so far, before the metadata entry whose errors they explain.
    /// </summary>
    internal void ClearResolved() => _resolved.Clear();

    /// <summary>
    /// Adds to an error the types that short names resolved to through a global using, and another explanation if any.
    /// </summary>
    internal string Explain(string message, string other = "") =>
        string.Join(" ", new[] { message, Resolved, other }.Where(x => x.Length > 0));

    /// <summary>
    /// Finds a type by its qualified name, by its name relative to the root namespace, or by its short name:
    /// first under the root namespace, then in the namespaces that global usings import and in this library, as C# code would.
    /// </summary>
    /// <exception cref="BindingDeclarationException">Several types under the root namespace, or several imported types, have the short name.</exception>
    internal INamedTypeSymbol? Find(string name)
    {
        if (name.Length == 0)
        {
            return null;
        }
        if ((compilation.GetTypeByMetadataName(name) ??
             (rootNamespace.Length == 0 ? null : compilation.GetTypeByMetadataName(rootNamespace + "." + name))) is { } exact)
        {
            return exact;
        }
        if (name.Contains("."))
        {
            return null;
        }
        var matches = RootNamespace() is { } root ? Search(root, name).Take(2).ToArray() : [];
        if (matches.Length > 1)
        {
            throw new BindingDeclarationException(
                $"'{name}' matches {matches[0].ToDisplayString()} and {matches[1].ToDisplayString()}. Use the qualified name.");
        }
        if (matches.Length == 1)
        {
            return matches[0];
        }
        // An import covers its namespace but not the namespaces inside it. This library counts as imported.
        var imported = imports.Append(Api)
            .Select(x => compilation.GetTypeByMetadataName(x + "." + name))
            .OfType<INamedTypeSymbol>()
            .Where(x => compilation.IsSymbolAccessibleWithin(x, compilation.Assembly))
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
            .Take(2).ToArray();
        if (imported.Length > 1)
        {
            throw new BindingDeclarationException(
                $"'{name}' matches {imported[0].ToDisplayString()} and {imported[1].ToDisplayString()}, which global usings import. Use the qualified name.");
        }
        if (imported.FirstOrDefault() is { } type && type.ContainingNamespace.ToDisplayString() != Api)
        {
            _resolved.Add($"'{name}' is {type.ToDisplayString()}, which a global using imports.");
        }
        return imported.FirstOrDefault();
    }

    /// <summary>
    /// Resolves the type of a node: its data_node_type, its script, the root of the scene it instantiates, or its declared type.
    /// </summary>
    internal INamedTypeSymbol? NodeType(SceneFile scene, string path)
    {
        var key = (scene.Path, path);
        if (_nodes.TryGetValue(key, out var type))
        {
            return type;
        }
        _nodes[key] = null; // Also terminates cyclic scene references.
        return _nodes[key] = Declarations(scene, path).Select(Declared).FirstOrDefault(x => x != null);
    }

    /// <summary>
    /// Gets the file of the scene that a node instantiates, or null.
    /// </summary>
    internal string? Instance(SceneFile scene, string path) =>
        Declarations(scene, path).Select(x => x.Instance).FirstOrDefault(x => x != null);

    /// <summary>
    /// Gets whether a node can have members that the build can't see: those of a GDScript script, or of a class of a native extension.
    /// </summary>
    internal bool HasUnseenMembers(SceneFile scene, string path, int depth = 0)
    {
        var declarations = depth == MaxDepth ? [] : Declarations(scene, path).ToArray();
        if (declarations.Any(x => x.Type.Length > 0 && Native(x.Type) == null))
        {
            return true;
        }
        if (declarations.Select(x => x.Script).FirstOrDefault(x => x != null) is { } script)
        {
            return script.EndsWith(SceneFile.GDScript, StringComparison.OrdinalIgnoreCase);
        }
        return declarations.Select(x => x.Instance).FirstOrDefault(x => x != null) is { } instance && scenes.TryGetValue(instance, out var inner) &&
               HasUnseenMembers(inner, ".", depth + 1);
    }

    /// <summary>
    /// Gets the text that a scene, or one it inherits or instantiates, gives to a property of a node. Null without one.
    /// </summary>
    internal string? Text(SceneFile scene, string path, string property) =>
        Declarations(scene, path).Select(x => x.Properties.TryGetValue(property, out var text) ? text : null).FirstOrDefault(x => x != null);

    /// <summary>
    /// Finds the path of a node that the scene, or one it inherits, gives a unique name. Null without one.
    /// </summary>
    internal string? UniqueNode(SceneFile scene, string name)
    {
        var current = scene;
        for (var depth = 0; depth < MaxDepth; depth++)
        {
            if (current.Nodes.FirstOrDefault(x => x.Path.Substring(x.Path.LastIndexOf('/') + 1) == name && x.Properties.ContainsKey("unique_name_in_owner")) is { } node)
            {
                return node.Path;
            }
            if (current.Inherited is not { } file || !scenes.TryGetValue(file, out var inherited))
            {
                break;
            }
            current = inherited;
        }
        return null;
    }

    private INamedTypeSymbol? Declared(SceneFile.Node node) =>
        node.Override != null ? Find(node.Override) ?? Native("Godot." + node.Override) :
        ScriptType(node.Script) ??
        (node.Instance != null && scenes.TryGetValue(node.Instance, out var instance) ? NodeType(instance, ".") :
         node.Type.Length == 0 ? null : Native(node.Type));

    private INamedTypeSymbol? Native(string type) => compilation.GetTypeByMetadataName(type) ?? NativeType(type);

    // C# names some classes differently, such as GpuParticles3D for GPUParticles3D, and an attribute keeps the name that scenes use.
    private INamedTypeSymbol? NativeType(string type)
    {
        _nativeTypes ??= (compilation.GetTypeByMetadataName("Godot.Node")?.ContainingNamespace.GetTypeMembers() ?? [])
            .Select(x => (Type: x, Name: x.GetAttributes().FirstOrDefault(a => a.AttributeClass?.Name == "GodotClassNameAttribute")?.ConstructorArguments.FirstOrDefault().Value as string))
            .Where(x => x.Name != null).GroupBy(x => "Godot." + x.Name).ToDictionary(x => x.Key, x => x.First().Type);
        return _nativeTypes.TryGetValue(type, out var native) ? native : null;
    }

    // Declarations of a node, nearest first. An inherited or editable child is declared in the scene that an ancestor instantiates.
    private IEnumerable<SceneFile.Node> Declarations(SceneFile scene, string path, int depth = 0)
    {
        if (depth == MaxDepth)
        {
            yield break;
        }
        if (scene.Find(path) is { } node)
        {
            yield return node;
        }
        for (var ancestor = path; ancestor != ".";)
        {
            var slash = ancestor.LastIndexOf('/');
            ancestor = slash < 0 ? "." : ancestor.Substring(0, slash);
            if (scene.Find(ancestor)?.Instance is not { } file || !scenes.TryGetValue(file, out var inner))
            {
                continue;
            }
            foreach (var declaration in Declarations(inner, ancestor == "." ? path : path.Substring(ancestor.Length + 1), depth + 1))
            {
                yield return declaration;
            }
        }
    }

    // Godot names a C# script's class after its file. Declarations are found without binding the script.
    private INamedTypeSymbol? ScriptType(string? path) =>
        path == null
            ? null
            : compilation.GetSymbolsWithName(Path.GetFileNameWithoutExtension(path), SymbolFilter.Type)
                .OfType<INamedTypeSymbol>()
                .FirstOrDefault(type => type.Locations.Any(x => x.SourceTree?.FilePath == path) && Derives(type, "Godot.Node"));

    // The root namespace across the project and its references, such as a separate project of models.
    private INamespaceSymbol? RootNamespace()
    {
        if (rootNamespace.Length == 0)
        {
            return null;
        }
        INamespaceSymbol? current = compilation.GlobalNamespace;
        foreach (var part in rootNamespace.Split('.'))
        {
            current = current?.GetNamespaceMembers().FirstOrDefault(x => x.Name == part);
        }
        return current;
    }

    private IEnumerable<INamedTypeSymbol> Search(INamespaceSymbol ns, string name) =>
        ns.GetTypeMembers(name, 0).Where(x => compilation.IsSymbolAccessibleWithin(x, compilation.Assembly))
            .Concat(ns.GetNamespaceMembers().SelectMany(x => Search(x, name)));
}
