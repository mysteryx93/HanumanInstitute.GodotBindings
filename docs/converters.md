# Converters

A converter shows a value in another form, such as a health ratio as a color. Bindings already convert between number types, from an enum to its number, and from any value to text.

```csharp
public class HealthColorConverter : IBindingConverter<float, Color>
{
    public Color Convert(float value, CultureInfo culture) => Colors.Red.Lerp(Colors.Green, value);
}
```

```ini
metadata/data_bind_modulate = "Health | Converter=HealthColorConverter"
```

The build checks that it accepts the type of the model property and returns the type of the node property. A converter of a base type or an interface also accepts the types that derive from it.

Two are included:

**StringToBoolConverter**: Whether a text isn't blank.

**ObjectToBoolConverter**: Whether there is an object, such as to show a panel while an item is selected. With a `ConverterParameter`, whether the value is written as that text, such as `ConverterParameter=Map` for an enum.

## Parameters

`ConverterParameter` goes to the constructor of the converter, in the type that the constructor declares.

```csharp
public class RomanNumeralConverter(NumeralCase letters) : IBindingConverter<int, string>
{
    public string Convert(int value, CultureInfo culture) => ...;
}
```

```ini
metadata/data_bind = "Rank | Converter=RomanNumeralConverter | ConverterParameter=Upper"
```

The build reports a parameter that isn't a `NumeralCase`. For a value that changes while the game runs, bind several values instead.

## Edits

For a control that the player can edit, implement `ITwoWayBindingConverter`, which adds `ConvertBack`, or set `Mode=OneWay`. Throw a `FormatException` to refuse an edit.

```csharp
public class PercentConverter : ITwoWayBindingConverter<float, double>
{
    public double Convert(float value, CultureInfo culture) => value * 100;

    public float ConvertBack(double value, CultureInfo culture) => (float)value / 100;
}
```

## With a format

A converter can return any type when the binding has a `Format`, which then places what the converter returns.

A type that implements `IFormattable` brings its own formats. This converter shows dates in the Japanese calendar of eras, whatever the culture of the game:

```csharp
public class JapaneseDateConverter : IBindingConverter<DateTime, JapaneseDate>
{
    public JapaneseDate Convert(DateTime value, CultureInfo culture) => new(value);
}

public readonly record struct JapaneseDate(DateTime Date) : IFormattable
{
    private static readonly CultureInfo s_culture =
        new("ja-JP") { DateTimeFormat = { Calendar = new JapaneseCalendar() } };

    public string ToString(string? format, IFormatProvider? provider) => Date.ToString(format, s_culture);
}
```

```ini
metadata/data_bind = "Today | Converter=JapaneseDateConverter | Format={0:ggy年M月d日}"
```

For a calendar that the whole game uses, [set it with the language](localization.md#cultures) instead.

## Several values

A converter receives several values as a tuple:

```csharp
public class HealthRatioConverter : IBindingConverter<(int Health, int Max), double>
{
    public double Convert((int Health, int Max) value, CultureInfo culture) => 100.0 * value.Health / value.Max;
}
```

```ini
metadata/data_bind = "Health, MaxHealth | Converter=HealthRatioConverter"
```

It can also return a tuple, whose items the `Format` places as `{0}` and `{1}`.

## Null

A converter receives null when its source type accepts it, such as `string?`. Otherwise it isn't called, and the binding shows its `TargetNullValue`. That value also shows when a converter returns null.

## Limits

Each binding creates its own converter, which can keep state for its node. It can't receive services, and a binding has only one. For anything more, convert in the model.
