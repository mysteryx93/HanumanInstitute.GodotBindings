using System.Globalization;

namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Converts a value of the model for a control that the player can edit, and the edit back.
/// </summary>
/// <typeparam name="TSource">The type of the value.</typeparam>
/// <typeparam name="TTarget">The type of the node property.</typeparam>
public interface ITwoWayBindingConverter<TSource, TTarget> : IBindingConverter<TSource, TTarget>
{
    /// <summary>
    /// Converts an edit for the model.
    /// </summary>
    /// <param name="value">The value of the control.</param>
    /// <param name="culture">The culture of the binding: its Culture option, or else the current culture.</param>
    /// <returns>The value to write to the model.</returns>
    /// <exception cref="FormatException">The converter refuses the edit, which then writes nothing.</exception>
    TSource ConvertBack(TTarget value, CultureInfo culture);
}
