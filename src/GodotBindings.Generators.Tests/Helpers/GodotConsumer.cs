using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Threading;
using HanumanInstitute.GodotBindings;
using HanumanInstitute.GodotBindings.Generators;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace HanumanInstitute.GodotBindings.Generators.Tests;

/// <summary>
/// Builds a C# project of a Godot game with the scene generator, and finds its scenes as the running game does.
/// </summary>
/// <param name="rootNamespace">The root namespace.</param>
/// <param name="source">The C# source of the project.</param>
/// <param name="folder">The project's folder in the game, or empty for the game's own project.</param>
/// <param name="assembly">The assembly name, or null for the root namespace.</param>
/// <param name="references">The projects it references.</param>
public class GodotConsumer(string rootNamespace, string source, string folder = "", string? assembly = null, params GodotConsumer[] references)
{
    private static readonly string s_gameDirectory = Path.GetFullPath("GodotGame");
    private static readonly MetadataReference[] s_libraries =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
        .Append(typeof(global::Godot.Control).Assembly.Location)
        .Append(typeof(SceneBinding).Assembly.Location)
        .Append(typeof(GodotLocalization.GodotLanguage).Assembly.Location)
        .Distinct().Select(x => MetadataReference.CreateFromFile(x)).ToArray();
    private readonly List<AdditionalText> _files = [];
    private (Compilation Compilation, Diagnostic[] Errors, Diagnostic[] Warnings)? _output;

    private (Compilation Compilation, Diagnostic[] Errors, Diagnostic[] Warnings) Output => _output ??= Build();

    /// <summary>
    /// Gets the generator and compiler errors of the build.
    /// </summary>
    public string[] Errors => Output.Errors.Select(x => x.GetMessage()).ToArray();

    /// <summary>
    /// Gets the warnings of the scene generator.
    /// </summary>
    public string[] Warnings => Output.Warnings.Select(x => x.GetMessage()).ToArray();

    /// <summary>
    /// Gets the generated files that have a name.
    /// </summary>
    public CSharpSyntaxTree[] Generated(string file) =>
        Output.Compilation.SyntaxTrees.OfType<CSharpSyntaxTree>().Where(x => Path.GetFileName(x.FilePath) == file).ToArray();

    /// <summary>
    /// Adds a scene with a Control root and one line of metadata, or none.
    /// </summary>
    public GodotConsumer WithScene(string path, string metadata = "") => WithFile(path, $"""
        [gd_scene format=3]
        [node name="Root" type="Control"]
        {metadata}
        """);

    /// <summary>
    /// Adds a file to the project folder, such as a scene.
    /// </summary>
    public GodotConsumer WithFile(string path, string contents)
    {
        _files.Add(new ProjectFile(Path.Combine(ProjectDirectory, path), contents));
        return this;
    }

    /// <summary>
    /// Starts the game and finds the res:// path of the scene that displays a model type of this project or its references, or null.
    /// </summary>
    public string? FindScene(string model)
    {
        Assert.Empty(Errors);
        var context = new AssemblyLoadContext("Godot game", isCollectible: true);
        try
        {
            // Referenced projects load first, but only the game starts.
            foreach (var reference in references)
            {
                Assert.Empty(reference.Errors);
                reference.Load(context);
            }
            RuntimeHelpers.RunModuleConstructor(Load(context).ManifestModule.ModuleHandle);
            var type = context.Assemblies.Select(x => x.GetType(model)).First(x => x != null)!;
            return SceneRegistry.Find(type)?.Path;
        }
        finally
        {
            context.Unload();
        }
    }

    private string ProjectDirectory => Path.Combine(s_gameDirectory, folder);

    private System.Reflection.Assembly Load(AssemblyLoadContext context)
    {
        using var image = new MemoryStream();
        Assert.True(Output.Compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken).Success);
        image.Position = 0;
        return context.LoadFromStream(image);
    }

    private (Compilation Compilation, Diagnostic[] Errors, Diagnostic[] Warnings) Build()
    {
        var token = TestContext.Current.CancellationToken;
        var compilation = CSharpCompilation.Create(
            assembly ?? rootNamespace,
            [CSharpSyntaxTree.ParseText(source, cancellationToken: token)],
            s_libraries.Concat(references.Select(x => x.Output.Compilation.ToMetadataReference())),
            new(OutputKind.DynamicallyLinkedLibrary));
        var options = new ProjectOptions(new()
        {
            ["build_property.MSBuildProjectDirectory"] = ProjectDirectory,
            ["build_property.GodotProjectDir"] = s_gameDirectory + Path.DirectorySeparatorChar,
            ["build_property.RootNamespace"] = rootNamespace
        });
        CSharpGeneratorDriver.Create([new SceneBindingGenerator().AsSourceGenerator()], _files, optionsProvider: options)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var diagnostics, token);
        return (generated, diagnostics.Concat(generated.GetDiagnostics(token)).Where(x => x.Severity == DiagnosticSeverity.Error).ToArray(),
            diagnostics.Where(x => x.Severity == DiagnosticSeverity.Warning).ToArray());
    }

    private class ProjectFile(string path, string contents) : AdditionalText
    {
        public override string Path => path;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(contents);
    }

    private class ProjectOptions(Dictionary<string, string> properties) : AnalyzerConfigOptionsProvider
    {
        private static readonly Options s_empty = new([]);
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(properties);
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => s_empty;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => s_empty;
    }

    private class Options(Dictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value) =>
            values.TryGetValue(key, out value);
    }
}
