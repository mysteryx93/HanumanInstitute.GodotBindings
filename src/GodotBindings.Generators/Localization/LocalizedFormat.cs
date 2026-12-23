using System.Globalization;

namespace HanumanInstitute.GodotBindings.Generators.Localization;

// A text that Godot translates, with the number of values it places.
internal class LocalizedFormat(string format, string? plural, string context, int count)
{
    internal string Format { get; } = format;
    internal string? Plural { get; } = plural;
    internal string Context { get; } = context;
    internal int Count { get; } = count;

    // Whether a composite format is valid with a number of values.
    internal static bool IsValid(string format, int count)
    {
        try
        {
            _ = string.Format(CultureInfo.InvariantCulture, format, Enumerable.Repeat<object>("value", count).ToArray());
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
