using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>When a scene binds again, and when it releases its model, as docs/scenes.md says.</summary>
public static class LifetimeContracts
{
    public static async Task Scene_LeavingAgainBeforeItResumes_BindsOnTheNextReturn(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "Watched", model);
        stage.RemoveChild(view);
        stage.AddChild(view);
        stage.RemoveChild(view);
        await Frame(stage);

        stage.AddChild(view);
        await Frame(stage);
        model.Coins = 8;
        Shows(view, "Coins", "8 coins");
    }

    public static async Task Unbind_WhileOutOfTheTree_ReleasesTheModel(Control stage)
    {
        var (view, model) = OpenAndUnbind(stage);
        await Released(stage, model);
        view.Free();
    }

    public static async Task Scene_FreedBeforeItEntersTheTree_ReleasesTheModel(Control stage) => await Released(stage, BindAndFree());

    public static async Task Unbind_WhileAChildIsOutOfTheTree_ReleasesItsModel(Control stage)
    {
        var (view, child, detail) = OpenWithoutItsChild(stage);
        await Released(stage, detail);
        child.Free();
        view.Free();
    }

    // Models stay in methods of their own, so that no variable of the contract keeps them.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Node View, WeakReference Model) OpenAndUnbind(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "Watched", model);
        stage.RemoveChild(view);
        SceneBinding.Unbind(view);
        return (view, new(model));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference BindAndFree()
    {
        var model = new Shop();
        var view = GeneratedScenes.Contracts.Scenes.Watched.CreateScene();
        GeneratedScenes.Contracts.Scenes.Watched.Bind(view, model);
        view.Free();
        return new(model);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Node View, Node Child, WeakReference Detail) OpenWithoutItsChild(Control stage)
    {
        var detail = new Choice { Name = "Detail" };
        var view = GeneratedScenes.Fixtures.ChoiceDialog.CreateScene();
        stage.AddChild(view);
        GeneratedScenes.Fixtures.ChoiceDialog.Bind(view, new Choice { Detail = detail });
        var child = view.GetNode("Detail");
        view.RemoveChild(child);
        SceneBinding.Unbind(view);
        return (view, child, new(detail));
    }

    private static async Task Released(Node stage, WeakReference model)
    {
        for (var i = 0; i < 10 && model.IsAlive; i++)
        {
            await Frame(stage);
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Equal(false, model.IsAlive, "The model is still held");
    }
}
