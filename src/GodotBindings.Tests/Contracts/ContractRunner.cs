using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>Runs each contract of the documentation alone, so that one failure doesn't hide the others.</summary>
public static class ContractRunner
{
    /// <summary>Runs the public methods of the classes whose name ends with Contracts, and returns how many failed.</summary>
    public static async Task<int> RunAsync(Control parent)
    {
        var failures = 0;
        var cases = typeof(ContractRunner).Assembly.GetTypes().Where(x => x.Namespace == typeof(ContractRunner).Namespace && x.Name.EndsWith("Contracts", StringComparison.Ordinal))
            .OrderBy(x => x.Name, StringComparer.Ordinal)
            .SelectMany(x => x.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)).ToArray();
        foreach (var item in cases)
        {
            var name = $"{item.DeclaringType!.Name}.{item.Name}";
            var stage = new Control { Size = new Vector2(400, 300) };
            parent.AddChild(stage);
            var errors = new EngineErrors();
            OS.AddLogger(errors);
            try
            {
                await ((Task)item.Invoke(null, [stage])!).WaitAsync(TimeSpan.FromSeconds(10));
                Contract.Equal("", string.Join("; ", errors.Unexpected), "Errors of Godot");
                GD.Print("PASS " + name);
            }
            catch (Exception error)
            {
                failures++;
                GD.Print($"FAIL {name}: {((error as TargetInvocationException)?.InnerException ?? error).Message}");
            }
            finally
            {
                OS.RemoveLogger(errors);
                stage.Free();
            }
        }
        GD.Print($"CONTRACTS {cases.Length - failures} of {cases.Length} hold");
        return failures;
    }
}
