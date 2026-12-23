using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The files that docs/editor.md says a build leaves for the add-on.</summary>
public static class SuggestionContracts
{
    public static Task Build_WritesTheNamesOfTheProject(Control stage)
    {
        var folder = ProjectSettings.GlobalizePath("res://.godot/godot_bindings");
        var file = Directory.Exists(folder) ? Directory.GetFiles(folder, "Suggestions.g.cs", SearchOption.AllDirectories).SingleOrDefault() : null;
        Equal(true, file != null && File.ReadAllText(file).Contains("res://Contracts/Scenes/Watched.tscn", StringComparison.Ordinal), "A file that lists the scenes");
        return Task.CompletedTask;
    }
}
