namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Selects which end of a binding supplies updates.
/// </summary>
public enum BindingMode
{
    /// <summary>
    /// Uses two-way for editable targets and one-way for display.
    /// </summary>
    Default,
    /// <summary>
    /// Observes the model.
    /// </summary>
    OneWay,
    /// <summary>
    /// Observes the model and the control.
    /// </summary>
    TwoWay,
    /// <summary>
    /// Reads the model once.
    /// </summary>
    OneTime,
    /// <summary>
    /// Writes the control value into the model.
    /// </summary>
    OneWayToSource
}
