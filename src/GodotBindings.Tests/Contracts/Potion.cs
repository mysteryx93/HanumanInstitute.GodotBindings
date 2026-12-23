using Godot;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>A model that is edited in the Inspector, and reports its changes as Godot resources do.</summary>
[GlobalClass]
public partial class Potion : Resource
{
    [Export]
    public int Price { get; set { field = value; EmitChanged(); } } = 5;

    [Export]
    public Potion? Refill { get; set { field = value; EmitChanged(); } }
}
