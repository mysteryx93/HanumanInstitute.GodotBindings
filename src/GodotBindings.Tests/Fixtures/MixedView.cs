using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

[BindView(typeof(Choice))]
public partial class MixedView : Control
{
    public int Events { get; private set; }

    [Subscribe(nameof(Choice.Presented))]
    private void Presented() => Events++;
}
