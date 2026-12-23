using System.Collections.Generic;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

// A 3D unit whose script receives the unit's hits alongside the scene's bindings.
[BindView(typeof(Unit))]
public partial class UnitView : Node3D
{
    public List<int> Hits { get; } = [];

    [Subscribe(nameof(Unit.Hit))]
    private void OnHit(int damage) => Hits.Add(damage);
}
