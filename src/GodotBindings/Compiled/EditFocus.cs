using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Tells when the player is done with a control. A SpinBox gives the focus to the text box inside it.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class EditFocus
{
    /// <summary>
    /// Calls an action when the player leaves a control, once the control holds the value typed in it.
    /// </summary>
    /// <param name="control">The bound control.</param>
    /// <param name="left">The action.</param>
    /// <returns>The matching disconnect.</returns>
    public static Action OnLeft(Control control, Action left)
    {
        var editor = Editor(control);
        var handler = AfterValue(control, left);
        editor.FocusExited += handler;
        return () => editor.FocusExited -= handler;
    }

    // Calls an action when the player presses Enter in a line of text. Other controls don't tell.
    internal static Action OnSubmitted(Control control, Action submitted)
    {
        if (Editor(control) is not LineEdit edit)
        {
            return () => { };
        }
        var handler = AfterValue(control, submitted);
        void Submitted(string _) => handler();
        edit.TextSubmitted += Submitted;
        return () => edit.TextSubmitted -= Submitted;
    }

    // The control that receives the keys and the focus.
    internal static Control Editor(Control control) => control is SpinBox box ? box.GetLineEdit() : control;

    // Writes the value of a SpinBox in its text box again. Godot does it only when the value or its suffix changes.
    internal static void ShowValue(SpinBox box)
    {
        var suffix = box.Suffix;
        box.Suffix = suffix + " ";
        box.Suffix = suffix;
    }

    // A SpinBox reads its text after the signals of the text box, so the action waits for the end of the callback.
    private static Action AfterValue(Control control, Action action) => control is not SpinBox ? action : () => Callable.From(() =>
    {
        if (GodotObject.IsInstanceValid(control))
        {
            action();
        }
    }).CallDeferred();
}
