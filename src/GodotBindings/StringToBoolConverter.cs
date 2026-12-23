using System.Globalization;

namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Enables or shows a control when the source contains nonblank text.
/// </summary>
public class StringToBoolConverter : IBindingConverter<string?, bool>
{
    /// <inheritdoc />
    public bool Convert(string? value, CultureInfo culture) => !string.IsNullOrWhiteSpace(value);
}
