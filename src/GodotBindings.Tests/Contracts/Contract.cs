using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>Opens the scene of a contract, and compares what it shows.</summary>
public static class Contract
{
    /// <summary>Creates a scene of the Scenes folder, binds it and adds it to the tree.</summary>
    /// <exception cref="InvalidOperationException">The build refused a binding of the scene.</exception>
    public static Node Open(Node parent, string scene, object model)
    {
        var binding = Find(scene);
        var view = binding.CreateScene();
        parent.AddChild(view);
        binding.GetType().GetMethod("Bind")!.Invoke(binding, [view, model]);
        return view;
    }

    /// <summary>Waits for a number of seconds of the game.</summary>
    public static async Task Wait(Node node, double seconds) => await node.ToSignal(node.GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    /// <summary>Waits for the next frame.</summary>
    public static async Task Frame(Node node) => await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>Types a text as the player does.</summary>
    public static void Type(LineEdit edit, string text)
    {
        edit.Text = text;
        edit.EmitSignal(LineEdit.SignalName.TextChanged, text);
    }

    /// <summary>Fails the contract unless both values are equal.</summary>
    public static void Equal<T>(T expected, T actual, string what)
    {
        if (!Equals(expected, actual))
        {
            throw new InvalidOperationException($"{what}: expected '{expected}', received '{actual}'.");
        }
    }

    /// <summary>Fails the contract unless a label or another node shows a text.</summary>
    public static void Shows(Node view, string node, string expected) => Equal(expected, view.GetNode(node).Get("text").AsString(), node);

    // Looks the scene up by name, as the build leaves out the member of a scene that it refuses.
    private static SceneBinding Find(string scene) =>
        (SceneBinding?)typeof(GeneratedScenes.Contracts.Scenes).GetFields(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(x => x.Name == scene)?.GetValue(null) ??
        (SceneBinding?)typeof(GeneratedScenes.Contracts.Scenes).GetProperty(scene)?.GetValue(null) ??
        throw new InvalidOperationException($"The build refused a binding of {scene}.tscn.");
}
