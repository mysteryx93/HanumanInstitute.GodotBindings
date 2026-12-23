using Godot;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>Counts the cancel keys that reach it, as a dialog that closes on them.</summary>
public partial class CancelListener : Node
{
    public int Cancels { get; private set; }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel"))
        {
            Cancels++;
        }
    }
}
