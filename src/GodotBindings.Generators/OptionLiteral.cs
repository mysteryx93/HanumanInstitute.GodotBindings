using System.Globalization;
using static HanumanInstitute.GodotBindings.Generators.GodotBindingGenerator;

namespace HanumanInstitute.GodotBindings.Generators;

/// <summary>
/// Converts a value written in scene metadata to C#.
/// </summary>
internal static class OptionLiteral
{
    private const NumberStyles Integer = NumberStyles.AllowLeadingSign;
    private const NumberStyles Fraction = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;
    private static readonly CultureInfo s_culture = CultureInfo.InvariantCulture;

    /// <summary>
    /// Gets the C# expression of a value, or null when the text isn't a value of the type.
    /// </summary>
    /// <param name="type">
    /// The type to convert to: a string, a char, a number, a bool, an enum, a Godot color written as #rrggbb, a Godot vector
    /// written as 1, 2, a StringName, a NodePath, a resource written as its res:// path, or the nullable form of one of these.
    /// </param>
    /// <param name="text">The text in the metadata.</param>
    internal static string? Emit(ITypeSymbol type, string text)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            type = nullable.TypeArguments[0];
        }
        if (type.TypeKind == TypeKind.Enum)
        {
            return type.GetMembers(text).OfType<IFieldSymbol>().Any(x => x.IsConst) ? $"{TypeName(type)}.@{text}" : null;
        }
        return type.SpecialType switch
        {
            SpecialType.System_String => SymbolDisplay.FormatLiteral(text, true),
            SpecialType.System_Char when text.Length == 1 => SymbolDisplay.FormatLiteral(text[0], true),
            SpecialType.System_Boolean when text is "true" or "false" => text,
            SpecialType.System_Int32 when int.TryParse(text, Integer, s_culture, out var value) => value.ToString(s_culture),
            SpecialType.System_UInt32 when uint.TryParse(text, NumberStyles.None, s_culture, out var value) => value.ToString(s_culture) + "u",
            SpecialType.System_Int64 when long.TryParse(text, Integer, s_culture, out var value) => value.ToString(s_culture) + "L",
            SpecialType.System_UInt64 when ulong.TryParse(text, NumberStyles.None, s_culture, out var value) => value.ToString(s_culture) + "UL",
            SpecialType.System_Int16 when short.TryParse(text, Integer, s_culture, out var value) => $"(short){value.ToString(s_culture)}",
            SpecialType.System_UInt16 when ushort.TryParse(text, NumberStyles.None, s_culture, out var value) => $"(ushort){value.ToString(s_culture)}",
            SpecialType.System_Byte when byte.TryParse(text, NumberStyles.None, s_culture, out var value) => $"(byte){value.ToString(s_culture)}",
            SpecialType.System_SByte when sbyte.TryParse(text, Integer, s_culture, out var value) => $"(sbyte){value.ToString(s_culture)}",
            SpecialType.System_Decimal when decimal.TryParse(text, Fraction, s_culture, out var value) => value.ToString(s_culture) + "m",
            SpecialType.System_Single or SpecialType.System_Double when TryFraction(text, type.SpecialType == SpecialType.System_Single, out var value) =>
                $"({TypeName(type)}){value.ToString("R", s_culture)}",
            _ => GodotValue(type, text)
        };
    }

    // Converts the text to a Godot value type, a name, a node path or a resource.
    private static string? GodotValue(ITypeSymbol type, string text)
    {
        var name = type.ToDisplayString();
        return name switch
        {
            "Godot.StringName" or "Godot.NodePath" => $"new {TypeName(type)}({SymbolDisplay.FormatLiteral(text, true)})",
            "Godot.Color" when IsHexColor(text) => $"new global::Godot.Color({SymbolDisplay.FormatLiteral(text, true)})",
            "Godot.Vector2" or "Godot.Vector3" or "Godot.Vector4" => Vector(type, text, false),
            "Godot.Vector2I" or "Godot.Vector3I" or "Godot.Vector4I" => Vector(type, text, true),
            _ when text.StartsWith("res://", StringComparison.Ordinal) && Derives(type, "Godot.Resource") =>
                $"global::Godot.GD.Load<{TypeName(type)}>({SymbolDisplay.FormatLiteral(text, true)})",
            _ => null
        };
    }

    // Reads a finite number that fits the type. A text such as NaN is not a C# literal.
    private static bool TryFraction(string text, bool single, out double value) =>
        double.TryParse(text, Fraction, s_culture, out value) && !double.IsNaN(value) && Math.Abs(value) <= (single ? float.MaxValue : double.MaxValue);

    // Accepts #rgb, #rgba, #rrggbb or #rrggbbaa.
    private static bool IsHexColor(string text) =>
        text.Length is 4 or 5 or 7 or 9 && text[0] == '#' && text.Skip(1).All(Uri.IsHexDigit);

    // Converts "1, 2" to a vector of that many components.
    private static string? Vector(ITypeSymbol type, string text, bool integer)
    {
        var parts = text.Split(',').Select(x => x.Trim()).ToArray();
        if (parts.Length != type.Name["Vector".Length] - '0')
        {
            return null;
        }
        var values = new List<string>();
        foreach (var part in parts)
        {
            if (integer && int.TryParse(part, Integer, s_culture, out var whole))
            {
                values.Add(whole.ToString(s_culture));
            }
            else if (!integer && TryFraction(part, true, out var fraction))
            {
                values.Add(((float)fraction).ToString("R", s_culture) + "f");
            }
            else
            {
                return null;
            }
        }
        return $"new {TypeName(type)}({string.Join(", ", values)})";
    }
}
