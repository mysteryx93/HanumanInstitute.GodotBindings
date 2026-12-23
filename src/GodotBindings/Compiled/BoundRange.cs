namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Coordinates the model limits and requested value of a single native range.
/// </summary>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public class BoundRange
{
    private readonly global::Godot.Range _control;
    private double? _minimum, _maximum, _value;
    private bool _applying;

    internal BoundRange(global::Godot.Range control) => _control = control;

    /// <summary>
    /// Displays the model minimum and reapplies any requested value.
    /// </summary>
    /// <param name="value">The model minimum.</param>
    public void SetMinValue(double value)
    {
        _minimum = value;
        Apply();
    }

    /// <summary>
    /// Displays the model maximum and reapplies any requested value.
    /// </summary>
    /// <param name="value">The model maximum.</param>
    public void SetMaxValue(double value)
    {
        _maximum = value;
        Apply();
    }

    /// <summary>
    /// Retains the requested value when the native control clamps its display.
    /// </summary>
    /// <param name="value">The model value.</param>
    public void SetValue(double value)
    {
        _value = value;
        Apply();
    }

    private void Apply()
    {
        var wasApplying = _applying;
        _applying = true;
        try
        {
            if (_minimum is double min && _control.MinValue != min)
            {
                _control.MinValue = min;
            }
            if (_maximum is double max && _control.MaxValue != max)
            {
                _control.MaxValue = max;
            }
            if (_value is double value && _control.Value != value)
            {
                _control.Value = value;
            }
        }
        finally
        {
            _applying = wasApplying;
        }
    }

    /// <summary>
    /// Forwards user edits while suppressing value changes caused by bound limits.
    /// </summary>
    /// <param name="write">Writes the control's value to the model.</param>
    public void Edited(Action write)
    {
        if (_applying)
        {
            return;
        }
        if (_value.HasValue)
        {
            _value = _control.Value;
        }
        write();
    }
}
