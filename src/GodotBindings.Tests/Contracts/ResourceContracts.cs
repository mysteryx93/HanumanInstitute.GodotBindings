using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotLocalization;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The Godot resources that docs/bindings.md binds as models.</summary>
public static class ResourceContracts
{
    public static Task Changed_UpdatesTheBindings(Control stage)
    {
        var model = new Shop { Potion = new() };
        var view = Open(stage, "ResourceModel", model);
        Shows(view, "Price", "5");
        Shows(view, "Refill", "");

        model.Potion.Price = 8;
        Shows(view, "Price", "8");
        model.Potion.Refill = new() { Price = 2 };
        Shows(view, "Refill", "2");
        model.Potion.Refill.Price = 3;
        Shows(view, "Refill", "3");
        view.GetNode<SpinBox>("Edit").Value = 11;
        Equal(11, model.Potion.Price, "Resource after an edit");
        Shows(view, "Price", "11");
        return Task.CompletedTask;
    }

    public static Task Replaced_StopsFollowingTheFormerResource(Control stage)
    {
        var former = new Potion();
        var model = new Shop { Potion = former };
        var view = Open(stage, "ResourceModel", model);
        model.Potion = new() { Price = 20 };
        former.Price = 6;
        Shows(view, "Price", "20");
        Equal(0, former.GetSignalConnectionList(Resource.SignalName.Changed).Count, "Connections of the former resource");

        var current = model.Potion;
        view.Free();
        current.Price = 21;
        Equal(0, current.GetSignalConnectionList(Resource.SignalName.Changed).Count, "Connections after the scene ended");
        return Task.CompletedTask;
    }
}
