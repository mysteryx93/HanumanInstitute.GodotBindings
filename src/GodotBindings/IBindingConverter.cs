using System.Globalization;

namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Converts a value of the model to show it in another form.
/// A binding of several values passes them as a tuple, and one with a Format can receive a tuple back.
/// ConverterParameter goes to the constructor of the class.
/// </summary>
/// <typeparam name="TSource">The type of the value.</typeparam>
/// <typeparam name="TTarget">The type of the node property, or any type when the binding has a Format.</typeparam>
public interface IBindingConverter<in TSource, out TTarget>
{
    /// <summary>
    /// Converts a value for display.
    /// </summary>
    /// <param name="value">The value of the model.</param>
    /// <param name="culture">The culture of the binding: its Culture option, or else the current culture.</param>
    /// <returns>The value to display.</returns>
    TTarget Convert(TSource value, CultureInfo culture);
}
