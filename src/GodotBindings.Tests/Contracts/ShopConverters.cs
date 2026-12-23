using System;
using System.Globalization;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

public enum NumeralCase { Upper, Lower }

public class NumeralConverter(NumeralCase letters) : IBindingConverter<int, string>
{
    public string Convert(int value, CultureInfo culture) => new(letters == NumeralCase.Upper ? 'I' : 'i', value);
}

public class PercentConverter : ITwoWayBindingConverter<float, double>
{
    public double Convert(float value, CultureInfo culture) => value * 100;
    public float ConvertBack(double value, CultureInfo culture) => value > 90 ? throw new FormatException() : (float)value / 100;
}

/// <summary>Shows the culture that it receives.</summary>
public class CultureConverter : IBindingConverter<double, string>
{
    public string Convert(double value, CultureInfo culture) => culture.Name;
}

/// <summary>Counts its own calls, which tells whether two bindings share it.</summary>
public class CountingConverter : IBindingConverter<int, string>
{
    private int _calls;
    public string Convert(int value, CultureInfo culture) => $"{value}:{++_calls}";
}

/// <summary>Accepts a null.</summary>
public class LoudConverter : IBindingConverter<string?, string?>
{
    public string? Convert(string? value, CultureInfo culture) => value == null ? "quiet" : value.Length == 0 ? null : value + "!";
}

/// <summary>Doesn't accept a missing size.</summary>
public class SizeConverter : IBindingConverter<int, string>
{
    public string Convert(int value, CultureInfo culture) => value > 10 ? "large" : "small";
}

public class RatioConverter : IBindingConverter<(int Coins, int Slots), double>
{
    public double Convert((int Coins, int Slots) value, CultureInfo culture) => 100.0 * value.Coins / value.Slots;
}

public class HealthColorConverter : IBindingConverter<float, Color>
{
    public Color Convert(float value, CultureInfo culture) => new(1 - value, value, 0);
}

public class EraConverter : IBindingConverter<DateTime, EraDate>
{
    public EraDate Convert(DateTime value, CultureInfo culture) => new(value);
}

public class LedgerConverter : IBindingConverter<(int Coins, DateTime Since), (int, EraDate)>
{
    public (int, EraDate) Convert((int Coins, DateTime Since) value, CultureInfo culture) => (value.Coins, new(value.Since));
}

/// <summary>A date in the Japanese calendar of eras, whatever the culture.</summary>
public readonly record struct EraDate(DateTime Date) : IFormattable
{
    private static readonly CultureInfo s_culture = new("ja-JP") { DateTimeFormat = { Calendar = new JapaneseCalendar() } };
    public string ToString(string? format, IFormatProvider? provider) => Date.ToString(format, s_culture);
}
