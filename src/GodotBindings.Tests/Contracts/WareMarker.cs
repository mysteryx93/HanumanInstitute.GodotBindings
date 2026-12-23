using System;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>Draws a ware, unless it is sold.</summary>
public class WareMarker : IMultiMeshTemplate<Ware>
{
    public void Write(Ware item, MultiMeshInstanceWriter instance) =>
        instance.SetTransform(item.IsSold ? throw new InvalidOperationException($"{item.Name} is sold.") : Transform3D.Identity);
}
