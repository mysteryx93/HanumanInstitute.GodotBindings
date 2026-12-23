using System.Collections.Generic;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

// Records when its models are bound and unbound.
[BindView(typeof(Choice))]
public partial class HookView : Control
{
    public List<string> Calls { get; } = [];

    partial void OnModelBound(Choice model) => Calls.Add("+" + model.Name);

    partial void OnModelUnbound(Choice model) => Calls.Add("-" + model.Name);
}
