namespace HanumanInstitute.GodotBindings.Compiled;

// An edit that the player made and that the model doesn't have yet. It is written after a pause, when the player presses Enter
// or leaves the control, or when the binding ends. The cancel key drops it, and does nothing else then.
internal class PendingEdit
{
    private static readonly StringName s_cancel = "ui_cancel";
    private readonly Node _target;
    // The pause in seconds, or null when the binding itself writes once the player leaves the control.
    private readonly double? _delay;
    private readonly Action _write;
    private readonly Action _restore;
    private SceneTreeTimer? _timer;
    // Whether the control holds an edit, and whether the text box of a SpinBox holds a text that the SpinBox hasn't read.
    private bool _isEdited;
    private bool _isTyped;

    internal PendingEdit(BindingScope scope, Node target, Func<Action, Action> listen, int delay, Action write, Action restore)
    {
        _target = target;
        _delay = delay > 0 ? delay / 1000.0 : null;
        _write = write;
        _restore = restore;
        scope.Own(target, listen(Edited));
        if (target is Control control)
        {
            var editor = EditFocus.Editor(control);
            editor.GuiInput += Pressed;
            scope.Own(target, () => editor.GuiInput -= Pressed);
        }
        if (target is SpinBox box)
        {
            var text = box.GetLineEdit();
            void Typed(string _) => _isTyped = true;
            void Submitted(string _) => _isTyped = false;
            text.TextChanged += Typed;
            text.TextSubmitted += Submitted;
            scope.Own(box, () =>
            {
                text.TextChanged -= Typed;
                text.TextSubmitted -= Submitted;
            });
        }
        if (_delay == null)
        {
            return;
        }
        if (target is Control focused)
        {
            scope.Own(target, EditFocus.OnLeft(focused, Write));
            scope.Own(target, EditFocus.OnSubmitted(focused, Write));
        }
        scope.Own(target, Write);
    }

    internal bool IsWaiting => _isEdited || _isTyped;

    // Forgets the edit, and a typed text, which a SpinBox would still read once the player leaves it.
    internal void Drop()
    {
        _isEdited = false;
        if (_isTyped)
        {
            _isTyped = false;
            EditFocus.ShowValue((SpinBox)_target);
        }
    }

    private void Edited()
    {
        if (DisplayGuard.IsDisplaying(_target))
        {
            return;
        }
        _isEdited = true;
        _isTyped = false;
        if (_delay is not { } delay)
        {
            return;
        }
        // Each edit starts the pause again.
        if (_timer != null)
        {
            _timer.TimeLeft = delay;
        }
        else if (_target.IsInsideTree())
        {
            _timer = _target.GetTree().CreateTimer(delay, true, false, true);
            _timer.Timeout += Elapsed;
        }
    }

    private void Elapsed()
    {
        _timer = null;
        if (GodotObject.IsInstanceValid(_target))
        {
            Write();
        }
    }

    private void Write()
    {
        _isTyped = false;
        if (_isEdited)
        {
            _isEdited = false;
            _write();
        }
    }

    private void Pressed(InputEvent input)
    {
        if (IsWaiting && input.IsActionPressed(s_cancel))
        {
            Drop();
            _restore();
            EditFocus.Editor((Control)_target).AcceptEvent();
        }
    }
}
