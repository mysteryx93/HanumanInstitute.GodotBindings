namespace HanumanInstitute.GodotBindings.Generators;

/// <summary>
/// Generates typed model access and event subscriptions for each node script that declares BindView.
/// </summary>
[Generator(LanguageNames.CSharp)]
public class GodotBindingGenerator : IIncrementalGenerator
{
    // The namespace of the types that applications use, and of those that only generated code uses.
    internal const string Api = "HanumanInstitute.GodotBindings";
    internal const string Compiled = Api + ".Compiled";
    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var views = context.SyntaxProvider.ForAttributeWithMetadataName(
            Api + ".BindViewAttribute",
            static (node, _) => node is ClassDeclarationSyntax,
            static (syntax, _) => syntax);
        context.RegisterSourceOutput(views, static (output, syntax) => Generate(output, syntax));
        // An abstract class shares its subscriptions with the views that derive from it.
        var unbound = context.SyntaxProvider.ForAttributeWithMetadataName(
                Api + ".SubscribeAttribute",
                static (_, _) => true,
                static (syntax, _) => syntax.TargetSymbol)
            .Where(static member => !member.ContainingType.IsAbstract &&
                                    !member.ContainingType.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == Api + ".BindViewAttribute"));
        context.RegisterSourceOutput(
            unbound,
            static (output, member) =>
                output.ReportDiagnostic(
                    Diagnostic.Create(
                        Diagnostics.Invalid,
                        member.Locations.FirstOrDefault(),
                        $"Declare [BindView(typeof(Model))] on {member.ContainingType.Name} to enable its subscriptions, or make it abstract to share them with the views that derive from it.")));
    }

    // Resolve each subscription at its own location so a single build reports all invalid declarations.
    private static void Generate(SourceProductionContext output, GeneratorAttributeSyntaxContext syntax)
    {
        var view = (INamedTypeSymbol)syntax.TargetSymbol;
        var declaration = (ClassDeclarationSyntax)syntax.TargetNode;
        if (!declaration.Modifiers.Any(SyntaxKind.PartialKeyword) || view.ContainingType != null || view.IsGenericType ||
            !Derives(view, "Godot.Node") || syntax.Attributes[0].ConstructorArguments.Length != 1 ||
            syntax.Attributes[0].ConstructorArguments[0].Value is not INamedTypeSymbol model || !model.IsReferenceType)
        {
            output.ReportDiagnostic(
                Diagnostic.Create(
                    Diagnostics.Invalid,
                    declaration.Identifier.GetLocation(),
                    "BindView requires a top-level, non-generic partial Godot node and a reference-type model."));
            return;
        }

        var compilation = syntax.SemanticModel.Compilation;
        var emitter = new BindingEmitter(view, model, compilation);
        var body = new StringBuilder();
        // The call reaches an override, so a method and its overrides subscribe to each event once.
        var subscribed = new HashSet<string>();
        foreach (var member in SubscriptionMembers(view))
        {
            foreach (var attribute in member.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() != Api + ".SubscribeAttribute" ||
                    !subscribed.Add(Root(member).ToDisplayString() + "|" + attribute.ConstructorArguments.FirstOrDefault().Value))
                {
                    continue;
                }
                try
                {
                    if (!compilation.IsSymbolAccessibleWithin(member, view))
                    {
                        throw new BindingDeclarationException($"{member.Name} must be protected or public, so {view.Name} can subscribe it.");
                    }
                    var location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation().GetLineSpan();
                    if (location.HasValue)
                    {
                        body.AppendLine($"#line {location.Value.StartLinePosition.Line + 1} {SymbolDisplay.FormatLiteral(location.Value.Path, true)}");
                    }
                    emitter.Subscribe(body, member, attribute);
                    if (location.HasValue)
                    {
                        body.AppendLine("#line default");
                    }
                }
                catch (BindingDeclarationException error)
                {
                    output.ReportDiagnostic(
                        Diagnostic.Create(
                            Diagnostics.Invalid,
                            attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? member.Locations[0],
                            error.Message));
                }
            }
        }
        var modelName = TypeName(model);
        var ns = view.ContainingNamespace.IsGlobalNamespace ? "" : $"namespace {view.ContainingNamespace.ToDisplayString()};";
        var compiled = $"global::{Compiled}.ICompiledBindings<{modelName}>";
        var code = $$"""
                     // <auto-generated />
                     #nullable enable
                     {{ns}}
                     partial class @{{view.Name}} : {{compiled}}
                     {
                         /// <summary>
                         /// Binds this node to the supplied model, releasing its previous subscriptions.
                         /// The bindings stop while the node is out of the tree, and resume when it returns.
                         /// </summary>
                         /// <param name="model">The model the node displays and edits.</param>
                         public void BindModel({{modelName}} model)
                         {
                             var scope = global::{{Compiled}}.BindingScope.ForEmbedded(this);
                             scope.ResumeOnReturn(() => BindModel(model));
                             scope.WhenReady(() => (({{compiled}})this).Configure(scope, model));
                         }

                         /// <summary>
                         /// Releases the model. The node keeps what it displays, and no longer binds again when it returns to the tree.
                         /// </summary>
                         public void UnbindModel() => global::{{Compiled}}.BindingScope.Unbind(this);

                         void {{compiled}}.Configure(global::{{Compiled}}.BindingScope scope, {{modelName}} model)
                         {
                     {{body}}
                             scope.Own(() => OnModelUnbound(model));
                             OnModelBound(model);
                         }

                         // Implement it to keep the model, for a node that reads it every frame.
                         partial void OnModelBound({{modelName}} model);

                         // Implement it to release what OnModelBound set up. It runs once when the binding to the model ends:
                         // when another model replaces it, when the node leaves the tree, or when OnModelBound fails.
                         partial void OnModelUnbound({{modelName}} model);
                     }
                     """;
        output.AddSource(view.ToDisplayString() + ".Bindings.g.cs", code);
    }

    // The members of the view and of its base classes, up to Godot's own.
    private static IEnumerable<ISymbol> SubscriptionMembers(INamedTypeSymbol view)
    {
        for (var type = view; type != null && type.ContainingNamespace.ToDisplayString() != "Godot"; type = type.BaseType)
        {
            foreach (var member in type.GetMembers())
            {
                yield return member;
            }
        }
    }

    // The method that a chain of overrides starts from.
    private static ISymbol Root(ISymbol member)
    {
        while (member is IMethodSymbol { OverriddenMethod: { } replaced })
        {
            member = replaced;
        }
        return member.OriginalDefinition;
    }

    internal static string TypeName(ITypeSymbol type) => type.ToDisplayString(
        SymbolDisplayFormat.FullyQualifiedFormat
            .WithMiscellaneousOptions(
                SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
                SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));

    internal static bool Derives(ITypeSymbol type, string expected)
    {
        for (var current = type as INamedTypeSymbol; current != null; current = current.BaseType)
        {
            if (current.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString() == expected)
            {
                return true;
            }
        }
        return false;
    }
}
