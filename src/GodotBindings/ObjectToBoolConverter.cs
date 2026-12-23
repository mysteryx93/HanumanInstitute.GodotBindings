using System.Globalization;

namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Tells whether there is an object, such as to show a panel while an item is selected.
/// With ConverterParameter, it tells whether the value shows as that text, such as the name of an enum value.
/// </summary>
/// <param name="text">The text to compare the value with, or null to accept any object.</param>
public class ObjectToBoolConverter(string? text = null) : IBindingConverter<object?, bool>
{
    /// <inheritdoc />
    public bool Convert(object? value, CultureInfo culture) =>
        text == null ? value != null : BindingText.Show(value, CultureInfo.InvariantCulture) == text;
}
