using System.IO;
using System.Threading;
using Microsoft.CodeAnalysis.Text;
using static HanumanInstitute.GodotBindings.Generators.GodotBindingGenerator;

namespace HanumanInstitute.GodotBindings.Generators;

/// <summary>
/// Compiles node-local scene metadata through the C# binding emitter.
/// </summary>
[Generator(LanguageNames.CSharp)]
public class SceneBindingGenerator : IIncrementalGenerator
{
    private static readonly char[] s_keySeparator = ['_'];
    private static readonly char[] s_optionSeparator = ['='];
    // The assembly of the runtime library.
    private const string Library = "HanumanInstitute.GodotBindings";
    // The class that registers a project's scenes when the project loads.
    private const string RegistryName = "GeneratedScenes";
    // Names of BindingMode members in declaration order.
    private static readonly string[] s_modes = ["Default", "OneWay", "TwoWay", "OneTime", "OneWayToSource"];

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var project = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
            options.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out var path) ? path : "");
        // A game can contain several C# projects. The res:// paths of their scenes all start at the folder of the Godot project.
        var game = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
            options.GlobalOptions.TryGetValue("build_property.GodotProjectDir", out var path) && path.Length > 0 ||
            options.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out path) && path.Length > 0
                ? Path.GetFullPath(path).TrimEnd('/', '\\')
                : "");
        var configuredNamespace = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
            options.GlobalOptions.TryGetValue("build_property.RootNamespace", out var value) ? value : null);
        // Parsing depends only on the scene text, so an unchanged scene is not parsed again after a code edit.
        var parsed = context.AdditionalTextsProvider
            .Where(x => x.Path.EndsWith(".tscn", StringComparison.OrdinalIgnoreCase))
            .Combine(game)
            .Select((input, token) => input.Left.GetText(token) is { } text ? SceneFile.Parse(input.Left.Path, text, input.Right) : null);
        var translations = context.AdditionalTextsProvider
            .Where(x => x.Path.EndsWith(".po", StringComparison.OrdinalIgnoreCase))
            .Select((x, token) => TranslationFile.Parse(x.Path, x.GetText(token) ?? SourceText.From("")));
        context.RegisterSourceOutput(
            parsed.Collect().Combine(translations.Collect()).Combine(game.Combine(project)).Combine(configuredNamespace).Combine(context.CompilationProvider),
            (output, input) =>
            {
                var ((((scenes, catalogs), (directory, projectDirectory)), ns), compilation) = input;
                var rootNamespace = string.IsNullOrWhiteSpace(ns) ? compilation.AssemblyName ?? "" : ns!.Trim();
                var names = rootNamespace.Length == 0 ? [] : rootNamespace.Split('.');
                if (names.Any(x => !SyntaxFacts.IsValidIdentifier(x) && SyntaxFacts.GetKeywordKind(x) == SyntaxKind.None))
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.Invalid, Location.None, $"Set RootNamespace to a valid C# namespace to generate {RegistryName} (received '{rootNamespace}')."));
                    return;
                }
                var escaped = names.Select(x => SyntaxFacts.GetKeywordKind(x) == SyntaxKind.None ? x : "@" + x).ToArray();
                var declaration = escaped.Length == 0 ? "" : "namespace " + string.Join(".", escaped) + ";";
                var registry = "global::" + string.Concat(escaped.Select(x => x + ".")) + RegistryName;
                var root = projectDirectory.Length == 0 ? "" : Path.GetFullPath(projectDirectory).TrimEnd('/', '\\');
                var files = new Dictionary<string, SceneFile>(StringComparer.Ordinal);
                foreach (var scene in scenes)
                {
                    if (scene != null && !files.ContainsKey(scene.Path))
                    {
                        files.Add(scene.Path, scene);
                    }
                }
                var types = new SceneTypes(compilation, rootNamespace, files, GlobalImports(compilation, output.CancellationToken));
                var sources = new List<Scene>();
                foreach (var file in files.Values)
                {
                    output.CancellationToken.ThrowIfCancellationRequested();
                    foreach (var unknown in file.Unknown)
                    {
                        output.ReportDiagnostic(Diagnostic.Create(
                            Diagnostics.Unknown, Location.Create(file.Path, unknown.Line.Span, file.Source.Lines.GetLinePositionSpan(unknown.Line.Span)),
                            $"'data_{unknown.Key}' is not a binding. Correct the name, or silence this warning if something else uses it."));
                    }
                    if (file.Error is { } error)
                    {
                        Report(output, file, error.Line, error.Message);
                    }
                    else if (Resolve(output, file, files, types) is { } resolved)
                    {
                        sources.Add(resolved);
                    }
                }
                foreach (var scene in sources)
                {
                    scene.Members = Members(scene.File.Path, root, directory);
                    scene.Registry = registry;
                }
                var suggestions = new Suggestions(compilation).Write(
                    sources.Where(x => ResourcePath(x.File.Path, directory) != null).Select(x => (ResourcePath(x.File.Path, directory)!, x.Model)));
                output.AddSource("Suggestions.g.cs", SourceText.From(suggestions, Encoding.UTF8));
                var templates = sources.ToDictionary(x => x.File.Path);
                // In a game with several projects, a scene can belong to a project that this one doesn't see.
                var hasAllScenes = root == directory && !ReferencedProjects(compilation, rootNamespace).Any();
                bool IsMissing(string x) =>
                    hasAllScenes && x.StartsWith("res://", StringComparison.Ordinal) && x.EndsWith(".tscn", StringComparison.Ordinal) &&
                    !files.ContainsKey(SceneFile.ResourceFile(x, directory));
                // The scene of an interface that items implement, when no scene of a class can display them. The game finds a scene by class only.
                Scene? InterfaceScene(ITypeSymbol item)
                {
                    bool Fits(ITypeSymbol from, ITypeSymbol to) => compilation.ClassifyConversion(from, to).IsImplicit;
                    var fitting = sources.Where(x => x.File.ModelName != null && (Fits(item, x.Model) || Fits(x.Model, item))).ToArray();
                    return hasAllScenes && fitting.All(x => x.Model.TypeKind == TypeKind.Interface) ? fitting.FirstOrDefault(x => Fits(item, x.Model)) : null;
                }
                var checker = new TranslationChecker(output.ReportDiagnostic, catalogs, Diagnostics.Untranslated, Diagnostics.Mistranslated);
                var folders = new HashSet<string>(sources.SelectMany(x => Enumerable.Range(1, x.Members.Length - 1).Select(n => Join(x.Members.Take(n)))), StringComparer.Ordinal);
                var members = new HashSet<string>(StringComparer.Ordinal);
                var generated = new List<Scene>();
                foreach (var scene in sources)
                {
                    output.CancellationToken.ThrowIfCancellationRequested();
                    var name = Join(scene.Members);
                    var enclosing = scene.Members.Select((x, i) => (Name: Unescape(x), Owner: i == 0 ? RegistryName : Unescape(scene.Members[i - 1])))
                        .FirstOrDefault(x => x.Name == x.Owner).Name;
                    var line = scene.File.Source.Lines[0];
                    if (!members.Add(name))
                    {
                        Report(output, scene.File, line, $"Two scenes generate '{RegistryName}.{name}'. Rename one scene.");
                    }
                    else if (folders.Contains(name))
                    {
                        Report(output, scene.File, line, $"A folder and a scene generate '{RegistryName}.{name}'. Rename one of them.");
                    }
                    else if (enclosing != null)
                    {
                        Report(output, scene.File, line, $"'{enclosing}' has the name of the class that contains it in {RegistryName}. Rename the scene or its folder.");
                    }
                    else if (Generate(output, scene, directory, compilation, templates, types, checker, IsMissing, InterfaceScene, declaration))
                    {
                        generated.Add(scene);
                    }
                }
                Register(output, generated, declaration, compilation, rootNamespace);
            });
    }

    // A scene to generate, with its own bindings and those of the scenes it inherits.
    private class Scene(SceneFile file, INamedTypeSymbol model, List<SceneFile.Binding> bindings, string modelImport, INamedTypeSymbol? parent)
    {
        internal SceneFile File { get; } = file;
        internal INamedTypeSymbol Model { get; } = model;
        // Explains that a global using resolved the short name of the model, or empty.
        internal string ModelImport { get; } = modelImport;
        // The type of the model around the one of the scene, or null.
        internal INamedTypeSymbol? Parent { get; } = parent;
        internal List<SceneFile.Binding> Bindings { get; } = bindings;
        // The names of the scene's folders and of the scene in GeneratedScenes.
        internal string[] Members { get; set; } = [];
        // The full name of GeneratedScenes.
        internal string Registry { get; set; } = "";
        // The full name of the scene's member.
        internal string FullName => Registry + "." + Join(Members);
    }

    // Names a scene and its folders after its path in the project folder, or else in the Godot project folder.
    private static string[] Members(string file, string root, string directory)
    {
        var folder = new[] { root, directory }.FirstOrDefault(x => x.Length > 0 && file.StartsWith(x + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        var parts = (folder == null ? Path.GetFileName(file) : file.Substring(folder.Length + 1)).Split('/', '\\');
        parts[parts.Length - 1] = Path.GetFileNameWithoutExtension(parts[parts.Length - 1]);
        return parts.Select(Identifier).ToArray();
    }

    // The res:// path of a file, or null outside the Godot project.
    private static string? ResourcePath(string file, string directory)
    {
        var prefix = directory.TrimEnd('/', '\\') + Path.DirectorySeparatorChar;
        return directory.Length > 0 && file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? "res://" + file.Substring(prefix.Length).Replace('\\', '/') : null;
    }

    // Turns a file or folder name into a C# identifier.
    private static string Identifier(string name)
    {
        var id = new string(name.Select(x => SyntaxFacts.IsIdentifierPartCharacter(x) ? x : '_').ToArray());
        if (id.Length == 0 || !SyntaxFacts.IsIdentifierStartCharacter(id[0]))
        {
            id = "_" + id;
        }
        return SyntaxFacts.GetKeywordKind(id) == SyntaxKind.None ? id : "@" + id;
    }

    private static string Unescape(string identifier) => identifier.TrimStart('@');

    private static string Join(IEnumerable<string> members) => string.Join(".", members);

    private static void Report(SourceProductionContext output, SceneFile scene, TextLine line, string message) =>
        output.ReportDiagnostic(
            Diagnostic.Create(
                Diagnostics.Invalid,
                Location.Create(
                    scene.Path,
                    line.Span,
                    scene.Source.Lines.GetLinePositionSpan(line.Span)),
                message));

    // Emits GeneratedScenes in the project's root namespace, with a class for each folder of its scenes. At module load, it registers
    // the scenes that declare a model with SceneRegistry and loads the referenced projects. A scene that inherits its model is a variant, which shows only where it is named.
    private static void Register(SourceProductionContext output, List<Scene> generated, string declaration, Compilation compilation, string ns)
    {
        var body = new StringBuilder();
        foreach (var scene in generated.Where(x => x.File.ModelName != null).OrderBy(x => x.FullName, StringComparer.Ordinal))
        {
            body.AppendLine($"        global::{Api}.SceneRegistry.Register(typeof({TypeName(scene.Model)}), {scene.FullName});");
        }
        // The runtime loads a project when its code first runs, which can be after the game shows one of its scenes.
        foreach (var type in ReferencedProjects(compilation, ns))
        {
            body.AppendLine($"        global::System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(typeof({TypeName(type)}).Module.ModuleHandle);");
        }
        if (generated.Count == 0 && body.Length == 0)
        {
            return;
        }
        var folders = new StringBuilder();
        AppendFolders(folders, generated.Select(x => x.Members.Take(x.Members.Length - 1).ToArray()).ToList(), 0, "");
        var initializer = body.Length == 0
            ? ""
            : $$"""

                    [global::System.Runtime.CompilerServices.ModuleInitializer]
                    internal static void Initialize()
                    {
                {{body}}    }
                """;
        output.AddSource(
            RegistryName + ".g.cs",
            $$"""
              // <auto-generated />
              #nullable enable
              {{declaration}}

              /// <summary>
              /// The scenes of the project, by folder, with their compiled bindings to their models.
              /// </summary>
              public static partial class {{RegistryName}}
              {
              {{folders}}{{initializer}}
              }
              """);
    }

    // Declares the classes of the folders at one depth, each with its subfolders.
    private static void AppendFolders(StringBuilder source, List<string[]> folders, int depth, string parent)
    {
        var indent = new string(' ', depth * 4 + 4);
        foreach (var group in folders.Where(x => x.Length > depth).GroupBy(x => x[depth], StringComparer.Ordinal).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var path = parent + Unescape(group.Key);
            source.AppendLine($"{indent}/// <summary>");
            source.AppendLine($"{indent}/// The scenes of the {SymbolDisplay.FormatLiteral(path, false).Replace("&", "&amp;").Replace("<", "&lt;")} folder.");
            source.AppendLine($"{indent}/// </summary>");
            source.AppendLine($"{indent}public static partial class {group.Key}");
            source.AppendLine($"{indent}{{");
            AppendFolders(source, group.ToList(), depth + 1, path + "/");
            source.AppendLine($"{indent}}}");
        }
    }

    // Finds a public type of each referenced project that registers scenes, to load the project.
    // It is the registry, unless this project generates one with the same full name.
    private static IEnumerable<INamedTypeSymbol> ReferencedProjects(Compilation compilation, string ns)
    {
        var own = (ns.Length == 0 ? "" : ns + ".") + RegistryName;
        return compilation.SourceModule.ReferencedAssemblySymbols
            .Where(x => x.TypeNames.Contains(RegistryName) && x.Modules.Any(module => module.ReferencedAssemblies.Any(y => y.Name == Library)))
            .Select(x => PublicTypes(x.GlobalNamespace).ToArray())
            .Where(types => types.Any(IsRegistry))
            .Select(types => types.Where(x => x.ToDisplayString() != own && compilation.GetTypeByMetadataName(x.ToDisplayString()) != null)
                .OrderByDescending(IsRegistry).ThenBy(x => x.ToDisplayString(), StringComparer.Ordinal).FirstOrDefault())
            .OfType<INamedTypeSymbol>();

        static bool IsRegistry(INamedTypeSymbol type) => type is { Name: RegistryName, IsStatic: true };
    }

    private static IEnumerable<INamedTypeSymbol> PublicTypes(INamespaceSymbol ns) =>
        ns.GetTypeMembers().Where(x => x is { DeclaredAccessibility: Accessibility.Public, Arity: 0 })
            .Concat(ns.GetNamespaceMembers().SelectMany(PublicTypes));

    // A generated class is public when its model is, so the app can expose the definition.
    private static bool IsPublic(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => IsPublic(array.ElementType),
        INamedTypeSymbol named => named.DeclaredAccessibility == Accessibility.Public &&
                                  (named.ContainingType == null || IsPublic(named.ContainingType)) &&
                                  named.TypeArguments.All(IsPublic),
        _ => true
    };

    // The model a node script declares with BindView, or null.
    private static INamedTypeSymbol? DeclaredModel(INamedTypeSymbol type) => DeclaredModels(type).FirstOrDefault();

    // The models that a node script and its base classes declare, nearest first.
    private static IEnumerable<INamedTypeSymbol> DeclaredModels(INamedTypeSymbol? type)
    {
        for (; type != null; type = type.BaseType)
        {
            if (type.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == Api + ".BindViewAttribute")?
                    .ConstructorArguments.FirstOrDefault().Value is INamedTypeSymbol model)
            {
                yield return model;
            }
        }
    }

    // Resolves the model of a scene and collects the bindings the scene declares and inherits.
    // Null for a scene without metadata, inherited or its own.
    private static Scene? Resolve(SourceProductionContext output, SceneFile file, Dictionary<string, SceneFile> files, SceneTypes types)
    {
        var chain = new List<SceneFile>();
        for (var current = file; current != null && !chain.Contains(current);)
        {
            chain.Add(current);
            current = current.Inherited is { } path && files.TryGetValue(path, out var inherited) ? inherited : null;
        }
        // A scene without metadata still inherits the bindings of its base scene.
        if (!chain.Any(x => x.Error == null && x.HasBindings))
        {
            return null;
        }
        types.ClearResolved();
        try
        {
            var declared = chain.Select(x => x.ModelName).FirstOrDefault(x => x != null) ??
                           throw new BindingDeclarationException("Set data_type on the scene root to the type of the model it displays.");
            var model = types.Find(declared) ?? throw new BindingDeclarationException(
                $"Cannot find the model type '{declared}'. Outside the project's root namespace, use the qualified name, or import the namespace with a global using.");
            var imported = types.Resolved;
            var parent = chain.Select(x => x.ParentName).FirstOrDefault(x => x != null) is not { } name ? null :
                types.Find(name) ?? throw new BindingDeclarationException($"Cannot find the parent model type '{name}'.");
            return new(file, model, Inherit(chain), imported, parent);
        }
        catch (BindingDeclarationException error)
        {
            Report(output, file, file.ModelLine, types.Explain(error.Message));
        }
        return null;
    }

    // Merges the bindings of a scene over those it inherits. A scene replaces an inherited value of the same node.
    private static List<SceneFile.Binding> Inherit(List<SceneFile> chain)
    {
        var merged = new List<SceneFile.Binding>();
        foreach (var binding in Enumerable.Reverse(chain).SelectMany(x => x.Bindings))
        {
            merged.RemoveAll(x => x.Key == binding.Key && x.Scene != binding.Scene && x.NodePath == binding.NodePath);
            merged.Add(binding);
        }
        return merged;
    }

    // Whether a declaration reads the model, unlike an unknown name.
    private static bool NeedsModel(SceneFile.Binding binding) =>
        binding.Key.Split(s_keySeparator, 2)[0] is "bind" or "command" or "items" or "content" or "errors" or "context";

    // The namespaces that the global using directives of the project import, such as those that ImplicitUsings and Using items generate.
    // C# requires them before any other code of a file, so only the top of each file is read. Aliases and static imports are left out.
    private static string[] GlobalImports(Compilation compilation, CancellationToken token) =>
        compilation.SyntaxTrees
            .Select(x => x.GetRoot(token))
            .OfType<CompilationUnitSyntax>()
            .SelectMany(x => x.Usings)
            .Where(x => x.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword) && x.Alias == null && x.StaticKeyword.IsKind(SyntaxKind.None) && x.Name != null)
            .Select(x => x.Name!.ToString().Replace(" ", ""))
            .Select(x => x.StartsWith("global::", StringComparison.Ordinal) ? x.Substring("global::".Length) : x)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    // Accepts a culture name such as fr, fr-FR or sr-Latn-RS. Whether the culture exists depends on the system that runs the game.
    private static bool IsCultureName(string name) =>
        System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$");

    // Accepts a single word with an underscore or all in capitals, as the keys of translations are written.
    private static bool IsTranslationKey(string text) =>
        System.Text.RegularExpressions.Regex.IsMatch(text, "^(?=.*[A-Za-z])([A-Za-z0-9]*_[A-Za-z0-9_]*|[A-Z0-9]+)$");

    private static bool Generate(
        SourceProductionContext output, Scene scene, string directory, Compilation compilation,
        Dictionary<string, Scene> templates, SceneTypes types, TranslationChecker translations, Func<string, bool> isMissing,
        Func<ITypeSymbol, Scene?> findInterface, string declaration)
    {
        var file = scene.File.Path;
        var model = scene.Model;
        var origin = scene.File;
        var location = origin.Source.Lines[0];
        // Explains an error about a member of the model that a global using resolved.
        var modelImport = "";
        // Each declaration reports its own error, so one build shows them all.
        var isValid = true;
        try
        {
            var emitter = new BindingEmitter(compilation.Assembly, model, compilation, scene.Parent, UniqueNode);
            var body = new StringBuilder();
            foreach (var entry in scene.Bindings)
            {
                try
                {
                    var checkedFormats = emitter.Formats.Count;
                    var checkedItems = emitter.SearchedItems.Count;
                    Append(entry);
                    foreach (var format in emitter.Formats.Skip(checkedFormats))
                    {
                        translations.Check(format, new(entry.Scene.Path, entry.Scene.Source, entry.Line, entry.Value));
                    }
                    // An inherited declaration warns in its own scene.
                    foreach (var item in emitter.SearchedItems.Skip(entry.Scene == scene.File ? checkedItems : int.MaxValue))
                    {
                        if (findInterface(item) is { } found)
                        {
                            output.ReportDiagnostic(Diagnostic.Create(
                                Diagnostics.Unreached, Location.Create(entry.Scene.Path, entry.Line.Span, entry.Scene.Source.Lines.GetLinePositionSpan(entry.Line.Span)),
                                $"No scene displays {item.Name}. {ResourcePath(found.File.Path, directory)} displays the interface {found.Model.Name}, and only the scene of a class is found by type. Name the scene here, or set its data_type to a class."));
                        }
                    }
                }
                catch (BindingDeclarationException error)
                {
                    Report(output, origin, location, types.Explain(error.Message, modelImport));
                    isValid = false;
                }
            }
            // The script on the root shares the model of the scene, and would silently do nothing with another type.
            var scripted = DeclaredModels(types.NodeType(scene.File, ".")).ToArray();
            if (scripted.Length > 0 && !scripted.Any(x => compilation.ClassifyConversion(model, x).IsImplicit))
            {
                Report(output, scene.File, scene.File.ModelLine, $"The scene displays {model.Name}, but the script on its root declares [BindView(typeof({scripted[0].Name}))].");
                isValid = false;
            }
            foreach (var node in scene.File.Nodes)
            {
                // A scene inside another binds to nothing until its context names a model.
                if (node.Path != "." && node.Instance != null && templates.TryGetValue(node.Instance, out var nested) &&
                    (nested.Bindings.Any(NeedsModel) || DeclaredModels(types.NodeType(nested.File, ".")).Any()) &&
                    !scene.Bindings.Any(x => x.Key == "context" && x.NodePath == node.Path))
                {
                    output.ReportDiagnostic(Diagnostic.Create(
                        Diagnostics.Unbound, Location.Create(file, node.Line.Span, scene.File.Source.Lines.GetLinePositionSpan(node.Line.Span)),
                        $"{node.Path} displays {nested.Model.Name} but has no data_context, so its bindings do nothing until code binds it. Set data_context to the path of its model, or to an empty text if code binds it."));
                }
            }
            if (!isValid)
            {
                return false;
            }
            types.ClearResolved();
            modelImport = "";
            origin = scene.File;
            location = origin.Source.Lines[0];
            var resourcePath = ResourcePath(file, directory) ?? throw new BindingDeclarationException("Scene must belong to the Godot project directory.");
            var resource = SymbolDisplay.FormatLiteral(resourcePath, true);
            var rootType = types.NodeType(scene.File, ".");
            var initializer = rootType == null ? "" : $" {{ RootType = typeof({TypeName(rootType).TrimEnd('?')}) }}";
            var access = IsPublic(model) ? "public" : "internal";
            var summary = SymbolDisplay.FormatLiteral(resourcePath, false).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
            var parentModel = scene.Parent == null ? "" : $"            var parent = scope.Parent<{TypeName(scene.Parent)}>();\n";
            var open = new StringBuilder();
            var close = new StringBuilder();
            foreach (var name in new[] { RegistryName }.Concat(scene.Members.Take(scene.Members.Length - 1)))
            {
                open.AppendLine($"public static partial class {name}").AppendLine("{");
                close.AppendLine("}");
            }
            output.AddSource(
                RegistryName + "." + Join(scene.Members.Select(Unescape)) + ".g.cs",
                $$"""
                  // <auto-generated />
                  #nullable enable
                  {{declaration}}

                  {{open}}
                  /// <summary>
                  /// The compiled bindings of {{summary}} to its model, {{model.Name}}.
                  /// </summary>
                  {{access}} static global::{{Api}}.SceneBinding<{{TypeName(model)}}> {{scene.Members[scene.Members.Length - 1]}} { get; } =
                      new({{resource}}, static (view, scope, model) =>
                      {
                  {{parentModel}}{{body}}
                      }){{initializer}};
                  {{close}}
                  """);
            return true;

            // The type of a node that a path names as %Name.
            ITypeSymbol UniqueNode(string name) =>
                types.UniqueNode(scene.File, name) is not { } path
                    ? throw new BindingDeclarationException($"The scene has no node with the unique name '%{name}'. Turn on Access as Unique Name for it.")
                    : types.NodeType(scene.File, path) ?? throw new BindingDeclarationException($"Set data_node_type to the Godot type of '%{name}'.");

            // Replaces Format=Text by the text that the scene gives to the bound property, in the context that Godot collects it for translators.
            void ReadFormat(BindingOptions options, string nodePath, string property)
            {
                var text = types.Text(scene.File, nodePath, property);
                if (string.IsNullOrEmpty(text))
                {
                    throw new BindingDeclarationException($"Format=Text uses the text of the scene, but '{property}' of this node is empty.");
                }
                if (text!.IndexOf('{') < 0 && !IsTranslationKey(text))
                {
                    throw new BindingDeclarationException(
                        $"Format=Text: '{text}' places no value. Add {{0}} to the text of the node, or use a translation key such as COINS_LABEL.");
                }
                options.Set("Format", text);
                if (options.Context == null && types.Text(scene.File, nodePath, "translation_context") is { Length: > 0 } context)
                {
                    options.Set("Context", context);
                }
            }

            // Compiles one declaration.
            void Append(SceneFile.Binding entry)
            {
                origin = entry.Scene;
                location = entry.Line;
                types.ClearResolved();
                modelImport = NeedsModel(entry) ? scene.ModelImport : "";
                var type = types.NodeType(scene.File, entry.NodePath);
                if (type == null || !Derives(type, "Godot.Node"))
                {
                    throw new BindingDeclarationException("Set data_node_type to the Godot type of this node.");
                }
                var path = SymbolDisplay.FormatLiteral(entry.NodePath, true);
                var key = entry.Key.Split(s_keySeparator, 2);
                // The declaration as errors and the debugger name it at run time.
                BindingOrigin Origin(string? property = null) => new(
                    $"view.GetNode<{(entry.Key == "context" ? "global::Godot.Node" : TypeName(type))}>({path})", "data_" + entry.Key, entry.Value,
                    $"{Path.GetFileName(entry.Scene.Path)}:{entry.Line.LineNumber + 1}", property);
                if (entry.Key == "context")
                {
                    if (entry.Value.Trim().Length == 0)
                    {
                        return;
                    }
                    // An instanced scene binds through its own definition. A node script binds through its BindView declarations.
                    var child = types.Instance(scene.File, entry.NodePath) is { } instance && templates.TryGetValue(instance, out var instanced) ? instanced : null;
                    var contextModel = child?.Model ?? DeclaredModel(type) ??
                        throw new BindingDeclarationException("data_context requires an instanced scene with a declared model, or a node script that declares BindView.");
                    var context = new BindingPath(model, entry.Value, compilation, compilation.Assembly, scene.Parent);
                    if (context.Type != null && !compilation.ClassifyConversion(context.Type, contextModel).IsImplicit)
                    {
                        throw new BindingDeclarationException($"Context must supply {contextModel.Name}.");
                    }
                    if (child?.Parent is { } expected && !compilation.ClassifyConversion(model, expected).IsImplicit)
                    {
                        throw new BindingDeclarationException($"The scene declares {expected.Name} as its parent model, but its parent is {model.Name}.");
                    }
                    // Members of GeneratedScenes initialize in any order, but the bindings only read them once the scene opens.
                    var definition = child == null ? "" : $", {child.FullName}!, model";
                    body.AppendLine($"#line {location.LineNumber + 1} {SymbolDisplay.FormatLiteral(origin.Path, true)}");
                    body.AppendLine($"            scope.BindContext<{TypeName(contextModel)}>({emitter.Start(body, Origin(), null)}, {context.Reader()}{definition});");
                    body.AppendLine("#line default");
                    return;
                }
                if (entry.Key == "errors")
                {
                    body.AppendLine($"#line {location.LineNumber + 1} {SymbolDisplay.FormatLiteral(origin.Path, true)}");
                    emitter.Errors(body, type, entry.Value.Trim(), Origin());
                    body.AppendLine("#line default");
                    return;
                }
                var values = OptionText.Split(entry.Value);
                var options = new BindingOptions { HasUnseenMembers = types.HasUnseenMembers(scene.File, entry.NodePath) };
                var declared = new HashSet<string>();
                var kind = key[0] switch
                {
                    "bind" => BindingKind.Property, "command" => BindingKind.Command, "items" => BindingKind.Items,
                    "content" => BindingKind.Content,
                    _ => throw new BindingDeclarationException($"Unknown binding metadata '{entry.Key}'.")
                };
                // The property as Godot names it.
                var property = key.Length == 2 ? key[1] : null;
                if (key.Length == 2)
                {
                    options.Set(kind == BindingKind.Property ? "Target" : "Signal", kind == BindingKind.Property ? GodotNames.Property(type, key[1]) : GodotNames.Signal(type, key[1]));
                }
                foreach (var option in values.Skip(1))
                {
                    var pair = option.Split(s_optionSeparator, 2);
                    if (pair.Length == 1 && kind is (BindingKind.Items or BindingKind.Content) && option.StartsWith("res://", StringComparison.Ordinal))
                    {
                        if (options.Scene != null)
                        {
                            throw new BindingDeclarationException("Declare one item scene.");
                        }
                        if (isMissing(option))
                        {
                            throw new BindingDeclarationException($"The scene '{option}' does not exist.");
                        }
                        options.Set("Scene", option);
                        continue;
                    }
                    if (pair.Length != 2)
                    {
                        throw new BindingDeclarationException($"Invalid binding option '{option}'.");
                    }
                    // The rest of the name in metadata/data_bind_Glow labels a binding to a Godot path, which a metadata name can't contain.
                    var labeled = pair[0] == "Target" && kind == BindingKind.Property && key.Length == 2 && pair[1].IndexOfAny(['/', ':']) >= 0;
                    if (!declared.Add(pair[0]))
                    {
                        throw new BindingDeclarationException($"{pair[0]} is declared twice.");
                    }
                    options.Set(pair[0], pair[0] switch
                    {
                        "Converter" when kind == BindingKind.Property => types.Find(pair[1]) ??
                                                                   throw new BindingDeclarationException($"Unknown converter '{pair[1]}'."),
                        "Mode" when kind == BindingKind.Property => Array.IndexOf(s_modes, pair[1]) is var mode and >= 0 ? mode :
                            throw new BindingDeclarationException($"Unknown binding mode '{pair[1]}'. Use one of {string.Join(", ", s_modes)}."),
                        "Signal" when kind == BindingKind.Property => GodotNames.Signal(type, pair[1]),
                        "FallbackValue" or "TargetNullValue" or "Format" or "Plural" or "Context" or "ConverterParameter" when kind == BindingKind.Property => pair[1],
                        "Target" when kind == BindingKind.Property && (key.Length == 1 || labeled) => GodotNames.Property(type, pair[1]),
                        "Culture" when kind == BindingKind.Property => pair[1] == "Invariant" || IsCultureName(pair[1]) ? pair[1] :
                            throw new BindingDeclarationException($"Unknown culture '{pair[1]}'. Use a name such as fr-FR, or Invariant."),
                        "Delay" when kind == BindingKind.Property => int.TryParse(pair[1], out var delay) && delay > 0 ? delay :
                            throw new BindingDeclarationException("Delay requires a number of milliseconds."),
                        "Parameter" or "ParameterPath" when kind == BindingKind.Command => pair[1],
                        "ItemCommand" or "ContextPath" or "SelectedItem" or "SelectedItems" or "ItemValuePath" or "ItemTextPath" or "ItemIconPath"
                            or "ItemTooltipPath" or "ItemDisabledPath"
                            when kind == BindingKind.Items => pair[1],
                        "ContextPath" when kind == BindingKind.Content => pair[1],
                        "RowHeight" when kind == BindingKind.Items && pair[1] == "Auto" => -1,
                        "RowHeight" or "ItemWidth" when kind == BindingKind.Items => int.TryParse(pair[1], out var size) && size > 0 ? size :
                            throw new BindingDeclarationException(pair[0] == "RowHeight" ? "RowHeight requires a positive size or Auto." : "ItemWidth requires a positive size."),
                        "Instance" when kind == BindingKind.Items => types.Find(pair[1]) ??
                                                                     throw new BindingDeclarationException($"Unknown instance template '{pair[1]}'."),
                        _ => throw new BindingDeclarationException($"Unknown {key[0]} option '{option}'.")
                    });
                    if (pair[0] == "Target")
                    {
                        property = pair[1];
                    }
                }
                if (options.Format == "Text")
                {
                    ReadFormat(options, entry.NodePath, property ?? "text");
                }
                if (options.Scene is { } res && templates.TryGetValue(SceneFile.ResourceFile(res, directory), out var template))
                {
                    options.Template = new(template.FullName + "!.Bind", template.Model, template.Parent);
                }
                body.AppendLine($"#line {location.LineNumber + 1} {SymbolDisplay.FormatLiteral(origin.Path, true)}");
                emitter.AppendControl(body, type, kind, values[0], options, Origin(property));
                body.AppendLine("#line default");
            }
        }
        catch (BindingDeclarationException error)
        {
            Report(output, origin, location, types.Explain(error.Message, modelImport));
            return false;
        }
    }
}
