using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

namespace HanumanInstitute.GodotLocalization.Tests;

/// <summary>Runs the checks inside Godot, and fails on any error they don't cause on purpose.</summary>
public partial class TestRunner : Control
{
    public override async void _Ready()
    {
        var errors = new EngineErrors();
        OS.AddLogger(errors);
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            using (new FrenchTranslations())
            {
                LocalizedTextChecks.Run(this);
                StringLocalizerChecks.Run();
                await LanguageChecks.RunAsync(this);
            }
            CheckErrors(errors);
            Finish(await RunContractsAsync(errors));
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            await RunContractsAsync(errors);
            Finish(1);
        }

        void Finish(int failures)
        {
            GD.Print(failures == 0 ? "SUITE PASSED" : "SUITE FAILED");
            GetTree().Quit(failures == 0 ? 0 : 1);
        }
    }

    // Runs each documented use alone, so that one failure doesn't hide the others, and returns how many failed.
    private async Task<int> RunContractsAsync(EngineErrors errors)
    {
        var failures = 0;
        foreach (var item in typeof(UsageContracts).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            using var french = new FrenchTranslations();
            var stage = new Control();
            AddChild(stage);
            errors.Clear();
            try
            {
                await (Task)item.Invoke(null, [stage])!;
                CheckErrors(errors);
                GD.Print("PASS " + item.Name);
            }
            catch (Exception error)
            {
                failures++;
                GD.Print($"FAIL {item.Name}: {((error as TargetInvocationException)?.InnerException ?? error).Message}");
            }
            stage.Free();
        }
        return failures;
    }

    private static void CheckErrors(EngineErrors errors) =>
        Check(errors.Unexpected.Count == 0, "Godot reported errors that no check causes on purpose:\n" + string.Join("\n", errors.Unexpected.Distinct()));

    /// <summary>Fails the suite unless a condition holds.</summary>
    public static void Check(bool valid, string message)
    {
        if (!valid)
        {
            throw new InvalidOperationException(message);
        }
    }

    /// <summary>Fails the suite unless a text is the expected one.</summary>
    public static void CheckText(string expected, string actual) => Check(expected == actual, $"Expected '{expected}', received '{actual}'.");
}
