using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Opens scenes as a host does.</summary>
public static class TestScene
{
    /// <summary>Creates a scene, binds it for a host and adds it to the tree.</summary>
    public static Node Open(Node parent, SceneBinding scene, object model)
    {
        var view = scene.CreateScene();
        scene.BindHosted(view, model);
        parent.AddChild(view);
        return view;
    }
}
