using System.Linq;
using System.Runtime.CompilerServices;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Decides whether a button is disabled, from its Disabled binding and the commands it runs.
/// The button is disabled while the binding says so, or while none of its commands can run.
/// </summary>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public class ButtonAvailability
{
    // Shared by the sessions that bind one button, such as an item scene and the list that runs a command with it.
    private static readonly ConditionalWeakTable<BaseButton, ButtonAvailability> s_buttons = new();
    private readonly BaseButton _button;
    private readonly Dictionary<object, bool> _commands = [];
    private bool? _disabled;

    private ButtonAvailability(BaseButton button) => _button = button;

    internal static ButtonAvailability For(BaseButton button) => s_buttons.GetValue(button, x => new(x));

    /// <summary>
    /// Applies the value of a Disabled binding.
    /// </summary>
    /// <param name="disabled">Whether the model disables the button.</param>
    public void SetDisabled(bool disabled)
    {
        _disabled = disabled;
        Apply();
    }

    // Ends the Disabled binding. The button keeps its state until another binding changes it.
    internal void ClearDisabled() => _disabled = null;

    // Applies whether a command can run. The key identifies the command binding.
    internal void SetCommand(object key, bool canRun)
    {
        _commands[key] = canRun;
        Apply();
    }

    internal void RemoveCommand(object key) => _commands.Remove(key);

    private void Apply()
    {
        var disabled = _disabled == true || (_commands.Count > 0 && !_commands.Values.Any(x => x));
        if (_button.Disabled != disabled)
        {
            _button.Disabled = disabled;
        }
    }
}
